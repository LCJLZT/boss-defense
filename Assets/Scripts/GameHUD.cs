using UnityEngine;

/// <summary>
/// HUD：用 OnGUI 绘制，不用 Canvas。
/// 显示魔力 / 波次 / 巢穴血条 / 下一波预告 / 开波横幅 / 操作提示 / 胜负结算。
/// </summary>
public class GameHUD : MonoBehaviour
{
    const float PanelX = 14f;
    const float PanelY = 12f;
    const float PanelW = 322f;
    const float PanelH = 214f;

    GUIStyle textStyle;
    GUIStyle smallStyle;
    GUIStyle centerStyle;
    GUIStyle bigStyle;
    GUIStyle buttonStyle;

    PlacementSystem cachedPS;

    void EnsureStyles()
    {
        if (textStyle != null) return;

        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
        textStyle.normal.textColor = Color.white;

        // 用系统中文字体，避免打包后中文变方块
        Font font = VisualUtil.UIFont();
        if (font != null) textStyle.font = font;

        smallStyle = new GUIStyle(textStyle) { fontSize = 12, fontStyle = FontStyle.Normal };
        smallStyle.normal.textColor = new Color(0.76f, 0.81f, 0.9f);

        centerStyle = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleCenter };

        bigStyle = new GUIStyle(textStyle) { fontSize = 28, alignment = TextAnchor.MiddleCenter };

        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, fontStyle = FontStyle.Bold };
        if (font != null) buttonStyle.font = font;
    }

    static void Fill(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    static void Bar(Rect r, float value01, Color fill)
    {
        Fill(r, new Color(0f, 0f, 0f, 0.55f));
        float w = (r.width - 2f) * Mathf.Clamp01(value01);
        if (w > 0f) Fill(new Rect(r.x + 1f, r.y + 1f, w, r.height - 2f), fill);
    }

    void OnGUI()
    {
        EnsureStyles();

        DrawPanel();
        DrawNextWave();
        DrawBanner();

        if (ShopSystem.I != null && ShopSystem.I.IsOpen)
            DrawShop();

        if (GameManager.I != null && GameManager.I.State != "playing")
            DrawOverlay();
    }

    void DrawPanel()
    {
        Fill(new Rect(PanelX, PanelY, PanelW, PanelH), new Color(0.05f, 0.06f, 0.09f, 0.85f));
        Fill(new Rect(PanelX, PanelY, PanelW, 2f), new Color(0.32f, 0.78f, 1f, 0.9f));

        float cy = PanelY + 10f;

        // 魔力
        if (ManaSystem.I != null)
        {
            GUI.Label(new Rect(PanelX + 12f, cy, 200f, 20f),
                      "魔力   " + Mathf.FloorToInt(ManaSystem.I.Mana), textStyle);
            GUI.Label(new Rect(PanelX + 210f, cy + 2f, 100f, 18f),
                      "/ " + Mathf.FloorToInt(ManaSystem.I.maxMana), smallStyle);
            Bar(new Rect(PanelX + 12f, cy + 22f, PanelW - 24f, 8f), ManaSystem.I.Mana01,
                new Color(0.3f, 0.72f, 1f));
            cy += 38f;

            GUI.Label(new Rect(PanelX + 12f, cy, 300f, 20f),
                      "鬼币   " + Mathf.FloorToInt(ManaSystem.I.Ghost), textStyle);
            cy += 26f;
        }

        // 波次
        WaveManager wm = WaveManager.I;
        if (wm != null)
        {
            int total = Mathf.Max(1, wm.totalWaves);
            int cur = Mathf.Clamp(wm.currentWave + 1, 1, total);

            GUI.Label(new Rect(PanelX + 12f, cy, 260f, 20f),
                      "波次   " + cur + " / " + total, textStyle);
            GUI.Label(new Rect(PanelX + 128f, cy + 2f, 190f, 18f),
                      "敌人 " + wm.aliveCount + " · 小怪 " + Minion.All.Count, smallStyle);

            Bar(new Rect(PanelX + 12f, cy + 22f, PanelW - 24f, 8f),
                (cur - 1f + (wm.Spawning ? 0.5f : 0f)) / total,
                new Color(0.95f, 0.72f, 0.25f));

            cy += 38f;

            if (wm.NextWaveCountdown > 0f)
            {
                GUI.Label(new Rect(PanelX + 12f, cy, 300f, 18f),
                          "准备中…", smallStyle);
            }
            else if (wm.Spawning)
            {
                GUI.Label(new Rect(PanelX + 12f, cy, 300f, 18f), "正在出怪…", smallStyle);
            }
            else
            {
                GUI.Label(new Rect(PanelX + 12f, cy, 300f, 18f),
                          "击杀 " + wm.Killed + "   漏怪 " + wm.Leaked, smallStyle);
            }
            cy += 24f;
        }

        // 巢穴
        if (Nest.I != null)
        {
            GUI.Label(new Rect(PanelX + 12f, cy, 300f, 20f),
                      "巢穴 Lv." + Nest.I.level + "   " + Mathf.CeilToInt(Nest.I.Hp) + " / " + Mathf.FloorToInt(Nest.I.maxHp),
                      textStyle);
            Bar(new Rect(PanelX + 12f, cy + 22f, PanelW - 24f, 8f), Nest.I.Hp01,
                new Color(0.85f, 0.35f, 0.85f));
        }

        DrawHint();
    }

    void DrawNextWave()
    {
        WaveManager wm = WaveManager.I;
        if (wm == null || wm.NextWaveCountdown <= 0f) return;

        int number;
        WaveManager.Wave wave;
        if (!wm.TryPeekNextWave(out number, out wave)) return;

        const float h = 66f;
        float y = PanelY + PanelH + 8f;

        Fill(new Rect(PanelX, y, PanelW, h), new Color(0.05f, 0.06f, 0.09f, 0.85f));
        Fill(new Rect(PanelX, y, 3f, h), new Color(1f, 0.72f, 0.25f, 0.95f));

        GUI.Label(new Rect(PanelX + 12f, y + 5f, 240f, 20f),
                  "下一波 " + wm.NextWaveCountdown.ToString("F1") + " 秒", textStyle);

        int scaledHp = Mathf.RoundToInt(wave.hp * wm.waveHpMultiplier * (1f + wm.hpScalePerWave * (number - 1)));

        string comp = "";
        if (wave.groups != null)
        {
            for (int i = 0; i < wave.groups.Count; i++)
            {
                if (i > 0) comp += " + ";
                comp += Balance.HeroName(wave.groups[i].kind) + "×" + wave.groups[i].count;
            }
        }

        GUI.Label(new Rect(PanelX + 12f, y + 26f, PanelW - 20f, 18f),
                  "第 " + number + " 波 · " + wave.TotalCount + " 只 · 血量 " + scaledHp,
                  smallStyle);
        GUI.Label(new Rect(PanelX + 12f, y + 44f, PanelW - 20f, 18f), comp, smallStyle);
    }

    void DrawBanner()
    {
        WaveManager wm = WaveManager.I;
        if (wm == null || string.IsNullOrEmpty(wm.Announcement)) return;

        const float life = 2f;
        float age = Time.time - wm.AnnouncementTime;
        if (age > life) return;

        float alpha = Mathf.Clamp01(1f - age / life);

        Color old = bigStyle.normal.textColor;
        bigStyle.normal.textColor = new Color(1f, 0.85f, 0.32f, Mathf.Clamp01(alpha * 1.4f));
        GUI.Label(new Rect(0f, Screen.height * 0.16f, Screen.width, 44f), wm.Announcement, bigStyle);
        bigStyle.normal.textColor = old;
    }

    void DrawHint()
    {
        PlacementSystem ps = FindPS();
        int selected = ps != null ? ps.Selected : 0;

        const float w = 600f;
        const float h = 70f;
        float x = PanelX;
        float y = Screen.height - h - 14f;

        Fill(new Rect(x, y, w, h), new Color(0.05f, 0.06f, 0.09f, 0.82f));

        Color oldText = textStyle.normal.textColor;

        textStyle.normal.textColor = selected == 0 ? new Color(0.45f, 0.9f, 1f) : Color.white;
        GUI.Label(new Rect(x + 12f, y + 8f, 190f, 22f), "[1] 怪兽   15", textStyle);

        textStyle.normal.textColor = selected == 1 ? new Color(0.45f, 0.9f, 1f) : Color.white;
        GUI.Label(new Rect(x + 170f, y + 8f, 170f, 22f), "[2] 陷阱   10", textStyle);

        textStyle.normal.textColor = selected == 2 ? new Color(0.45f, 0.9f, 1f) : Color.white;
        GUI.Label(new Rect(x + 330f, y + 8f, 250f, 22f), "[3] 筑墙   12", textStyle);

        textStyle.normal.textColor = oldText;

        GUI.Label(new Rect(x + 12f, y + 34f, 570f, 20f),
                  "怪兽只能放生成台 · 左键放置 · 右键拆墙（退 6）· Esc 取消", smallStyle);

        if (ps != null && ps.HasMessage)
            GUI.Label(new Rect(x + 12f, y + 50f, 560f, 18f), ps.Message, smallStyle);
        else
            GUI.Label(new Rect(x + 12f, y + 50f, 560f, 18f),
                      "击杀 +5 魔力 +1 鬼币 · 同兵种同级 3 米内自动合成",
                      smallStyle);
    }

    PlacementSystem FindPS()
    {
        if (cachedPS != null) return cachedPS;
#if UNITY_2023_1_OR_NEWER
        cachedPS = Object.FindFirstObjectByType<PlacementSystem>();
#else
        cachedPS = Object.FindObjectOfType<PlacementSystem>();
#endif
        return cachedPS;
    }

    void DrawShop()
    {
        ShopSystem shop = ShopSystem.I;
        if (shop == null) return;

        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.62f));

        const float w = 660f;
        const float h = 452f;
        Rect box = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.5f - h * 0.5f, w, h);

        Fill(box, new Color(0.07f, 0.08f, 0.12f, 0.98f));
        Fill(new Rect(box.x, box.y, box.width, 3f), new Color(0.45f, 0.85f, 1f, 0.95f));

        GUI.Label(new Rect(box.x, box.y + 14f, w, 34f),
                  "第 " + shop.ClearedWave + " 波结束 · 商店", bigStyle);

        if (ManaSystem.I != null)
            GUI.Label(new Rect(box.x + 20f, box.y + 58f, w - 40f, 24f),
                      "鬼币   " + Mathf.FloorToInt(ManaSystem.I.Ghost), textStyle);

        float x = box.x + 20f;
        float y = box.y + 96f;
        float bw = w - 40f;
        float bh = 44f;

        if (Nest.I != null)
        {
            bool can = shop.CanUpgradeNest;
            string txt = can
                ? "升级巢穴  Lv." + Nest.I.level + " → " + (Nest.I.level + 1) + "      " + shop.NestUpgradeCost + " 鬼币"
                : "巢穴已满级  Lv." + Nest.I.level;

            if (GUI.Button(new Rect(x, y, bw, bh), txt, buttonStyle) && can) shop.BuyNestUpgrade();
            y += bh + 9f;
        }

        if (GUI.Button(new Rect(x, y, bw, bh),
                       "随机高阶怪兽（等级 = 巢穴等级）      " + shop.highMonsterCost + " 鬼币", buttonStyle))
            shop.BuyHighMonster();
        y += bh + 9f;

        if (GUI.Button(new Rect(x, y, bw, bh),
                       (shop.RageArmed ? "狂暴（下一波已生效）"
                                       : "狂暴：下一波伤害 +50%      " + shop.rageCost + " 鬼币"), buttonStyle))
            shop.BuyRage();
        y += bh + 9f;

        if (GUI.Button(new Rect(x, y, bw, bh),
                       "治疗：全体怪兽回满血      " + shop.healCost + " 鬼币", buttonStyle))
            shop.BuyHeal();
        y += bh + 12f;

        if (shop.HasMessage)
            GUI.Label(new Rect(x, y, bw, 22f), shop.Message, smallStyle);
        y += 28f;

        if (GUI.Button(new Rect(x, y, bw, 48f), "开始下一波", buttonStyle))
            shop.Close();
    }

    void DrawOverlay()
    {
        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.6f));

        bool win = GameManager.I.State == "win";
        int killed = WaveManager.I != null ? WaveManager.I.Killed : 0;
        int leaked = WaveManager.I != null ? WaveManager.I.Leaked : 0;
        int wave = WaveManager.I != null
            ? Mathf.Clamp(WaveManager.I.currentWave + 1, 1, Mathf.Max(1, WaveManager.I.totalWaves))
            : 0;
        float time = GameManager.I.ElapsedTime;

        var box = new Rect(Screen.width * 0.5f - 230f, Screen.height * 0.5f - 150f, 460f, 300f);
        Fill(box, new Color(0.06f, 0.07f, 0.11f, 0.97f));
        Fill(new Rect(box.x, box.y, box.width, 3f),
             win ? new Color(0.35f, 0.95f, 0.6f, 0.95f) : new Color(1f, 0.35f, 0.3f, 0.95f));

        Color oldText = bigStyle.normal.textColor;
        bigStyle.normal.textColor = win ? new Color(0.55f, 1f, 0.7f) : new Color(1f, 0.5f, 0.45f);
        GUI.Label(new Rect(box.x, box.y + 30f, box.width, 44f),
                  win ? "守住全部波次，胜利！" : "巢穴被攻破", bigStyle);
        bigStyle.normal.textColor = oldText;

        GUI.Label(new Rect(box.x, box.y + 92f, box.width, 24f),
                  "坚持到第 " + wave + " 波", centerStyle);
        GUI.Label(new Rect(box.x, box.y + 118f, box.width, 24f),
                  "击杀 " + killed + "   漏怪 " + leaked + "   用时 " + time.ToString("F1") + " 秒", centerStyle);
        GUI.Label(new Rect(box.x, box.y + 144f, box.width, 24f),
                  "点击「重新开始」或按 R 再试一次", centerStyle);

        const float bw = 150f;
        float by = box.y + box.height - 76f;
        float cx = box.x + box.width * 0.5f;

        if (GUI.Button(new Rect(cx - bw - 8f, by, bw, 42f), "重新开始（R）", buttonStyle))
            GameManager.I.Restart();

        if (GUI.Button(new Rect(cx + 8f, by, bw, 42f), "退出游戏（Esc）", buttonStyle))
            GameManager.I.QuitGame();
    }
}
