using UnityEngine;

/// <summary>
/// HUD：用 OnGUI 绘制，不用 Canvas。
/// 显示魔力 / 波次 / 巢穴血条 / 下一波预告 / 开波横幅 / 操作提示 / 胜负结算。
/// </summary>
public class GameHUD : MonoBehaviour
{
    const float PanelX = 14f;
    const float PanelY = 12f;
    const float PanelW = 280f;
    const float PanelH = 162f;

    GUIStyle hudPanelStyle;
    GUIStyle textStyle;
    GUIStyle smallStyle;
    GUIStyle centerStyle;
    GUIStyle bigStyle;
    GUIStyle buttonStyle;

    PlacementSystem cachedPS;

    void EnsureStyles()
    {
        if (textStyle != null) return;

        Texture2D hudTex = Resources.Load<Texture2D>("Art/ui_hud_panel");
        if (hudTex != null)
        {
            hudPanelStyle = new GUIStyle();
            hudPanelStyle.normal.background = hudTex;
            hudPanelStyle.border = new RectOffset(26, 26, 26, 26);
        }

        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
        textStyle.normal.textColor = new Color(1f, 0.96f, 0.88f);
        textStyle.clipping = TextClipping.Overflow;

        // 用系统中文字体，避免打包后中文变方块
        Font font = VisualUtil.UIFont();
        if (font != null) textStyle.font = font;

        smallStyle = new GUIStyle(textStyle) { fontSize = 11, fontStyle = FontStyle.Normal };
        smallStyle.normal.textColor = new Color(0.76f, 0.81f, 0.9f);
        smallStyle.clipping = TextClipping.Overflow;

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

    static Texture2D barTrack;

    static void Bar(Rect r, float value01, Color fill)
    {
        if (barTrack == null) barTrack = Resources.Load<Texture2D>("Art/ui_bar");

        if (barTrack != null) GUI.DrawTexture(r, barTrack, ScaleMode.StretchToFill, true);
        else Fill(r, new Color(0f, 0f, 0f, 0.55f));

        float w = (r.width - 6f) * Mathf.Clamp01(value01);
        if (w > 0f) Fill(new Rect(r.x + 3f, r.y + 3f, w, r.height - 6f), fill);
    }

    void OnGUI()
    {
        EnsureStyles();

        // 开始画面 / 魔王对决不画塔防 HUD
        if (GameManager.I != null && (GameManager.I.State == "menu" || GameManager.I.State == "duel")) return;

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
        Rect panelRect = new Rect(PanelX, PanelY, PanelW, PanelH);
        if (hudPanelStyle != null)
        {
            Color oldCol = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.94f);
            GUI.Label(panelRect, GUIContent.none, hudPanelStyle);
            GUI.color = oldCol;
        }
        else
        {
            Fill(panelRect, new Color(0.05f, 0.06f, 0.09f, 0.85f));
            Fill(new Rect(PanelX, PanelY, PanelW, 2f), new Color(0.32f, 0.78f, 1f, 0.9f));
        }

        float cy = PanelY + 10f;

        // 魔力
        if (ManaSystem.I != null)
        {
            GUI.Label(new Rect(PanelX + 14f, cy, 200f, 20f),
                      "魔力   " + Mathf.FloorToInt(ManaSystem.I.Mana), textStyle);
            GUI.Label(new Rect(PanelX + 218f, cy + 2f, 100f, 18f),
                      "/ " + Mathf.FloorToInt(ManaSystem.I.maxMana), smallStyle);
            Bar(new Rect(PanelX + 14f, cy + 18f, PanelW - 28f, 8f), ManaSystem.I.Mana01,
                new Color(0.3f, 0.72f, 1f));
            cy += 32f;

            GUI.Label(new Rect(PanelX + 14f, cy, 300f, 18f),
                      "鬼币   " + Mathf.FloorToInt(ManaSystem.I.Ghost), textStyle);
            cy += 22f;
        }

        // 波次
        WaveManager wm = WaveManager.I;
        if (wm != null)
        {
            int total = Mathf.Max(1, wm.totalWaves);
            int cur = Mathf.Clamp(wm.currentWave + 1, 1, total);

            GUI.Label(new Rect(PanelX + 14f, cy, 260f, 20f),
                      "波次   " + cur + " / " + total, textStyle);
            GUI.Label(new Rect(PanelX + 118f, cy + 2f, 190f, 18f),
                      "敌人 " + wm.aliveCount + " · 怪兽 " + Minion.All.Count, smallStyle);

            Bar(new Rect(PanelX + 14f, cy + 18f, PanelW - 28f, 8f),
                (cur - 1f + (wm.Spawning ? 0.5f : 0f)) / total,
                new Color(0.95f, 0.72f, 0.25f));

            cy += 32f;

            if (wm.NextWaveCountdown > 0f)
            {
                GUI.Label(new Rect(PanelX + 14f, cy, 300f, 18f),
                          "准备中…", smallStyle);
            }
            else if (wm.Spawning)
            {
                GUI.Label(new Rect(PanelX + 14f, cy, 300f, 18f), "正在出怪…", smallStyle);
            }
            else
            {
                GUI.Label(new Rect(PanelX + 14f, cy, 300f, 18f),
                          "击杀 " + wm.Killed + "   漏怪 " + wm.Leaked, smallStyle);
            }
            cy += 20f;
        }

        // 巢穴
        if (Nest.I != null)
        {
            GUI.Label(new Rect(PanelX + 14f, cy, 300f, 18f),
                      "巢穴 Lv." + Nest.I.level + "   " + Mathf.CeilToInt(Nest.I.Hp) + " / " + Mathf.FloorToInt(Nest.I.maxHp),
                      textStyle);
            Bar(new Rect(PanelX + 14f, cy + 18f, PanelW - 28f, 8f), Nest.I.Hp01,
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

        Rect nextRect = new Rect(PanelX, y, PanelW, h);
        if (hudPanelStyle != null)
        {
            GUI.Label(nextRect, GUIContent.none, hudPanelStyle);
        }
        else
        {
            Fill(nextRect, new Color(0.05f, 0.06f, 0.09f, 0.85f));
            Fill(new Rect(PanelX, y, 3f, h), new Color(1f, 0.72f, 0.25f, 0.95f));
        }

        GUI.Label(new Rect(PanelX + 14f, y + 5f, 240f, 20f),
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

        GUI.Label(new Rect(PanelX + 14f, y + 26f, PanelW - 20f, 18f),
                  "第 " + number + " 波 · " + wave.TotalCount + " 只 · 血量 " + scaledHp,
                  smallStyle);
        GUI.Label(new Rect(PanelX + 14f, y + 44f, PanelW - 20f, 18f), comp, smallStyle);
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

        const float w = 780f;
        const float h = 104f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height - h - 14f;

        Rect hintRect = new Rect(x, y, w, h);
        if (hudPanelStyle != null)
        {
            GUI.Label(hintRect, GUIContent.none, hudPanelStyle);
        }
        else
        {
            Fill(hintRect, new Color(0.05f, 0.06f, 0.09f, 0.82f));
        }

        Color oldText = textStyle.normal.textColor;

        textStyle.normal.textColor = selected == 0 ? new Color(0.45f, 0.9f, 1f) : Color.white;
        GUI.Label(new Rect(x + 20f, y + 12f, 210f, 22f), "[1] 召唤怪兽  15", textStyle);

        textStyle.normal.textColor = selected == 1 ? new Color(0.45f, 0.9f, 1f) : Color.white;
        GUI.Label(new Rect(x + 180f, y + 12f, 170f, 22f), "[2] 陷阱   10", textStyle);

        textStyle.normal.textColor = selected == 2 ? new Color(0.45f, 0.9f, 1f) : Color.white;
        GUI.Label(new Rect(x + 340f, y + 12f, 200f, 22f), "[3] 筑墙   12", textStyle);

        textStyle.normal.textColor = new Color(0.72f, 1f, 0.55f);
        int potions = ShopSystem.I != null ? ShopSystem.I.PoisonCharges : 0;
        GUI.Label(new Rect(x + 500f, y + 12f, 270f, 22f),
                  "[4] 剧毒药水  ×" + potions, textStyle);

        textStyle.normal.textColor = oldText;

        GUI.Label(new Rect(x + 20f, y + 44f, 570f, 20f),
                  "按 1 直接召唤 · 鼠标拖动移动/合成 · 右键拆墙（退 6）", smallStyle);

        if (ps != null && ps.HasMessage)
            GUI.Label(new Rect(x + 20f, y + 68f, 560f, 18f), ps.Message, smallStyle);
        else
            GUI.Label(new Rect(x + 20f, y + 68f, 560f, 18f),
                      "击杀 +5 魔力 +1 鬼币 · 同种同级拖到一起合成",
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

    // ---------------------------------------------------------- 商店（动漫风）

    GUIStyle shopPanelStyle;
    GUIStyle shopTitleStyle;
    GUIStyle shopTextStyle;
    GUIStyle shopButtonStyle;
    bool shopStylesReady;

    void EnsureShopStyles()
    {
        if (shopStylesReady) return;
        shopStylesReady = true;

        Texture2D panel = Resources.Load<Texture2D>("Art/ui_panel");
        Texture2D btn = Resources.Load<Texture2D>("Art/ui_btn");
        Texture2D btnHover = Resources.Load<Texture2D>("Art/ui_btn_hover");
        Texture2D btnDown = Resources.Load<Texture2D>("Art/ui_btn_down");

        Font font = VisualUtil.UIFont();

        if (panel != null)
        {
            shopPanelStyle = new GUIStyle();
            shopPanelStyle.normal.background = panel;
            shopPanelStyle.border = new RectOffset(28, 28, 28, 28);
        }

        shopTitleStyle = new GUIStyle(textStyle) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
        shopTitleStyle.normal.textColor = new Color(0.42f, 0.26f, 0.12f);
        if (font != null) shopTitleStyle.font = font;

        shopTextStyle = new GUIStyle(textStyle) { fontSize = 16 };
        shopTextStyle.normal.textColor = new Color(0.35f, 0.23f, 0.12f);
        if (font != null) shopTextStyle.font = font;

        if (btn != null)
        {
            shopButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(20, 20, 20, 20),
                padding = new RectOffset(14, 14, 8, 8)
            };
            shopButtonStyle.normal.background = btn;
            shopButtonStyle.hover.background = btnHover;
            shopButtonStyle.active.background = btnDown;
            shopButtonStyle.normal.textColor = new Color(0.32f, 0.19f, 0.08f);
            shopButtonStyle.hover.textColor = new Color(0.26f, 0.14f, 0.05f);
            shopButtonStyle.active.textColor = new Color(0.22f, 0.11f, 0.04f);
            if (font != null) shopButtonStyle.font = font;
        }
        else
        {
            shopButtonStyle = buttonStyle;
        }
    }

    void DrawShop()
    {
        ShopSystem shop = ShopSystem.I;
        if (shop == null) return;

        EnsureShopStyles();

        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0.04f, 0.10f, 0.55f));

        const float w = 690f;
        const float h = 510f;
        Rect box = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.5f - h * 0.5f, w, h);

        if (shopPanelStyle != null)
        {
            GUI.Label(box, GUIContent.none, shopPanelStyle);
        }
        else
        {
            Fill(box, new Color(0.07f, 0.08f, 0.12f, 0.98f));
            Fill(new Rect(box.x, box.y, box.width, 3f), new Color(0.45f, 0.85f, 1f, 0.95f));
        }

        GUI.Label(new Rect(box.x, box.y + 24f, w, 44f),
                  "第 " + shop.ClearedWave + " 波结束 · 商店", shopTitleStyle);

        if (ManaSystem.I != null)
            GUI.Label(new Rect(box.x + 46f, box.y + 78f, w - 92f, 26f),
                      "鬼币  " + Mathf.FloorToInt(ManaSystem.I.Ghost) + "        巢穴 Lv." +
                      (Nest.I != null ? Nest.I.Level : 1), shopTextStyle);

        float x = box.x + 40f;
        float y = box.y + 118f;
        float bw = w - 80f;
        float bh = 46f;

        if (Nest.I != null)
        {
            bool can = shop.CanUpgradeNest;
            string txt = can
                ? "升级巢穴  Lv." + Nest.I.level + " → " + (Nest.I.level + 1) + "       " + shop.NestUpgradeCost + " 鬼币"
                : "巢穴已满级  Lv." + Nest.I.level;

            if (GUI.Button(new Rect(x, y, bw, bh), txt, shopButtonStyle) && can) shop.BuyNestUpgrade();
            y += bh + 10f;
        }

        if (GUI.Button(new Rect(x, y, bw, bh),
                       "剧毒药水：范围 15 秒，每秒 -5% 生命（按 4 使用）       " + shop.poisonCost + " 鬼币", shopButtonStyle))
            shop.BuyPoison();
        y += bh + 10f;

        if (GUI.Button(new Rect(x, y, bw, bh),
                       (shop.RageArmed ? "狂暴（下一波已生效）"
                                       : "狂暴：下一波伤害 +50%       " + shop.rageCost + " 鬼币"), shopButtonStyle))
            shop.BuyRage();
        y += bh + 10f;

        if (GUI.Button(new Rect(x, y, bw, bh),
                       "治疗：全体怪兽回满血       " + shop.healCost + " 鬼币", shopButtonStyle))
            shop.BuyHeal();
        y += bh + 12f;

        if (shop.HasMessage)
            GUI.Label(new Rect(x, y, bw, 22f), shop.Message, shopTextStyle);
        y += 28f;

        if (GUI.Button(new Rect(x, y, bw, 50f), "开始下一波", shopButtonStyle))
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
        if (hudPanelStyle != null)
        {
            GUI.Label(box, GUIContent.none, hudPanelStyle);
        }
        else
        {
            Fill(box, new Color(0.06f, 0.07f, 0.11f, 0.97f));
            Fill(new Rect(box.x, box.y, box.width, 3f),
                 win ? new Color(0.35f, 0.95f, 0.6f, 0.95f) : new Color(1f, 0.35f, 0.3f, 0.95f));
        }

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
