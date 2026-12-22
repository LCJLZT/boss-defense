using System.Collections;
using UnityEngine;

/// <summary>
/// 隐藏彩蛋：刀盾狗 Boss 走到巢穴时触发。
/// 塔防暂停，切成 3D 像素地牢竞技场：奶龙魔王（玩家）对决刀盾狗勇士（AI）。
/// 双方各有 4 个技能。魔王赢 → Boss 阵亡、回到塔防继续；魔王输 → 巢穴被攻破。
/// </summary>
public class BossDuel : MonoBehaviour
{
    public static BossDuel I;
    public static bool InDuel => I != null && I.running;

    static bool triggered;
    public static bool CanStart => !triggered;

    HeroEnemy bossHero;

    bool running;
    bool ended;
    bool finished;
    bool victory;
    float endTimer;

    Camera cam;
    Vector3 savedCamPos;
    Quaternion savedCamRot;
    bool savedOrtho;
    float savedOrthoSize;
    float savedFov;
    Color savedBg;

    readonly Vector3 arena = new Vector3(200f, 0f, 200f);

    Transform playerRoot;
    Transform enemyRoot;

    SpriteRenderer playerSprite;
    Sprite spriteFront, spriteSide, spriteBack;
    float playerFrontTimer;

    Quaternion playerBaseRot = Quaternion.identity;
    Quaternion enemyBaseRot = Quaternion.identity;

    // 场景氛围
    Color savedAmbient;
    bool savedFog;
    FogMode savedFogMode;
    float savedFogDensity;
    Color savedFogColor;
    Light[] savedSuns;
    float[] savedSunIntensity;
    Color[] savedSunColor;

    Transform[] embers;
    float[] emberPhase;

    // 竞技场本地坐标（只用 XZ）
    Vector2 playerPos = new Vector2(-4.2f, 0.6f);
    Vector2 enemyPos = new Vector2(4.2f, 0.6f);

    float playerHp = 1500f;
    float playerMax = 1500f;
    float enemyHp = 1500f;
    float enemyMax = 1500f;

    const float PlayerSpeed = 7f;
    const float EnemySpeed = 4.6f;
    const float ArenaRadius = 10.6f;

    static readonly float[] PlayerCdTime = { 2.2f, 5f, 8f, 14f };
    static readonly float[] EnemyCdTime = { 3f, 5f, 7f, 15f };
    static readonly string[] PlayerSkillNames = { "龙爪斩", "龙息", "龙卷风", "咆哮" };

    float[] playerCd = new float[4];
    float[] enemyCd = new float[4];

    float enemyStun;
    float enemyHaste;

    Texture2D[] icons = new Texture2D[4];

    GUIStyle panelStyle;
    GUIStyle slotStyle;
    GUIStyle barFillStyle;
    GUIStyle barBgStyle;
    GUIStyle slotKeyStyle;
    GUIStyle slotNameStyle;
    GUIStyle slotCdStyle;
    Texture2D barBg;
    GUIStyle pixelName;
    GUIStyle pixelMid;
    GUIStyle pixelSmall;
    bool styled;

    // ---------------------------------------------------------- 入口

    public static bool Begin(HeroEnemy boss)
    {
        if (triggered) return false;

        triggered = true;

        var go = new GameObject("BossDuel");
        I = go.AddComponent<BossDuel>();
        I.bossHero = boss;
        I.running = true;
        I.Setup();
        return true;
    }

    void Setup()
    {
        cam = Camera.main;

        if (cam != null)
        {
            savedCamPos = cam.transform.position;
            savedCamRot = cam.transform.rotation;
            savedOrtho = cam.orthographic;
            savedOrthoSize = cam.orthographicSize;
            savedFov = cam.fieldOfView;
            savedBg = cam.backgroundColor;

            cam.orthographic = false;
            cam.fieldOfView = 48f;
            cam.transform.position = arena + new Vector3(0f, 7.4f, -9.4f);
            cam.transform.rotation = Quaternion.LookRotation(
                arena + new Vector3(0f, 2.3f, 0f) - cam.transform.position, Vector3.up);
            cam.backgroundColor = new Color(0.03f, 0.02f, 0.05f);
        }

        if (GameManager.I != null) GameManager.I.EnterDuel();

        ApplyDuelMood();
        BuildArena();
        BuildEmbers();

        // 奶龙直接显示 3D 模型（FBX：Assets/Resources/Models/nailong3d.fbx）
        playerRoot = BuildNailong(arena + new Vector3(playerPos.x, 0f, playerPos.y));
        enemyRoot = BuildDog(arena + new Vector3(enemyPos.x, 0f, enemyPos.y));

        // FBX 导入时根节点带有坐标轴转换旋转，转向时必须基于它叠加，不能直接覆盖
        if (playerRoot != null)
        {
            playerBaseRot = playerRoot.rotation;
            playerRoot.localScale *= 1.35f;
        }
        if (enemyRoot != null)
        {
            enemyBaseRot = enemyRoot.rotation;
            enemyRoot.localScale *= 1.35f;
        }

        Fx.Play(SfxId.WaveStart);
        Fx.Text(arena + new Vector3(0f, 6f, 0f), "隐藏彩蛋 · 魔王殿对决", new Color(1f, 0.85f, 0.35f), 26f, 2f);
    }

    void OnDestroy()
    {
        if (I == this)
        {
            I = null;
            triggered = false;
        }
    }

    // ---------------------------------------------------------- 3D 场景

    static Material TexMat(string resource, Color tint, Vector2 tiling)
    {
        Shader shader = VisualUtil.LitShader();
        if (shader == null) return null;

        var m = new Material(shader);
        Texture2D tex = Resources.Load<Texture2D>(resource);
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            if (m.HasProperty("_MainTex"))
            {
                m.SetTexture("_MainTex", tex);
                m.SetTextureScale("_MainTex", tiling);
            }
        }

        VisualUtil.SetColor(m, tint);
        return m;
    }

    void ApplyDuelMood()
    {
        savedAmbient = RenderSettings.ambientLight;
        savedFog = RenderSettings.fog;
        savedFogMode = RenderSettings.fogMode;
        savedFogDensity = RenderSettings.fogDensity;
        savedFogColor = RenderSettings.fogColor;

        Light[] all = Object.FindObjectsOfType<Light>();
        int n = 0;
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && all[i].type == LightType.Directional) n++;

        savedSuns = new Light[n];
        savedSunIntensity = new float[n];
        savedSunColor = new Color[n];

        int idx = 0;
        for (int i = 0; i < all.Length; i++)
        {
            Light l = all[i];
            if (l == null || l.type != LightType.Directional) continue;
            savedSuns[idx] = l;
            savedSunIntensity[idx] = l.intensity;
            savedSunColor[idx] = l.color;
            l.intensity *= 0.48f;
            l.color = new Color(1f, 0.86f, 0.72f);
            idx++;
        }

        RenderSettings.ambientLight = new Color(0.26f, 0.22f, 0.36f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.007f;
        RenderSettings.fogColor = new Color(0.10f, 0.07f, 0.16f);
    }

    void RestoreMood()
    {
        RenderSettings.ambientLight = savedAmbient;
        RenderSettings.fog = savedFog;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogDensity = savedFogDensity;
        RenderSettings.fogColor = savedFogColor;

        if (savedSuns != null)
        {
            for (int i = 0; i < savedSuns.Length; i++)
            {
                if (savedSuns[i] == null) continue;
                savedSuns[i].intensity = savedSunIntensity[i];
                savedSuns[i].color = savedSunColor[i];
            }
        }
    }

    void BuildEmbers()
    {
        var root = new GameObject("Embers");
        root.transform.position = arena;

        Material m = Mat(new Color(1f, 0.52f, 0.15f));
        var rnd = new System.Random(7);
        int count = 26;
        emberPhase = new float[count];
        this.embers = new Transform[count];

        for (int i = 0; i < count; i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = 2.5f + (float)rnd.NextDouble() * 12f;
            float y = 0.4f + (float)rnd.NextDouble() * 7f;

            GameObject go = Prim(PrimitiveType.Sphere, "Ember", root.transform,
                                 new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r),
                                 new Vector3(0.11f, 0.11f, 0.11f), m, Vector3.zero);

            this.embers[i] = go.transform;
            emberPhase[i] = (float)rnd.NextDouble() * 6f;
        }
    }

    void UpdateEmbers(float dt)
    {
        if (embers == null) return;

        for (int i = 0; i < embers.Length; i++)
        {
            Transform tr = embers[i];
            if (tr == null) continue;

            Vector3 p = tr.localPosition;
            p.y += 0.55f * dt;
            if (p.y > 8.2f) p.y = 0.3f;
            p.x += Mathf.Sin(Time.time * 0.9f + emberPhase[i]) * 0.25f * dt;
            tr.localPosition = p;
        }
    }

    void BuildArena()
    {
        var root = new GameObject("DuelArena3D");
        root.transform.position = arena;

        // 圆形石台（放射石板 + 同心环 + 中央法阵）
        Material floorMat = TexMat("Art/duel_floor3", Color.white, Vector2.one);
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        floor.name = "Floor";
        floor.transform.SetParent(root.transform, false);
        floor.transform.localPosition = new Vector3(0f, -0.15f, 0f);
        floor.transform.localScale = new Vector3(11.4f, 0.15f, 11.4f);
        Object.Destroy(floor.GetComponent<Collider>());
        if (floorMat != null) floor.GetComponent<Renderer>().sharedMaterial = floorMat;

        // 台座外圈
        Material baseMat = TexMat("Art/duel_pillar3", new Color(0.30f, 0.26f, 0.40f), new Vector2(6f, 4f));
        GameObject floorBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        floorBase.name = "FloorBase";
        floorBase.transform.SetParent(root.transform, false);
        floorBase.transform.localPosition = new Vector3(0f, -0.85f, 0f);
        floorBase.transform.localScale = new Vector3(12.2f, 0.55f, 12.2f);
        Object.Destroy(floorBase.GetComponent<Collider>());
        if (baseMat != null) floorBase.GetComponent<Renderer>().sharedMaterial = baseMat;

        // 熔岩
        Material lavaMat = TexMat("Art/duel_lava3", new Color(1f, 0.92f, 0.85f), new Vector2(5f, 5f));
        GameObject lava = GameObject.CreatePrimitive(PrimitiveType.Plane);
        lava.name = "Lava";
        lava.transform.SetParent(root.transform, false);
        lava.transform.localPosition = new Vector3(0f, -2.6f, 0f);
        lava.transform.localScale = new Vector3(8f, 1f, 8f);
        Object.Destroy(lava.GetComponent<Collider>());
        if (lavaMat != null) lava.GetComponent<Renderer>().sharedMaterial = lavaMat;

        // 四个火盆
        Material bowlMat = TexMat("Art/duel_pillar3", new Color(0.55f, 0.50f, 0.66f), Vector2.one);
        for (int i = 0; i < 4; i++)
        {
            float a = (i * 90f + 45f) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(a) * 9.6f, 0.55f, Mathf.Sin(a) * 9.6f);

            GameObject bowl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bowl.name = "Brazier";
            bowl.transform.SetParent(root.transform, false);
            bowl.transform.localPosition = p;
            bowl.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
            Object.Destroy(bowl.GetComponent<Collider>());
            if (bowlMat != null) bowl.GetComponent<Renderer>().sharedMaterial = bowlMat;

            MakeSpriteAt("BrazierFire", "Art/fx_flame", arena + p + new Vector3(0f, 1.1f, 0f),
                         1.5f, 9, new Vector2(0.5f, 0.15f));

            var lg = new GameObject("BrazierLight");
            lg.transform.SetParent(root.transform, false);
            lg.transform.localPosition = p + new Vector3(0f, 1.6f, 0f);

            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.56f, 0.24f);
            l.intensity = 3.2f;
            l.range = 12f;
        }

        // 石柱（带柱头和柱础）
        Material pillarMat = TexMat("Art/duel_pillar3", Color.white, Vector2.one);

        for (int i = 0; i < 8; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / 8f;
            Vector3 p = new Vector3(Mathf.Cos(a) * 14.0f, 0f, Mathf.Sin(a) * 14.0f);

            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "Pillar";
            pillar.transform.SetParent(root.transform, false);
            pillar.transform.localPosition = p + new Vector3(0f, 3.9f, 0f);
            pillar.transform.localScale = new Vector3(2.0f, 3.9f, 2.0f);
            Object.Destroy(pillar.GetComponent<Collider>());
            if (pillarMat != null) pillar.GetComponent<Renderer>().sharedMaterial = pillarMat;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cap.name = "PillarCap";
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = p + new Vector3(0f, 7.95f, 0f);
            cap.transform.localScale = new Vector3(2.9f, 0.45f, 2.9f);
            Object.Destroy(cap.GetComponent<Collider>());
            if (pillarMat != null) cap.GetComponent<Renderer>().sharedMaterial = pillarMat;

            GameObject foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            foot.name = "PillarFoot";
            foot.transform.SetParent(root.transform, false);
            foot.transform.localPosition = p + new Vector3(0f, 0.2f, 0f);
            foot.transform.localScale = new Vector3(2.9f, 0.4f, 2.9f);
            Object.Destroy(foot.GetComponent<Collider>());
            if (pillarMat != null) foot.GetComponent<Renderer>().sharedMaterial = pillarMat;
        }

        // 背景墙（帷幕 + 拱门 + 骷髅徽记）
        Material wallMat = TexMat("Art/duel_wall3", Color.white, new Vector2(2.5f, 1f));
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "BackWall";
        wall.transform.SetParent(root.transform, false);
        wall.transform.localPosition = new Vector3(0f, 7.5f, 16.5f);
        wall.transform.localScale = new Vector3(48f, 15f, 0.6f);
        Object.Destroy(wall.GetComponent<Collider>());
        if (wallMat != null) wall.GetComponent<Renderer>().sharedMaterial = wallMat;

        // 整体补光
        var fill = new GameObject("DuelFill");
        fill.transform.SetParent(root.transform, false);
        fill.transform.localPosition = new Vector3(0f, 9f, -7f);
        Light fl = fill.AddComponent<Light>();
        fl.type = LightType.Point;
        fl.color = new Color(1f, 0.72f, 0.55f);
        fl.intensity = 1.35f;
        fl.range = 26f;
    }

    SpriteRenderer MakeSpriteAt(string name, string resource, Vector3 pos, float worldWidth, int order, Vector2 pivot)
    {
        var go = new GameObject(name);
        go.transform.position = pos;

        var sr = go.AddComponent<SpriteRenderer>();

        Texture2D tex = Resources.Load<Texture2D>(resource);
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;

            float ppu = tex.width / Mathf.Max(0.1f, worldWidth);
            sr.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), pivot, ppu);
        }

        sr.sortingOrder = order;
        return sr;
    }

    static Material Mat(Color c)
    {
        Shader shader = VisualUtil.LitShader();
        if (shader == null) return null;

        var m = new Material(shader);
        VisualUtil.SetColor(m, c);
        return m;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent,
                           Vector3 pos, Vector3 scale, Material mat, Vector3 euler)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(euler);

        Collider col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);

        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static void ShadowDisc(Transform parent, float radius)
    {
        Prim(PrimitiveType.Cylinder, "Shadow", parent, new Vector3(0f, 0.03f, 0f),
             new Vector3(radius, 0.01f, radius), Mat(new Color(0.02f, 0.02f, 0.03f)), Vector3.zero);
    }

    static void PrepareModel(GameObject go)
    {
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
        }
    }

    Transform LoadModel(string resource, string name, Vector3 pos)
    {
        GameObject prefab = Resources.Load<GameObject>(resource);
        if (prefab == null) return null;

        GameObject go = Instantiate(prefab);
        go.name = name;
        go.transform.position = pos;
        PrepareModel(go);
        return go.transform;
    }

    // 奶龙用三视图广告牌（正面 / 侧面 / 背面），效果最接近原图
    Transform BuildNailongBillboard(Vector3 pos)
    {
        spriteFront = MakeBillboardSprite("Art/mowang3_front", 3.0f);
        spriteSide = MakeBillboardSprite("Art/mowang3_side", 3.0f);
        spriteBack = MakeBillboardSprite("Art/mowang3_back", 3.0f);

        if (spriteSide == null) return null;

        var root = new GameObject("NailongBoss");
        root.transform.position = pos;

        var art = new GameObject("Art");
        art.transform.SetParent(root.transform, false);

        playerSprite = art.AddComponent<SpriteRenderer>();
        playerSprite.sprite = spriteSide;
        playerSprite.sortingOrder = 10;

        return root.transform;
    }

    static Sprite MakeBillboardSprite(string resource, float worldHeight)
    {
        Texture2D tex = Resources.Load<Texture2D>(resource);
        if (tex == null) return null;

        float ppu = tex.height / Mathf.Max(0.1f, worldHeight);
        return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0f), ppu);
    }

    // 3D 奶龙魔王（正面朝 -Z）
    Transform BuildNailong(Vector3 pos)
    {
        Transform loaded = LoadModel("Models/nailong3d", "NailongBoss", pos);
        if (loaded != null) return loaded;

        var root = new GameObject("NailongBoss");
        root.transform.position = pos;

        Material yellow = Mat(new Color(1f, 0.80f, 0.20f));
        Material cream  = Mat(new Color(1f, 0.95f, 0.74f));
        Material red    = Mat(new Color(0.62f, 0.10f, 0.16f));
        Material dark   = Mat(new Color(0.12f, 0.09f, 0.08f));
        Material brown  = Mat(new Color(0.45f, 0.28f, 0.12f));
        Material steel  = Mat(new Color(0.62f, 0.64f, 0.70f));
        Material white  = Mat(Color.white);

        Transform t = root.transform;

        Prim(PrimitiveType.Sphere, "Body", t, new Vector3(0f, 1.55f, 0f), new Vector3(2.5f, 2.3f, 2.1f), yellow, Vector3.zero);
        Prim(PrimitiveType.Sphere, "Belly", t, new Vector3(0f, 1.28f, -0.72f), new Vector3(1.55f, 1.45f, 0.9f), cream, Vector3.zero);

        Prim(PrimitiveType.Sphere, "EyeL", t, new Vector3(-0.55f, 1.95f, -1.00f), new Vector3(0.34f, 0.40f, 0.22f), dark, Vector3.zero);
        Prim(PrimitiveType.Sphere, "EyeR", t, new Vector3( 0.55f, 1.95f, -1.00f), new Vector3(0.34f, 0.40f, 0.22f), dark, Vector3.zero);
        Prim(PrimitiveType.Sphere, "GlintL", t, new Vector3(-0.48f, 2.02f, -1.12f), new Vector3(0.10f, 0.10f, 0.08f), white, Vector3.zero);
        Prim(PrimitiveType.Sphere, "GlintR", t, new Vector3( 0.62f, 2.02f, -1.12f), new Vector3(0.10f, 0.10f, 0.08f), white, Vector3.zero);

        Prim(PrimitiveType.Cube, "BrowL", t, new Vector3(-0.55f, 2.28f, -1.02f), new Vector3(0.5f, 0.12f, 0.12f), dark, new Vector3(0f, 0f, 18f));
        Prim(PrimitiveType.Cube, "BrowR", t, new Vector3( 0.55f, 2.28f, -1.02f), new Vector3(0.5f, 0.12f, 0.12f), dark, new Vector3(0f, 0f, -18f));
        Prim(PrimitiveType.Cube, "Mouth", t, new Vector3(0f, 1.38f, -1.05f), new Vector3(0.36f, 0.10f, 0.08f), brown, Vector3.zero);

        Prim(PrimitiveType.Capsule, "ArmL", t, new Vector3(-1.28f, 1.35f, 0f), new Vector3(0.55f, 0.70f, 0.55f), yellow, new Vector3(0f, 0f, 22f));
        Prim(PrimitiveType.Capsule, "ArmR", t, new Vector3( 1.28f, 1.35f, 0f), new Vector3(0.55f, 0.70f, 0.55f), yellow, new Vector3(0f, 0f, -22f));
        Prim(PrimitiveType.Capsule, "LegL", t, new Vector3(-0.52f, 0.38f, 0f), new Vector3(0.62f, 0.42f, 0.62f), yellow, Vector3.zero);
        Prim(PrimitiveType.Capsule, "LegR", t, new Vector3( 0.52f, 0.38f, 0f), new Vector3(0.62f, 0.42f, 0.62f), yellow, Vector3.zero);

        Prim(PrimitiveType.Cube, "Cape", t, new Vector3(0f, 1.35f, 1.02f), new Vector3(2.3f, 2.1f, 0.12f), red, new Vector3(8f, 0f, 0f));
        Prim(PrimitiveType.Cube, "CapeL", t, new Vector3(-1.35f, 1.2f, 0.55f), new Vector3(0.55f, 1.9f, 0.12f), red, new Vector3(0f, 35f, -12f));
        Prim(PrimitiveType.Cube, "CapeR", t, new Vector3( 1.35f, 1.2f, 0.55f), new Vector3(0.55f, 1.9f, 0.12f), red, new Vector3(0f, -35f, 12f));

        Prim(PrimitiveType.Sphere, "PadL", t, new Vector3(-1.12f, 2.32f, 0f), new Vector3(0.62f, 0.42f, 0.62f), steel, Vector3.zero);
        Prim(PrimitiveType.Sphere, "PadR", t, new Vector3( 1.12f, 2.32f, 0f), new Vector3(0.62f, 0.42f, 0.62f), steel, Vector3.zero);

        Prim(PrimitiveType.Capsule, "Tail", t, new Vector3(1.0f, 0.72f, 1.15f), new Vector3(0.34f, 0.6f, 0.34f), yellow, new Vector3(-45f, 0f, -25f));

        // 角 / 腮红 / 披风金边
        Material pink = Mat(new Color(1f, 0.55f, 0.5f));
        Material goldTrim = Mat(new Color(0.87f, 0.72f, 0.36f));
        Prim(PrimitiveType.Capsule, "HornL", t, new Vector3(-0.52f, 2.58f, 0.12f), new Vector3(0.22f, 0.34f, 0.22f), red, new Vector3(0f, 0f, 25f));
        Prim(PrimitiveType.Capsule, "HornR", t, new Vector3( 0.52f, 2.58f, 0.12f), new Vector3(0.22f, 0.34f, 0.22f), red, new Vector3(0f, 0f, -25f));
        Prim(PrimitiveType.Sphere, "CheekL", t, new Vector3(-0.92f, 1.55f, -0.82f), new Vector3(0.36f, 0.24f, 0.16f), pink, Vector3.zero);
        Prim(PrimitiveType.Sphere, "CheekR", t, new Vector3( 0.92f, 1.55f, -0.82f), new Vector3(0.36f, 0.24f, 0.16f), pink, Vector3.zero);
        Prim(PrimitiveType.Cube, "CapeTrim", t, new Vector3(0f, 2.34f, 0.98f), new Vector3(2.45f, 0.16f, 0.16f), goldTrim, Vector3.zero);

        ShadowDisc(t, 1.3f);
        return root.transform;
    }

    // 3D 刀盾狗勇士（正面朝 -Z）
    Transform BuildDog(Vector3 pos)
    {
        Transform loaded = LoadModel("Models/dog3d", "DogWarrior", pos);
        if (loaded != null) return loaded;

        var root = new GameObject("DogWarrior");
        root.transform.position = pos;

        Material armor = Mat(new Color(0.26f, 0.27f, 0.34f));
        Material steel = Mat(new Color(0.60f, 0.63f, 0.70f));
        Material dark  = Mat(new Color(0.10f, 0.10f, 0.14f));
        Material brown = Mat(new Color(0.55f, 0.38f, 0.24f));
        Material blade = Mat(new Color(0.86f, 0.89f, 0.95f));
        Material gold  = Mat(new Color(0.86f, 0.70f, 0.35f));

        Transform t = root.transform;

        Prim(PrimitiveType.Capsule, "LegL", t, new Vector3(-0.42f, 0.42f, 0f), new Vector3(0.48f, 0.5f, 0.48f), armor, Vector3.zero);
        Prim(PrimitiveType.Capsule, "LegR", t, new Vector3( 0.42f, 0.42f, 0f), new Vector3(0.48f, 0.5f, 0.48f), armor, Vector3.zero);

        Prim(PrimitiveType.Capsule, "Body", t, new Vector3(0f, 1.3f, 0f), new Vector3(1.1f, 0.9f, 0.95f), armor, Vector3.zero);
        Prim(PrimitiveType.Sphere, "Chest", t, new Vector3(0f, 1.55f, -0.35f), new Vector3(0.9f, 0.8f, 0.55f), steel, Vector3.zero);

        Prim(PrimitiveType.Sphere, "Helmet", t, new Vector3(0f, 2.32f, 0f), new Vector3(1.08f, 1.0f, 1.05f), steel, Vector3.zero);
        Prim(PrimitiveType.Cube, "Visor", t, new Vector3(0f, 2.30f, -0.42f), new Vector3(0.85f, 0.24f, 0.2f), dark, Vector3.zero);
        Prim(PrimitiveType.Sphere, "EyeL", t, new Vector3(-0.22f, 2.30f, -0.52f), new Vector3(0.12f, 0.12f, 0.08f), gold, Vector3.zero);
        Prim(PrimitiveType.Sphere, "EyeR", t, new Vector3( 0.22f, 2.30f, -0.52f), new Vector3(0.12f, 0.12f, 0.08f), gold, Vector3.zero);
        Prim(PrimitiveType.Cube, "Crest", t, new Vector3(0f, 2.95f, 0.08f), new Vector3(0.16f, 0.5f, 0.8f), armor, new Vector3(-12f, 0f, 0f));

        Prim(PrimitiveType.Sphere, "Snout", t, new Vector3(0f, 2.02f, -0.55f), new Vector3(0.45f, 0.32f, 0.4f), brown, Vector3.zero);
        Prim(PrimitiveType.Sphere, "Nose", t, new Vector3(0f, 2.08f, -0.74f), new Vector3(0.18f, 0.14f, 0.14f), dark, Vector3.zero);

        Prim(PrimitiveType.Capsule, "ArmL", t, new Vector3(-1.0f, 1.45f, 0f), new Vector3(0.36f, 0.6f, 0.36f), armor, new Vector3(0f, 0f, 18f));
        Prim(PrimitiveType.Capsule, "ArmR", t, new Vector3( 1.0f, 1.45f, 0f), new Vector3(0.36f, 0.6f, 0.36f), armor, new Vector3(0f, 0f, -18f));

        Prim(PrimitiveType.Cylinder, "Shield", t, new Vector3(-1.25f, 1.35f, -0.35f), new Vector3(0.72f, 0.12f, 0.72f), steel, new Vector3(90f, 0f, 0f));
        Prim(PrimitiveType.Cylinder, "ShieldBoss", t, new Vector3(-1.25f, 1.35f, -0.44f), new Vector3(0.32f, 0.1f, 0.32f), gold, new Vector3(90f, 0f, 0f));

        Prim(PrimitiveType.Cube, "Sword", t, new Vector3(1.2f, 2.05f, -0.35f), new Vector3(0.13f, 1.25f, 0.24f), blade, new Vector3(0f, 0f, -22f));
        Prim(PrimitiveType.Cube, "Hilt", t, new Vector3(1.02f, 1.5f, -0.35f), new Vector3(0.34f, 0.12f, 0.16f), gold, new Vector3(0f, 0f, -22f));

        // 羽饰 / 腰带 / 护肩 / 披风
        Material plume = Mat(new Color(0.75f, 0.12f, 0.16f));
        Prim(PrimitiveType.Capsule, "Plume", t, new Vector3(0f, 3.12f, 0.24f), new Vector3(0.18f, 0.36f, 0.18f), plume, new Vector3(28f, 0f, 0f));
        Prim(PrimitiveType.Cylinder, "Belt", t, new Vector3(0f, 0.95f, 0f), new Vector3(0.92f, 0.05f, 0.82f), gold, Vector3.zero);
        Prim(PrimitiveType.Sphere, "PadL", t, new Vector3(-0.72f, 1.92f, 0f), new Vector3(0.46f, 0.3f, 0.46f), steel, Vector3.zero);
        Prim(PrimitiveType.Sphere, "PadR", t, new Vector3( 0.72f, 1.92f, 0f), new Vector3(0.46f, 0.3f, 0.46f), steel, Vector3.zero);
        Prim(PrimitiveType.Cube, "Tabard", t, new Vector3(0f, 0.95f, -0.52f), new Vector3(0.5f, 0.9f, 0.1f), plume, Vector3.zero);

        ShadowDisc(t, 1.1f);
        return root.transform;
    }

    // ---------------------------------------------------------- 更新

    void Update()
    {
        if (!running) return;

        if (ended)
        {
            endTimer -= Time.deltaTime;
            if (endTimer <= 0f && !finished) Finish();
            return;
        }

        float dt = Time.deltaTime;

        UpdateEmbers(dt);

        for (int i = 0; i < 4; i++)
        {
            if (playerCd[i] > 0f) playerCd[i] -= dt;
            if (enemyCd[i] > 0f) enemyCd[i] -= dt;
        }

        if (enemyStun > 0f) enemyStun -= dt;
        if (enemyHaste > 0f) enemyHaste -= dt;

        MovePlayer(dt);
        MoveEnemy(dt);
        ApplyPositions();

        if (InputCompat.GetKeyDown(KeyCode.Alpha1)) TryPlayerSkill(0);
        if (InputCompat.GetKeyDown(KeyCode.Alpha2)) TryPlayerSkill(1);
        if (InputCompat.GetKeyDown(KeyCode.Alpha3)) TryPlayerSkill(2);
        if (InputCompat.GetKeyDown(KeyCode.Alpha4)) TryPlayerSkill(3);

        EnemyAI();
    }

    void MovePlayer(float dt)
    {
        Vector2 dir = Vector2.zero;
        if (InputCompat.GetKey(KeyCode.A) || InputCompat.GetKey(KeyCode.LeftArrow)) dir.x -= 1f;
        if (InputCompat.GetKey(KeyCode.D) || InputCompat.GetKey(KeyCode.RightArrow)) dir.x += 1f;
        if (InputCompat.GetKey(KeyCode.W) || InputCompat.GetKey(KeyCode.UpArrow)) dir.y += 1f;
        if (InputCompat.GetKey(KeyCode.S) || InputCompat.GetKey(KeyCode.DownArrow)) dir.y -= 1f;

        if (dir.sqrMagnitude < 0.001f) return;

        dir.Normalize();
        playerPos += dir * (PlayerSpeed * dt);
        playerPos = ClampArena(playerPos);
    }

    void MoveEnemy(float dt)
    {
        if (enemyStun > 0f) return;

        Vector2 to = playerPos - enemyPos;
        float dist = to.magnitude;
        if (dist <= 3.0f) return;

        float spd = EnemySpeed * (enemyHaste > 0f ? 1.5f : 1f);
        enemyPos += to.normalized * (spd * dt);
        enemyPos = ClampArena(enemyPos);

        Vector2 back = playerPos - enemyPos;
        if (back.magnitude < 3.0f)
            enemyPos = playerPos - back.normalized * 3.0f;
    }

    static Vector2 ClampArena(Vector2 p)
    {
        if (p.magnitude > ArenaRadius)
            p = p.normalized * ArenaRadius;
        return p;
    }

    void ApplyPositions()
    {
        float bob = Mathf.Sin(Time.time * 5f) * 0.05f;

        if (playerRoot != null)
        {
            playerRoot.position = arena + new Vector3(playerPos.x, bob, playerPos.y);

            if (playerSprite != null)
            {
                if (playerFrontTimer > 0f)
                {
                    playerFrontTimer -= Time.deltaTime;
                    playerSprite.sprite = spriteFront;
                    playerSprite.flipX = false;
                }
                else
                {
                    playerSprite.sprite = spriteSide;
                    playerSprite.flipX = enemyPos.x < playerPos.x;
                }
            }
            else
            {
                Quaternion yaw = Quaternion.Euler(0f, enemyPos.x > playerPos.x ? 90f : -90f, 0f);
                playerRoot.rotation = yaw * playerBaseRot;
            }
        }

        if (enemyRoot != null)
        {
            enemyRoot.position = arena + new Vector3(enemyPos.x, bob, enemyPos.y);
            Quaternion yawE = Quaternion.Euler(0f, playerPos.x > enemyPos.x ? 90f : -90f, 0f);
            enemyRoot.rotation = yawE * enemyBaseRot;
        }
    }

    // ---------------------------------------------------------- 技能（魔王）

    void TryPlayerSkill(int idx)
    {
        if (ended || playerCd[idx] > 0f) return;

        float dist = Vector2.Distance(playerPos, enemyPos);

        if (idx == 3)
        {
            playerHp = Mathf.Min(playerMax, playerHp + 260f);
            enemyStun = 2.2f;
            playerCd[idx] = PlayerCdTime[idx];
            playerFrontTimer = 0.7f;

            Fx.Play(SfxId.NailongSay);
            Fx.Play(SfxId.DuelRoar);

            Fx.Text(arena + new Vector3(playerPos.x, 4.6f, playerPos.y), "+260",
                    new Color(0.5f, 1f, 0.6f), 22f);
            Vector3 pc = arena + new Vector3(playerPos.x, 0f, playerPos.y);
            SpawnRing(pc, 0.6f, 4.6f, new Color(1f, 0.85f, 0.4f), 0.45f);
            SpawnRing(pc, 0.4f, 3.0f, new Color(1f, 0.96f, 0.7f), 0.35f);
            SpawnFlash(pc + Vector3.up * 1.2f, new Color(1f, 0.8f, 0.35f), 0.3f);
            return;
        }

        float range = idx == 0 ? 4.6f : (idx == 1 ? 9f : 6f);
        if (dist > range)
        {
            Fx.Text(arena + new Vector3(playerPos.x, 4.6f, playerPos.y), "够不着",
                    new Color(0.8f, 0.8f, 0.8f), 16f);
            return;
        }

        float dmg = idx == 0 ? 110f : (idx == 1 ? 155f : 120f);
        playerCd[idx] = PlayerCdTime[idx];

        Fx.Play(SfxId.NailongSay);
        if (idx == 0) Fx.Play(SfxId.DuelSlash);
        else if (idx == 1) Fx.Play(SfxId.DuelFire);
        else Fx.Play(SfxId.DuelWind);

        Vector3 mid = arena + new Vector3((playerPos.x + enemyPos.x) * 0.5f, 1.9f,
                                          (playerPos.y + enemyPos.y) * 0.5f);

        Vector3 fromW = arena + new Vector3(playerPos.x, 1.7f, playerPos.y);
        Vector3 toW = arena + new Vector3(enemyPos.x, 1.7f, enemyPos.y);
        Vector3 dirW = toW - fromW;
        dirW.y = 0f;
        if (dirW.sqrMagnitude < 0.0001f) dirW = Vector3.forward;
        dirW.Normalize();

        if (idx == 0)
        {
            SpawnSlash(fromW + dirW * 1.3f, dirW, new Color(1f, 0.86f, 0.5f), 2.8f, 0.2f);
            SpawnRing(toW, 0.5f, 1.8f, new Color(1f, 0.75f, 0.3f), 0.22f);
        }
        else if (idx == 1)
        {
            SpawnFireball(fromW + Vector3.up * 0.4f, toW, new Color(1f, 0.55f, 0.15f), 0.22f, 0.6f);
        }
        else
        {
            SpawnTornado(toW, new Color(0.55f, 0.85f, 1f), 0.75f);
        }

        Lunge(playerRoot, playerPos, enemyPos);
        DamageEnemy(dmg);
    }

    void DamageEnemy(float dmg)
    {
        if (ended) return;

        enemyHp -= dmg;
        Fx.Damage(arena + new Vector3(enemyPos.x, 3.8f, enemyPos.y), dmg, new Color(1f, 0.92f, 0.4f));
        Fx.Shake(0.16f, 0.14f);

        if (enemyHp <= 0f)
        {
            enemyHp = 0f;
            EndDuel(true);
        }
    }

    // ---------------------------------------------------------- AI（刀盾狗）

    void EnemyAI()
    {
        if (ended || enemyStun > 0f) return;

        float dist = Vector2.Distance(playerPos, enemyPos);

        if (enemyCd[3] <= 0f && enemyHp < enemyMax * 0.45f)
        {
            enemyCd[3] = EnemyCdTime[3];
            enemyHp = Mathf.Min(enemyMax, enemyHp + 200f);
            enemyHaste = 3f;

            Fx.Play(SfxId.DogSay);
            Fx.Play(SfxId.DuelTaunt);

            Fx.Text(arena + new Vector3(enemyPos.x, 4.6f, enemyPos.y), "战吼!",
                    new Color(1f, 0.6f, 0.3f), 22f);
            Vector3 ec = arena + new Vector3(enemyPos.x, 0f, enemyPos.y);
            SpawnRing(ec, 0.5f, 3.8f, new Color(1f, 0.55f, 0.3f), 0.4f);
            SpawnFlash(ec + Vector3.up * 1.2f, new Color(1f, 0.6f, 0.3f), 0.28f);
            return;
        }

        if (enemyCd[1] <= 0f && dist <= 10f && dist > 3.6f)
        {
            enemyCd[1] = EnemyCdTime[1];

            Fx.Play(SfxId.DogSay);
            Fx.Play(SfxId.DuelShield);

            SpawnFireball(arena + new Vector3(enemyPos.x, 1.5f, enemyPos.y),
                          arena + new Vector3(playerPos.x, 1.5f, playerPos.y),
                          new Color(0.8f, 0.85f, 0.95f), 0.2f, 0.5f);
            Lunge(enemyRoot, enemyPos, playerPos);
            HitPlayer(95f, "飞盾");
            return;
        }

        if (dist <= 4.2f)
        {
            if (enemyCd[0] <= 0f)
            {
                enemyCd[0] = EnemyCdTime[0];

                Fx.Play(SfxId.DogSay);
                Fx.Play(SfxId.DuelShield);

                SpawnRing(arena + new Vector3(playerPos.x, 0.9f, playerPos.y), 0.4f, 1.8f, new Color(0.85f, 0.88f, 0.96f), 0.25f);
                SpawnFlash(arena + new Vector3(playerPos.x, 1.4f, playerPos.y), new Color(0.85f, 0.88f, 0.96f), 0.22f);
                Lunge(enemyRoot, enemyPos, playerPos);
                HitPlayer(85f, "盾击");
                return;
            }

            if (enemyCd[2] <= 0f)
            {
                enemyCd[2] = EnemyCdTime[2];

                Fx.Play(SfxId.DogSay);
                Fx.Play(SfxId.DuelCombo);

                Vector3 dToP = arena + new Vector3(playerPos.x - enemyPos.x, 0f, playerPos.y - enemyPos.y);
                if (dToP.sqrMagnitude < 0.0001f) dToP = Vector3.right;
                dToP.Normalize();
                SpawnSlash(arena + new Vector3(playerPos.x, 1.3f, playerPos.y) - dToP, dToP, new Color(0.92f, 0.95f, 1f), 2.4f, 0.18f);
                SpawnSlash(arena + new Vector3(playerPos.x, 2.1f, playerPos.y) - dToP, dToP, new Color(1f, 0.85f, 0.5f), 2.2f, 0.22f);
                Lunge(enemyRoot, enemyPos, playerPos);
                HitPlayer(130f, "连斩");
            }
        }
    }

    void HitPlayer(float dmg, string skillName)
    {
        if (ended) return;

        playerHp -= dmg;
        Fx.Damage(arena + new Vector3(playerPos.x, 3.8f, playerPos.y), dmg, new Color(1f, 0.45f, 0.4f));
        Fx.Text(arena + new Vector3(playerPos.x, 4.6f, playerPos.y), skillName,
                new Color(1f, 0.7f, 0.5f), 18f);
        Fx.Shake(0.2f, 0.16f);

        if (playerHp <= 0f)
        {
            playerHp = 0f;
            EndDuel(false);
        }
    }

    // ---------------------------------------------------------- 小动画

    void Lunge(Transform target, Vector2 from, Vector2 to)
    {
        if (target == null || !gameObject.activeInHierarchy) return;

        Vector2 dir = to - from;
        if (dir.sqrMagnitude < 0.0001f) return;

        StartCoroutine(LungeRoutine(target, dir.normalized * 0.55f));
    }

    IEnumerator LungeRoutine(Transform target, Vector2 offset)
    {
        Vector3 basePos = target.transform.position;
        Vector3 delta = new Vector3(offset.x, 0f, offset.y);

        float t = 0f;
        while (t < 0.07f)
        {
            t += Time.deltaTime;
            target.transform.position = basePos + delta * (t / 0.07f);
            yield return null;
        }

        t = 0f;
        while (t < 0.12f)
        {
            t += Time.deltaTime;
            target.transform.position = basePos + delta * (1f - t / 0.12f);
            yield return null;
        }

        target.transform.position = basePos;
    }

    void SpawnFx(string resource, Vector3 pos, float size, float life)
    {
        SpriteRenderer sr = MakeSpriteAt("Fx", resource, pos, size, 20, new Vector2(0.5f, 0.5f));
        Destroy(sr.gameObject, life);
    }

    // ---------------------------------------------------------- 技能特效

    void SpawnRing(Vector3 center, float from, float to, Color color, float time)
    {
        StartCoroutine(RingRoutine(center, from, to, color, time));
    }

    IEnumerator RingRoutine(Vector3 center, float from, float to, Color color, float time)
    {
        var go = new GameObject("RingFx");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = 40;
        lr.startWidth = 0.14f;
        lr.endWidth = 0.14f;
        lr.material = VisualUtil.LineMaterial();
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            float r = Mathf.Lerp(from, to, k);

            for (int i = 0; i < 40; i++)
            {
                float a = i * Mathf.PI * 2f / 40f;
                lr.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * r, 0.1f, center.z + Mathf.Sin(a) * r));
            }

            Color c = color;
            c.a = 1f - k;
            lr.startColor = c;
            lr.endColor = c;

            float w = Mathf.Lerp(0.16f, 0.04f, k);
            lr.startWidth = w;
            lr.endWidth = w;

            yield return null;
        }

        Destroy(go);
    }

    void SpawnSlash(Vector3 center, Vector3 dir, Color color, float length, float time)
    {
        StartCoroutine(SlashRoutine(center, dir, color, length, time));
    }

    IEnumerator SlashRoutine(Vector3 center, Vector3 dir, Color color, float length, float time)
    {
        var root = new GameObject("SlashFx");
        root.transform.position = center;
        root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

        Material m = Mat(color);
        var blades = new GameObject[3];

        for (int i = 0; i < 3; i++)
        {
            blades[i] = Prim(PrimitiveType.Cube, "Blade", root.transform,
                new Vector3((i - 1) * 0.28f, (i - 1) * 0.22f, length * 0.5f),
                new Vector3(0.08f, 0.08f, length),
                m,
                new Vector3(0f, (i - 1) * 14f, 55f));
        }

        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);

            float s = Mathf.Lerp(0.4f, 1f, k);
            root.transform.localScale = new Vector3(s, s, s);
            root.transform.position = center + dir * (k * 0.4f);

            yield return null;
        }

        Destroy(root);
    }

    void SpawnFlash(Vector3 pos, Color color, float time)
    {
        StartCoroutine(FlashRoutine(pos, color, time));
    }

    IEnumerator FlashRoutine(Vector3 pos, Color color, float time)
    {
        GameObject go = Prim(PrimitiveType.Sphere, "Flash", null, pos,
                             new Vector3(0.4f, 0.4f, 0.4f), Mat(color), Vector3.zero);

        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            float s = Mathf.Lerp(0.4f, 3.4f, k);
            go.transform.localScale = new Vector3(s, s, s);
            yield return null;
        }

        Destroy(go);
    }

    void SpawnFireball(Vector3 from, Vector3 to, Color color, float time, float size)
    {
        StartCoroutine(FireballRoutine(from, to, color, time, size));
    }

    IEnumerator FireballRoutine(Vector3 from, Vector3 to, Color color, float time, float size)
    {
        GameObject go = Prim(PrimitiveType.Sphere, "Fireball", null, from,
                             new Vector3(size, size, size), Mat(color), Vector3.zero);

        var lg = new GameObject("FireLight");
        lg.transform.position = from;
        Light l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = 3f;
        l.range = 6f;

        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            Vector3 p = Vector3.Lerp(from, to, k);
            go.transform.position = p;
            lg.transform.position = p;
            yield return null;
        }

        Destroy(go);
        Destroy(lg);

        SpawnRing(to, 0.4f, 2.2f, color, 0.32f);
        SpawnFlash(to, color, 0.3f);
    }

    void SpawnTornado(Vector3 center, Color color, float time)
    {
        StartCoroutine(TornadoRoutine(center, color, time));
    }

    IEnumerator TornadoRoutine(Vector3 center, Color color, float time)
    {
        const int n = 10;
        var orbs = new GameObject[n];
        Material m = Mat(color);

        for (int i = 0; i < n; i++)
            orbs[i] = Prim(PrimitiveType.Sphere, "Twist", null, center, new Vector3(0.36f, 0.36f, 0.36f), m, Vector3.zero);

        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);

            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n + t * 11f;
                float r = Mathf.Lerp(2.6f, 0.4f, Mathf.PingPong(k * 2f, 1f));
                float h = Mathf.Lerp(0.2f, 2.8f, Mathf.Repeat(i / (float)n + k, 1f));

                orbs[i].transform.position = center + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
            }

            yield return null;
        }

        for (int i = 0; i < n; i++)
            if (orbs[i] != null) Destroy(orbs[i]);

        SpawnRing(center, 0.4f, 2.6f, color, 0.28f);
    }

    // ---------------------------------------------------------- 结束

    void EndDuel(bool win)
    {
        if (ended) return;

        ended = true;
        victory = win;
        endTimer = 1.4f;

        Fx.Text(arena + new Vector3(0f, 6f, 0f),
                win ? "魔 王 胜 利 !" : "魔 王 战 败 ...",
                win ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.4f, 0.4f),
                30f, 1.6f);
    }

    void Finish()
    {
        finished = true;
        running = false;

        if (cam != null)
        {
            cam.orthographic = savedOrtho;
            cam.orthographicSize = savedOrthoSize;
            cam.fieldOfView = savedFov;
            cam.transform.position = savedCamPos;
            cam.transform.rotation = savedCamRot;
            cam.backgroundColor = savedBg;
        }

        RestoreMood();

        // 无论胜利还是失败，战斗结束后都返回游戏开始画面
        if (GameManager.I != null) GameManager.I.GoToTitle();

        Destroy(gameObject);
    }

    // ---------------------------------------------------------- 像素风界面

    void OnGUI()
    {
        if (!running) return;

        EnsureStyles();

        float w = Screen.width;
        float h = Screen.height;

        // 暗角
        Fill(new Rect(0f, 0f, w, 64f), new Color(0f, 0f, 0f, 0.35f));
        Fill(new Rect(0f, h - 64f, w, 64f), new Color(0f, 0f, 0f, 0.35f));
        Fill(new Rect(0f, 0f, 64f, h), new Color(0f, 0f, 0f, 0.30f));
        Fill(new Rect(w - 64f, 0f, 64f, h), new Color(0f, 0f, 0f, 0.30f));

        // ---- 顶部：双方血条面板
        float pw = Mathf.Min(660f, w * 0.42f);
        DrawHpPanel(new Rect(24f, 20f, pw, 116f), "奶龙魔王", playerHp / playerMax, new Color(1f, 0.78f, 0.2f));
        DrawHpPanel(new Rect(w - pw - 24f, 20f, pw, 116f), "刀盾狗勇士", enemyHp / enemyMax, new Color(0.82f, 0.42f, 1f));

        // ---- 底部：四个技能槽
        const float slot = 156f;
        const float gap = 20f;
        float total = slot * 4f + gap * 3f;
        float bx = (w - total) * 0.5f;
        float by = h - slot - 30f;

        for (int i = 0; i < 4; i++)
        {
            Rect r = new Rect(bx + i * (slot + gap), by, slot, slot);
            DrawPanel(r, slotStyle);

            GUI.Label(new Rect(r.x + 14f, r.y + 10f, 40f, 30f), (i + 1).ToString(), slotKeyStyle);

            if (icons[i] != null)
            {
                Rect iconRect = new Rect(r.x + slot - 66f, r.y + 14f, 54f, 54f);
                Fill(new Rect(iconRect.x - 3f, iconRect.y - 3f, iconRect.width + 6f, iconRect.height + 6f),
                     new Color(0.18f, 0.12f, 0.08f, 0.55f));
                GUI.DrawTexture(iconRect, icons[i], ScaleMode.ScaleToFit, true);
            }

            GUI.Label(new Rect(r.x, r.y + slot * 0.5f - 2f, slot, 30f), PlayerSkillNames[i], slotNameStyle);

            float cd = playerCd[i];
            float cdK = Mathf.Clamp01(cd / PlayerCdTime[i]);

            Rect bar = new Rect(r.x + 18f, r.y + slot - 42f, slot - 36f, 24f);
            DrawBar(bar, 1f - cdK, cd > 0f ? new Color(0.45f, 0.70f, 1f) : new Color(0.50f, 0.95f, 1f));

            if (cd > 0f)
                GUI.Label(new Rect(r.x, r.y + slot - 62f, slot, 22f), cd.ToString("F1"), slotCdStyle);
        }

        // ---- 操作提示
        ShadowLabel(new Rect(0f, h - 24f, w, 22f),
                    "WASD 移动   ·   1 龙爪斩   2 龙息   3 龙卷风   4 咆哮", pixelSmall);

        if (ended)
        {
            Fill(new Rect(0f, h * 0.5f - 52f, w, 104f), new Color(0f, 0f, 0f, 0.55f));
            string msg = victory ? "魔 王 胜 利 !" : "魔 王 战 败 ...";

            var style = new GUIStyle(pixelMid) { fontSize = 44 };
            style.normal.textColor = victory ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.45f, 0.45f);

            GUI.Label(new Rect(0f, h * 0.5f - 38f, w, 76f), msg, style);
        }
    }

    void DrawHpPanel(Rect r, string name, float v01, Color color)
    {
        DrawPanel(r, panelStyle);

        ShadowLabel(new Rect(r.x + 20f, r.y + 8f, r.width - 40f, 36f), name, pixelName);

        Rect bar = new Rect(r.x + 20f, r.y + 58f, r.width - 40f, 36f);
        DrawBar(bar, v01, color);
    }

    void DrawBar(Rect bar, float v01, Color color)
    {
        if (barBgStyle != null)
        {
            GUI.Label(bar, GUIContent.none, barBgStyle);
        }
        else if (barBg != null)
        {
            GUI.DrawTexture(bar, barBg, ScaleMode.StretchToFill, true);
        }
        else
        {
            Fill(bar, new Color(0.07f, 0.06f, 0.11f, 1f));
        }

        float w = (bar.width - 8f) * Mathf.Clamp01(v01);
        if (w <= 1f) return;

        var fr = new Rect(bar.x + 4f, bar.y + 4f, w, bar.height - 8f);

        if (barFillStyle != null)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.Label(fr, GUIContent.none, barFillStyle);
            GUI.color = old;
        }
        else
        {
            Fill(fr, color);
        }
    }

    void DrawPanel(Rect r, GUIStyle style)
    {
        if (style != null)
        {
            GUI.Label(r, GUIContent.none, style);
        }
        else
        {
            PixelFrame(r);
        }
    }

    void ShadowLabel(Rect r, string text, GUIStyle style)
    {
        Color old = style.normal.textColor;

        style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style);

        style.normal.textColor = old;
        GUI.Label(r, text, style);
    }

    void EnsureStyles()
    {
        if (styled) return;
        styled = true;

        Font font = VisualUtil.UIFont();

        pixelName = new GUIStyle(GUI.skin.label)
        {
            fontSize = 30,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        pixelName.normal.textColor = Color.white;

        pixelMid = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        pixelMid.normal.textColor = Color.white;

        pixelSmall = new GUIStyle(pixelMid)
        {
            fontSize = 16,
            alignment = TextAnchor.MiddleCenter
        };
        pixelSmall.normal.textColor = Color.white;

        if (font != null)
        {
            pixelName.font = font;
            pixelMid.font = font;
            pixelSmall.font = font;
        }

        Texture2D panelTex = Resources.Load<Texture2D>("Art/duel_panel4");
        if (panelTex != null)
        {
            panelStyle = new GUIStyle { border = new RectOffset(48, 48, 48, 48) };
            panelStyle.normal.background = panelTex;
        }

        Texture2D slotTex = Resources.Load<Texture2D>("Art/duel_slot4");
        if (slotTex != null)
        {
            slotStyle = new GUIStyle { border = new RectOffset(44, 44, 44, 44) };
            slotStyle.normal.background = slotTex;
        }

        Texture2D trackTex = Resources.Load<Texture2D>("Art/duel_bar4_bg");
        Texture2D fillTex2 = Resources.Load<Texture2D>("Art/duel_bar4_fill");
        if (trackTex != null)
        {
            barBg = trackTex;
            barBgStyle = new GUIStyle { border = new RectOffset(12, 12, 12, 12) };
            barBgStyle.normal.background = trackTex;
        }
        if (fillTex2 != null)
        {
            barFillStyle = new GUIStyle { border = new RectOffset(12, 12, 12, 12) };
            barFillStyle.normal.background = fillTex2;
        }

        slotKeyStyle = new GUIStyle(pixelMid);
        slotKeyStyle.normal.textColor = new Color(0.32f, 0.19f, 0.08f);
        slotNameStyle = new GUIStyle(pixelSmall);
        slotNameStyle.normal.textColor = new Color(0.32f, 0.19f, 0.08f);
        slotCdStyle = new GUIStyle(pixelSmall);
        slotCdStyle.normal.textColor = new Color(0.42f, 0.26f, 0.12f);

        for (int i = 0; i < 4; i++)
            icons[i] = Resources.Load<Texture2D>("Art/skill_" + (i + 1));
    }

    static void Fill(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    static void PixelFrame(Rect r)
    {
        Fill(r, new Color(0.05f, 0.04f, 0.09f, 0.95f));

        Color b = new Color(0.95f, 0.95f, 0.9f, 1f);
        const float t = 4f;
        Fill(new Rect(r.x, r.y, r.width, t), b);
        Fill(new Rect(r.x, r.y + r.height - t, r.width, t), b);
        Fill(new Rect(r.x, r.y, t, r.height), b);
        Fill(new Rect(r.x + r.width - t, r.y, t, r.height), b);
    }
}
