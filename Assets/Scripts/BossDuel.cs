using UnityEngine;

/// <summary>
/// 隐藏彩蛋：刀盾狗 Boss 走到巢穴时触发。
/// 塔防玩法暂停，镜头切到 3D 圆台，奶龙魔王（玩家）和刀盾狗勇士（AI）单挑。
/// 双方各有 4 个技能。魔王赢 → Boss 阵亡、回到塔防继续；魔王输 → 巢穴被攻破。
/// 界面整块换成像素风。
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
    float savedOrthoSize;
    float savedFov;
    bool savedOrtho;

    readonly Vector3 arena = new Vector3(200f, 0f, 200f);

    Transform player;   // 奶龙魔王
    Transform enemy;    // 刀盾狗勇士

    float playerHp = 1500f;
    float playerMax = 1500f;
    float enemyHp = 1500f;
    float enemyMax = 1500f;

    const float PlayerSpeed = 6f;
    const float EnemySpeed = 4.4f;

    static readonly float[] PlayerCdTime = { 2.2f, 5f, 8f, 14f };
    static readonly float[] EnemyCdTime = { 3f, 5f, 7f, 15f };
    static readonly string[] PlayerSkillNames = { "龙爪斩", "龙息", "龙卷风", "咆哮" };

    float[] playerCd = new float[4];
    float[] enemyCd = new float[4];

    float enemyStun;
    float enemyHaste;

    GUIStyle pixelMid;
    GUIStyle pixelSmall;
    bool styled;

    // ---------------------------------------------------------- 入口

    public static bool Begin(HeroEnemy boss)
    {
        if (triggered) return false;
        if (boss == null) return false;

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
        }

        if (GameManager.I != null) GameManager.I.EnterDuel();

        BuildArena();

        player = BuildCharacter("NailongBoss", "Art/mowang", arena + new Vector3(-5.5f, 0f, 0f), 5.2f);
        enemy = BuildCharacter("DogWarrior", "Art/hero_boss", arena + new Vector3(5.5f, 0f, 0f), 4.2f);

        if (cam != null)
        {
            cam.orthographic = false;
            cam.fieldOfView = 55f;
            cam.transform.position = arena + new Vector3(0f, 17f, -17f);
            cam.transform.rotation = Quaternion.LookRotation(
                arena + new Vector3(0f, 2f, 0f) - cam.transform.position, Vector3.up);
        }

        Fx.Play(SfxId.WaveStart);
        Fx.Text(arena + new Vector3(0f, 8f, 0f), "隐藏彩蛋 · 魔王对决", new Color(1f, 0.85f, 0.35f), 26f, 2f);
    }

    void OnDestroy()
    {
        if (I == this)
        {
            I = null;
            triggered = false;
        }
    }

    // ---------------------------------------------------------- 场景

    static Material LitColor(Color c)
    {
        Shader shader = VisualUtil.LitShader();
        if (shader == null) return null;

        var m = new Material(shader);
        VisualUtil.SetColor(m, c);
        return m;
    }

    void BuildArena()
    {
        var root = new GameObject("DuelArena");
        root.transform.position = arena;

        Material floorMat = LitColor(new Color(0.14f, 0.11f, 0.12f));
        Material pillarMat = LitColor(new Color(0.28f, 0.22f, 0.2f));
        Material rimMat = LitColor(new Color(0.85f, 0.32f, 0.1f));

        // 圆台
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        floor.name = "Floor";
        floor.transform.SetParent(root.transform, false);
        floor.transform.localPosition = new Vector3(0f, -0.12f, 0f);
        floor.transform.localScale = new Vector3(26f, 0.12f, 26f);
        Object.Destroy(floor.GetComponent<Collider>());
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;

        // 火圈装饰（低矮的环）
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16f;
            Vector3 p = new Vector3(Mathf.Cos(a) * 13.2f, 0.12f, Mathf.Sin(a) * 13.2f);

            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "Rim";
            block.transform.SetParent(root.transform, false);
            block.transform.localPosition = p;
            block.transform.localRotation = Quaternion.Euler(0f, -i * 22.5f, 0f);
            block.transform.localScale = new Vector3(2.6f, 0.35f, 0.7f);
            Object.Destroy(block.GetComponent<Collider>());
            block.GetComponent<Renderer>().sharedMaterial = (i % 4 == 0) ? rimMat : pillarMat;
        }

        // 一圈石柱
        for (int i = 0; i < 8; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / 8f;
            Vector3 p = new Vector3(Mathf.Cos(a) * 15.5f, 3f, Mathf.Sin(a) * 15.5f);

            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "Pillar";
            pillar.transform.SetParent(root.transform, false);
            pillar.transform.localPosition = p;
            pillar.transform.localScale = new Vector3(2.2f, 3.2f, 2.2f);
            Object.Destroy(pillar.GetComponent<Collider>());
            pillar.GetComponent<Renderer>().sharedMaterial = pillarMat;
        }
    }

    Transform BuildCharacter(string name, string resource, Vector3 pos, float size)
    {
        var root = new GameObject(name);
        root.transform.position = pos;

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Art";
        quad.transform.SetParent(root.transform, false);
        quad.transform.localPosition = new Vector3(0f, size * 0.5f, 0f);
        quad.transform.localScale = new Vector3(size, size, 1f);
        Object.Destroy(quad.GetComponent<Collider>());

        Texture2D tex = Resources.Load<Texture2D>(resource);
        if (tex != null)
        {
            Shader shader = VisualUtil.LitShader();
            if (shader != null)
            {
                var mat = new Material(shader);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                VisualUtil.SetColor(mat, Color.white);
                quad.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }

        quad.AddComponent<Billboard>();

        // 脚下影子
        GameObject shadow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shadow.name = "Shadow";
        shadow.transform.SetParent(root.transform, false);
        shadow.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        shadow.transform.localScale = new Vector3(size * 0.6f, 0.01f, size * 0.6f);
        Object.Destroy(shadow.GetComponent<Collider>());
        shadow.GetComponent<Renderer>().sharedMaterial = LitColor(new Color(0.02f, 0.02f, 0.03f));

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

        for (int i = 0; i < 4; i++)
        {
            if (playerCd[i] > 0f) playerCd[i] -= dt;
            if (enemyCd[i] > 0f) enemyCd[i] -= dt;
        }

        if (enemyStun > 0f) enemyStun -= dt;
        if (enemyHaste > 0f) enemyHaste -= dt;

        MovePlayer(dt);
        MoveEnemy(dt);

        if (InputCompat.GetKeyDown(KeyCode.Alpha1)) TryPlayerSkill(0);
        if (InputCompat.GetKeyDown(KeyCode.Alpha2)) TryPlayerSkill(1);
        if (InputCompat.GetKeyDown(KeyCode.Alpha3)) TryPlayerSkill(2);
        if (InputCompat.GetKeyDown(KeyCode.Alpha4)) TryPlayerSkill(3);

        EnemyAI();
    }

    void MovePlayer(float dt)
    {
        Vector3 dir = Vector3.zero;
        if (InputCompat.GetKey(KeyCode.W) || InputCompat.GetKey(KeyCode.UpArrow)) dir.z += 1f;
        if (InputCompat.GetKey(KeyCode.S) || InputCompat.GetKey(KeyCode.DownArrow)) dir.z -= 1f;
        if (InputCompat.GetKey(KeyCode.A) || InputCompat.GetKey(KeyCode.LeftArrow)) dir.x -= 1f;
        if (InputCompat.GetKey(KeyCode.D) || InputCompat.GetKey(KeyCode.RightArrow)) dir.x += 1f;

        if (dir.sqrMagnitude < 0.001f) return;

        dir.Normalize();
        Vector3 p = player.position + dir * (PlayerSpeed * dt);
        p.y = 0f;
        player.position = ClampToArena(p, 11.5f);
    }

    void MoveEnemy(float dt)
    {
        if (enemyStun > 0f) return;

        Vector3 to = player.position - enemy.position;
        to.y = 0f;

        float dist = to.magnitude;
        if (dist <= 2.6f) return;

        float spd = EnemySpeed * (enemyHaste > 0f ? 1.5f : 1f);
        Vector3 p = enemy.position + to.normalized * (spd * dt);
        p.y = 0f;
        enemy.position = ClampToArena(p, 11.5f);
    }

    Vector3 ClampToArena(Vector3 p, float radius)
    {
        Vector3 d = p - arena;
        d.y = 0f;
        if (d.magnitude > radius)
        {
            d = d.normalized * radius;
            p = arena + d;
        }
        p.y = 0f;
        return p;
    }

    // ---------------------------------------------------------- 技能（魔王）

    void TryPlayerSkill(int idx)
    {
        if (ended || playerCd[idx] > 0f) return;

        float dist = FlatDist(player.position, enemy.position);

        if (idx == 3)
        {
            // 4 咆哮：回血 + 眩晕
            playerHp = Mathf.Min(playerMax, playerHp + 260f);
            enemyStun = 2.2f;
            playerCd[idx] = PlayerCdTime[idx];
            Fx.Text(player.position + Vector3.up * 5.4f, "+260", new Color(0.5f, 1f, 0.6f), 22f);
            SpawnBurst(player.position, new Color(1f, 0.78f, 0.25f), 5.5f);
            return;
        }

        float range = idx == 0 ? 4.6f : (idx == 1 ? 9f : 6f);
        if (dist > range)
        {
            Fx.Text(player.position + Vector3.up * 5.4f, "够不着", new Color(0.75f, 0.75f, 0.75f), 16f);
            return;
        }

        float dmg = idx == 0 ? 110f : (idx == 1 ? 155f : 120f);

        playerCd[idx] = PlayerCdTime[idx];
        DamageEnemy(dmg, idx);
    }

    void DamageEnemy(float dmg, int skill)
    {
        if (ended) return;

        enemyHp -= dmg;
        Fx.Damage(enemy.position + Vector3.up * 4.6f, dmg, new Color(1f, 0.92f, 0.4f));
        Fx.Shake(0.16f, 0.14f);
        SpawnBurst(enemy.position, new Color(1f, 0.8f, 0.3f), skill == 2 ? 7f : 4.5f);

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

        float dist = FlatDist(player.position, enemy.position);

        // 残血战吼
        if (enemyCd[3] <= 0f && enemyHp < enemyMax * 0.45f)
        {
            enemyCd[3] = EnemyCdTime[3];
            enemyHp = Mathf.Min(enemyMax, enemyHp + 200f);
            enemyHaste = 3f;
            Fx.Text(enemy.position + Vector3.up * 4.6f, "战吼!", new Color(1f, 0.6f, 0.3f), 22f);
            return;
        }

        // 飞盾（中距离）
        if (enemyCd[1] <= 0f && dist <= 10f && dist > 3.6f)
        {
            enemyCd[1] = EnemyCdTime[1];
            HitPlayer(95f, "飞盾");
            return;
        }

        if (dist <= 4.2f)
        {
            if (enemyCd[0] <= 0f)
            {
                enemyCd[0] = EnemyCdTime[0];
                HitPlayer(85f, "盾击");
                return;
            }

            if (enemyCd[2] <= 0f)
            {
                enemyCd[2] = EnemyCdTime[2];
                HitPlayer(130f, "连斩");
            }
        }
    }

    void HitPlayer(float dmg, string skillName)
    {
        if (ended) return;

        playerHp -= dmg;
        Fx.Damage(player.position + Vector3.up * 4.6f, dmg, new Color(1f, 0.45f, 0.4f));
        Fx.Text(player.position + Vector3.up * 5.4f, skillName, new Color(1f, 0.7f, 0.5f), 18f);
        Fx.Shake(0.2f, 0.16f);
        SpawnBurst(player.position, new Color(0.9f, 0.35f, 0.35f), 4f);

        if (playerHp <= 0f)
        {
            playerHp = 0f;
            EndDuel(false);
        }
    }

    // ---------------------------------------------------------- 结束

    void EndDuel(bool win)
    {
        if (ended) return;

        ended = true;
        victory = win;
        endTimer = 1.4f;

        Fx.Text(arena + new Vector3(0f, 8.5f, 0f),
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
        }

        if (victory)
        {
            // 魔王赢了：刀盾狗 Boss 阵亡，塔防继续（第 10 波结束 → 胜利）
            if (bossHero != null) bossHero.TakeDamage(bossHero.maxHp * 99f);
            if (GameManager.I != null) GameManager.I.ResumePlay();
        }
        else
        {
            if (GameManager.I != null) GameManager.I.Lose();
        }

        Destroy(gameObject);
    }

    // ---------------------------------------------------------- 像素风界面

    void OnGUI()
    {
        if (!running) return;

        EnsureStyles();

        float w = Screen.width;
        float h = Screen.height;

        // 左上：魔王
        PixelFrame(new Rect(20f, 18f, 388f, 82f));
        GUI.Label(new Rect(36f, 20f, 360f, 28f), "奶龙魔王", pixelMid);
        PixelBar(new Rect(36f, 54f, 356f, 28f), playerHp / playerMax, new Color(1f, 0.78f, 0.2f));

        // 右上：刀盾狗
        PixelFrame(new Rect(w - 408f, 18f, 388f, 82f));
        GUI.Label(new Rect(w - 392f, 20f, 360f, 28f), "刀盾狗勇士", pixelMid);
        PixelBar(new Rect(w - 392f, 54f, 356f, 28f), enemyHp / enemyMax, new Color(0.8f, 0.4f, 0.95f));

        // 底部：四个技能槽
        const float slot = 96f;
        const float gap = 14f;
        float total = slot * 4f + gap * 3f;
        float bx = (w - total) * 0.5f;
        float by = h - slot - 26f;

        for (int i = 0; i < 4; i++)
        {
            Rect r = new Rect(bx + i * (slot + gap), by, slot, slot);
            PixelFrame(r);

            GUI.Label(new Rect(r.x + 6f, r.y + 2f, 30f, 22f), (i + 1).ToString(), pixelSmall);
            GUI.Label(new Rect(r.x, r.y + 30f, r.width, 24f), PlayerSkillNames[i], pixelSmall);

            if (playerCd[i] > 0f)
            {
                float k = Mathf.Clamp01(playerCd[i] / PlayerCdTime[i]);
                Fill(new Rect(r.x + 5f, r.y + 5f, slot - 10f, (slot - 10f) * k), new Color(0f, 0f, 0f, 0.62f));
                GUI.Label(new Rect(r.x, r.y + slot - 26f, r.width, 22f), playerCd[i].ToString("F1"), pixelSmall);
            }
        }

        // 操作提示
        GUI.Label(new Rect(0f, h - 26f, w, 24f),
                  "WASD 移动   ·   1 龙爪斩   2 龙息   3 龙卷风   4 咆哮", pixelSmall);

        if (ended)
        {
            Fill(new Rect(0f, h * 0.5f - 46f, w, 92f), new Color(0f, 0f, 0f, 0.55f));
            string msg = victory ? "魔 王 胜 利 !" : "魔 王 战 败 ...";
            Color old = pixelMid.normal.textColor;
            pixelMid.normal.textColor = victory ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.45f, 0.45f);

            GUI.skin.label.alignment = TextAnchor.MiddleCenter;
            GUIStyle center = new GUIStyle(pixelMid) { fontSize = 40, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(0f, h * 0.5f - 36f, w, 72f), msg, center);

            pixelMid.normal.textColor = old;
        }
    }

    void EnsureStyles()
    {
        if (styled) return;
        styled = true;

        Font font = VisualUtil.UIFont();

        pixelMid = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        pixelMid.normal.textColor = Color.white;

        pixelSmall = new GUIStyle(pixelMid)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        pixelSmall.normal.textColor = Color.white;

        if (font != null)
        {
            pixelMid.font = font;
            pixelSmall.font = font;
        }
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
        Fill(r, new Color(0.06f, 0.05f, 0.10f, 0.92f));

        Color b = new Color(0.96f, 0.96f, 0.9f, 1f);
        Fill(new Rect(r.x, r.y, r.width, 4f), b);
        Fill(new Rect(r.x, r.y + r.height - 4f, r.width, 4f), b);
        Fill(new Rect(r.x, r.y, 4f, r.height), b);
        Fill(new Rect(r.x + r.width - 4f, r.y, 4f, r.height), b);
    }

    static void PixelBar(Rect r, float v01, Color col)
    {
        Fill(new Rect(r.x, r.y, r.width, r.height), new Color(0.1f, 0.08f, 0.07f, 1f));

        const int cells = 24;
        float cw = (r.width - 6f) / cells;
        int lit = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(v01) * cells), 0, cells);

        for (int i = 0; i < lit; i++)
            Fill(new Rect(r.x + 3f + i * cw, r.y + 3f, cw - 2f, r.height - 6f), col);
    }

    // ---------------------------------------------------------- 辅助

    static float FlatDist(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    void SpawnBurst(Vector3 center, Color color, float radius)
    {
        var go = new GameObject("Burst");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = 40;
        lr.startWidth = 0.09f;
        lr.endWidth = 0.09f;
        lr.material = VisualUtil.LineMaterial();
        lr.startColor = color;
        lr.endColor = color;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        for (int i = 0; i < 40; i++)
        {
            float a = i * Mathf.PI * 2f / 40f;
            lr.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, 0.14f, center.z + Mathf.Sin(a) * radius));
        }

        Destroy(go, 0.35f);
    }
}
