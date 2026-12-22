using System.Collections;
using UnityEngine;

/// <summary>
/// 隐藏彩蛋：刀盾狗 Boss 走到巢穴时触发。
/// 塔防暂停，切成像素风 2D 地牢竞技场：奶龙魔王（玩家）对决刀盾狗勇士（AI）。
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
    const float GroundY = -3.0f;

    SpriteRenderer playerSr;
    SpriteRenderer enemySr;
    float playerX = -4.2f;
    float enemyX = 4.2f;

    float playerHp = 1500f;
    float playerMax = 1500f;
    float enemyHp = 1500f;
    float enemyMax = 1500f;

    const float PlayerSpeed = 7f;
    const float EnemySpeed = 4.6f;

    static readonly float[] PlayerCdTime = { 2.2f, 5f, 8f, 14f };
    static readonly float[] EnemyCdTime = { 3f, 5f, 7f, 15f };
    static readonly string[] PlayerSkillNames = { "龙爪斩", "龙息", "龙卷风", "咆哮" };

    float[] playerCd = new float[4];
    float[] enemyCd = new float[4];

    float enemyStun;
    float enemyHaste;

    Texture2D[] icons = new Texture2D[4];

    GUIStyle pixelName;
    GUIStyle pixelMid;
    GUIStyle pixelSmall;
    bool styled;

    // ---------------------------------------------------------- 入口

    public static bool Begin(HeroEnemy boss)
    {
        if (triggered || boss == null) return false;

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

            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.transform.position = arena + new Vector3(0f, 0.3f, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.backgroundColor = new Color(0.03f, 0.02f, 0.05f);
        }

        if (GameManager.I != null) GameManager.I.EnterDuel();

        BuildScene();

        Fx.Play(SfxId.WaveStart);
        Fx.Text(arena + new Vector3(0f, 4.6f, 0f), "隐藏彩蛋 · 魔王殿对决", new Color(1f, 0.85f, 0.35f), 26f, 2f);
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

    SpriteRenderer MakeSprite(string name, string resource, Vector3 pos, float worldWidth, int order, Vector2 pivot)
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

    void BuildScene()
    {
        // 背景
        MakeSprite("DuelBg", "Art/duel_bg", arena + new Vector3(0f, 0.3f, 6f), 20f, -100, new Vector2(0.5f, 0.5f));

        // 奶龙魔王（玩家，在左）
        playerSr = MakeSprite("NailongBoss", "Art/mowang_px",
                              arena + new Vector3(playerX, GroundY, 0f), 3.2f, 0, new Vector2(0.5f, 0.06f));

        // 刀盾狗勇士（AI，在右）
        enemySr = MakeSprite("DogWarrior", "Art/dog_px",
                             arena + new Vector3(enemyX, GroundY, 0f), 3.0f, 0, new Vector2(0.5f, 0.06f));
        enemySr.flipX = true;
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

        ApplyPositions();

        if (InputCompat.GetKeyDown(KeyCode.Alpha1)) TryPlayerSkill(0);
        if (InputCompat.GetKeyDown(KeyCode.Alpha2)) TryPlayerSkill(1);
        if (InputCompat.GetKeyDown(KeyCode.Alpha3)) TryPlayerSkill(2);
        if (InputCompat.GetKeyDown(KeyCode.Alpha4)) TryPlayerSkill(3);

        EnemyAI();
    }

    void MovePlayer(float dt)
    {
        float dir = 0f;
        if (InputCompat.GetKey(KeyCode.A) || InputCompat.GetKey(KeyCode.LeftArrow)) dir -= 1f;
        if (InputCompat.GetKey(KeyCode.D) || InputCompat.GetKey(KeyCode.RightArrow)) dir += 1f;

        if (dir == 0f) return;

        playerX = Mathf.Clamp(playerX + dir * PlayerSpeed * dt, -7.6f, 7.6f);
    }

    void MoveEnemy(float dt)
    {
        if (enemyStun > 0f) return;

        float gap = playerX - enemyX;
        if (Mathf.Abs(gap) <= 2.0f) return;

        float spd = EnemySpeed * (enemyHaste > 0f ? 1.5f : 1f);

        enemyX += Mathf.Sign(gap) * spd * dt;
        enemyX = Mathf.Clamp(enemyX, -7.6f, 7.6f);

        // 别贴脸
        if (Mathf.Abs(playerX - enemyX) < 2.0f)
            enemyX = playerX - Mathf.Sign(gap) * 2.0f;
    }

    void ApplyPositions()
    {
        if (playerSr != null)
        {
            playerSr.transform.position = arena + new Vector3(playerX, GroundY, 0f);
            playerSr.flipX = enemyX < playerX;
        }

        if (enemySr != null)
        {
            enemySr.transform.position = arena + new Vector3(enemyX, GroundY, 0f);
            enemySr.flipX = playerX < enemyX;
        }
    }

    // ---------------------------------------------------------- 技能（魔王）

    void TryPlayerSkill(int idx)
    {
        if (ended || playerCd[idx] > 0f) return;

        float dist = Mathf.Abs(playerX - enemyX);

        if (idx == 3)
        {
            // 4 咆哮：回血 + 眩晕
            playerHp = Mathf.Min(playerMax, playerHp + 260f);
            enemyStun = 2.2f;
            playerCd[idx] = PlayerCdTime[idx];
            Fx.Text(arena + new Vector3(playerX, GroundY + 4.2f, 0f), "+260",
                    new Color(0.5f, 1f, 0.6f), 22f);
            SpawnFx("Art/fx_spark", arena + new Vector3(playerX, GroundY + 1.8f, -0.2f), 2.6f, 0.35f, 0f);
            return;
        }

        float range = idx == 0 ? 4.6f : (idx == 1 ? 9f : 6f);
        if (dist > range)
        {
            Fx.Text(arena + new Vector3(playerX, GroundY + 4.2f, 0f), "够不着",
                    new Color(0.75f, 0.75f, 0.75f), 16f);
            return;
        }

        float dmg = idx == 0 ? 110f : (idx == 1 ? 155f : 120f);
        playerCd[idx] = PlayerCdTime[idx];

        // 特效：斩 / 火 / 风
        float midX = (playerX + enemyX) * 0.5f;
        if (idx == 0)
            SpawnFx("Art/fx_slash", arena + new Vector3(midX, GroundY + 1.9f, -0.2f), 2.8f, 0.25f, 0f);
        else if (idx == 1)
            SpawnFx("Art/fx_flame", arena + new Vector3(enemyX, GroundY + 2.0f, -0.2f), 3.0f, 0.35f, 0f);
        else
            SpawnFx("Art/fx_spark", arena + new Vector3(midX, GroundY + 1.6f, -0.2f), 3.4f, 0.35f, 0f);

        Lunge(playerSr, enemyX > playerX ? 0.6f : -0.6f);
        DamageEnemy(dmg);
    }

    void DamageEnemy(float dmg)
    {
        if (ended) return;

        enemyHp -= dmg;
        Fx.Damage(arena + new Vector3(enemyX, GroundY + 3.6f, 0f), dmg, new Color(1f, 0.92f, 0.4f));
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

        float dist = Mathf.Abs(playerX - enemyX);

        // 残血战吼
        if (enemyCd[3] <= 0f && enemyHp < enemyMax * 0.45f)
        {
            enemyCd[3] = EnemyCdTime[3];
            enemyHp = Mathf.Min(enemyMax, enemyHp + 200f);
            enemyHaste = 3f;
            Fx.Text(arena + new Vector3(enemyX, GroundY + 4.2f, 0f), "战吼!",
                    new Color(1f, 0.6f, 0.3f), 22f);
            SpawnFx("Art/fx_spark", arena + new Vector3(enemyX, GroundY + 1.8f, -0.2f), 2.4f, 0.3f, 0f);
            return;
        }

        // 飞盾（中距离）
        if (enemyCd[1] <= 0f && dist <= 10f && dist > 3.6f)
        {
            enemyCd[1] = EnemyCdTime[1];
            SpawnFx("Art/fx_slash", arena + new Vector3((playerX + enemyX) * 0.5f, GroundY + 1.9f, -0.2f), 2.4f, 0.25f, 0f);
            Lunge(enemySr, playerX > enemyX ? 0.5f : -0.5f);
            HitPlayer(95f, "飞盾");
            return;
        }

        if (dist <= 4.2f)
        {
            if (enemyCd[0] <= 0f)
            {
                enemyCd[0] = EnemyCdTime[0];
                SpawnFx("Art/fx_spark", arena + new Vector3(playerX, GroundY + 1.6f, -0.2f), 2.2f, 0.3f, 0f);
                Lunge(enemySr, playerX > enemyX ? 0.5f : -0.5f);
                HitPlayer(85f, "盾击");
                return;
            }

            if (enemyCd[2] <= 0f)
            {
                enemyCd[2] = EnemyCdTime[2];
                SpawnFx("Art/fx_slash", arena + new Vector3(playerX, GroundY + 1.9f, -0.2f), 2.8f, 0.3f, 0f);
                Lunge(enemySr, playerX > enemyX ? 0.5f : -0.5f);
                HitPlayer(130f, "连斩");
            }
        }
    }

    void HitPlayer(float dmg, string skillName)
    {
        if (ended) return;

        playerHp -= dmg;
        Fx.Damage(arena + new Vector3(playerX, GroundY + 3.6f, 0f), dmg, new Color(1f, 0.45f, 0.4f));
        Fx.Text(arena + new Vector3(playerX, GroundY + 4.2f, 0f), skillName,
                new Color(1f, 0.7f, 0.5f), 18f);
        Fx.Shake(0.2f, 0.16f);

        if (playerHp <= 0f)
        {
            playerHp = 0f;
            EndDuel(false);
        }
    }

    // ---------------------------------------------------------- 小动画

    void Lunge(SpriteRenderer target, float dx)
    {
        if (target != null && gameObject.activeInHierarchy)
            StartCoroutine(LungeRoutine(target, dx));
    }

    IEnumerator LungeRoutine(SpriteRenderer target, float dx)
    {
        Vector3 basePos = target.transform.position;

        float t = 0f;
        while (t < 0.07f)
        {
            t += Time.deltaTime;
            target.transform.position = basePos + new Vector3(dx * (t / 0.07f), 0f, 0f);
            yield return null;
        }

        t = 0f;
        while (t < 0.12f)
        {
            t += Time.deltaTime;
            target.transform.position = basePos + new Vector3(dx * (1f - t / 0.12f), 0f, 0f);
            yield return null;
        }

        target.transform.position = basePos;
    }

    void SpawnFx(string resource, Vector3 pos, float size, float life, float rot)
    {
        SpriteRenderer sr = MakeSprite("Fx", resource, pos, size, 5, new Vector2(0.5f, 0.5f));
        sr.transform.rotation = Quaternion.Euler(0f, 0f, rot);
        Destroy(sr.gameObject, life);
    }

    // ---------------------------------------------------------- 结束

    void EndDuel(bool win)
    {
        if (ended) return;

        ended = true;
        victory = win;
        endTimer = 1.4f;

        Fx.Text(arena + new Vector3(0f, 4.6f, 0f),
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

        if (victory)
        {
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

        // ---- 顶部：双方血条面板
        float pw = Mathf.Min(640f, w * 0.42f);
        DrawHpPanel(new Rect(24f, 20f, pw, 96f), "奶龙魔王", playerHp / playerMax, new Color(1f, 0.78f, 0.2f));
        DrawHpPanel(new Rect(w - pw - 24f, 20f, pw, 96f), "刀盾狗勇士", enemyHp / enemyMax, new Color(0.8f, 0.4f, 0.95f));

        // ---- 底部：四个技能槽
        const float slot = 150f;
        const float gap = 18f;
        float total = slot * 4f + gap * 3f;
        float bx = (w - total) * 0.5f;
        float by = h - slot - 26f;

        for (int i = 0; i < 4; i++)
        {
            Rect r = new Rect(bx + i * (slot + gap), by, slot, slot);
            PixelFrame(r);

            GUI.Label(new Rect(r.x + 10f, r.y + 6f, 34f, 28f), (i + 1).ToString(), pixelMid);

            if (icons[i] != null)
                GUI.DrawTexture(new Rect(r.x + slot - 58f, r.y + 8f, 48f, 48f), icons[i], ScaleMode.ScaleToFit, true);

            GUI.Label(new Rect(r.x, r.y + slot * 0.5f - 4f, slot, 30f), PlayerSkillNames[i], pixelSmall);

            float cd = playerCd[i];
            float cdK = Mathf.Clamp01(cd / PlayerCdTime[i]);

            Rect bar = new Rect(r.x + 10f, r.y + slot - 28f, slot - 20f, 14f);
            Fill(bar, new Color(0.12f, 0.12f, 0.16f, 1f));
            Fill(new Rect(bar.x + 2f, bar.y + 2f, (bar.width - 4f) * Mathf.Clamp01(1f - cdK), bar.height - 4f),
                 cd > 0f ? new Color(0.35f, 0.65f, 0.85f, 1f) : new Color(0.45f, 0.9f, 1f, 1f));

            if (cd > 0f)
                GUI.Label(new Rect(r.x, r.y + slot - 54f, slot, 22f), cd.ToString("F1"), pixelSmall);
        }

        // ---- 操作提示
        GUI.Label(new Rect(0f, h - 24f, w, 22f),
                  "A / D 移动   ·   1 龙爪斩   2 龙息   3 龙卷风   4 咆哮", pixelSmall);

        if (ended)
        {
            Fill(new Rect(0f, h * 0.5f - 52f, w, 104f), new Color(0f, 0f, 0f, 0.55f));
            string msg = victory ? "魔 王 胜 利 !" : "魔 王 战 败 ...";

            var style = new GUIStyle(pixelMid)
            {
                fontSize = 44,
                alignment = TextAnchor.MiddleCenter
            };
            style.normal.textColor = victory ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.45f, 0.45f);

            GUI.Label(new Rect(0f, h * 0.5f - 38f, w, 76f), msg, style);
        }
    }

    void DrawHpPanel(Rect r, string name, float v01, Color color)
    {
        PixelFrame(r);
        GUI.Label(new Rect(r.x + 18f, r.y + 6f, r.width - 36f, 34f), name, pixelName);
        PixelBar(new Rect(r.x + 18f, r.y + 50f, r.width - 36f, 30f), v01, color);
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

        for (int i = 0; i < 4; i++)
        {
            icons[i] = Resources.Load<Texture2D>("Art/icon_" + (i + 1));
            if (icons[i] != null) icons[i].filterMode = FilterMode.Point;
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
        Fill(r, new Color(0.05f, 0.04f, 0.09f, 0.95f));

        Color b = new Color(0.95f, 0.95f, 0.9f, 1f);
        const float t = 4f;
        Fill(new Rect(r.x, r.y, r.width, t), b);
        Fill(new Rect(r.x, r.y + r.height - t, r.width, t), b);
        Fill(new Rect(r.x, r.y, t, r.height), b);
        Fill(new Rect(r.x + r.width - t, r.y, t, r.height), b);
        Fill(new Rect(r.x + t, r.y + t, r.width - t * 2f, 2f), new Color(0.35f, 0.3f, 0.45f, 1f));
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
}
