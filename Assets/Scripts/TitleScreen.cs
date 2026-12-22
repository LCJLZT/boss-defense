using UnityEngine;

/// <summary>
/// 开始画面：全屏标题图 + 木牌开始按钮，按任意键也能开始。
/// 布局按屏幕尺寸等比缩放，避免标题和副标题打架。
/// </summary>
public class TitleScreen : MonoBehaviour
{
    GUIStyle titleStyle;
    GUIStyle subStyle;
    GUIStyle hintStyle;
    GUIStyle eggHintStyle;
    GUIStyle buttonStyle;
    Texture2D bg;
    Texture2D logo;
    Texture2D btn, btnHover, btnDown;
    int styledForHeight;

    void EnsureStyles(int w, int h)
    {
        if (titleStyle != null && styledForHeight == h) return;
        styledForHeight = h;

        float k = Mathf.Max(0.5f, Mathf.Min(w / 1600f, h / 900f));

        if (bg == null) bg = Resources.Load<Texture2D>("Art/title_bg");
        if (logo == null) logo = Resources.Load<Texture2D>("Art/title_logo");
        if (btn == null)
        {
            btn = Resources.Load<Texture2D>("Art/ui_btn");
            btnHover = Resources.Load<Texture2D>("Art/ui_btn_hover");
            btnDown = Resources.Load<Texture2D>("Art/ui_btn_down");
        }

        Font font = VisualUtil.UIFont();

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.RoundToInt(96 * k),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        titleStyle.normal.textColor = Color.white;
        if (font != null) titleStyle.font = font;

        subStyle = new GUIStyle(titleStyle)
        {
            fontSize = Mathf.RoundToInt(30 * k),
            fontStyle = FontStyle.Normal
        };
        subStyle.normal.textColor = new Color(1f, 0.95f, 0.78f);

        hintStyle = new GUIStyle(titleStyle)
        {
            fontSize = Mathf.RoundToInt(17 * k),
            fontStyle = FontStyle.Normal
        };
        hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.9f);

        eggHintStyle = new GUIStyle(hintStyle);
        eggHintStyle.fontSize = Mathf.RoundToInt(30 * k);
        eggHintStyle.fontStyle = FontStyle.Bold;
        eggHintStyle.normal.textColor = new Color(1f, 0.88f, 0.42f);

        if (btn != null)
        {
            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(30 * k),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(20, 20, 20, 20),
                padding = new RectOffset(14, 14, 8, 8)
            };
            buttonStyle.normal.background = btn;
            buttonStyle.hover.background = btnHover;
            buttonStyle.active.background = btnDown;
            buttonStyle.normal.textColor = new Color(0.32f, 0.19f, 0.08f);
            buttonStyle.hover.textColor = new Color(0.26f, 0.14f, 0.05f);
            buttonStyle.active.textColor = new Color(0.22f, 0.11f, 0.04f);
        }
        else
        {
            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(26 * k),
                fontStyle = FontStyle.Bold
            };
        }

        if (font != null) buttonStyle.font = font;
    }

    void OnGUI()
    {
        GameManager gm = GameManager.I;
        if (gm == null || gm.State != "menu") return;

        int w = Screen.width;
        int h = Screen.height;
        EnsureStyles(w, h);

        float k = Mathf.Max(0.5f, Mathf.Min(w / 1600f, h / 900f));

        if (bg != null)
            GUI.DrawTexture(new Rect(0f, 0f, w, h), bg, ScaleMode.ScaleAndCrop);
        else
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);

        // 标题区（上方）：优先用画好的 Logo 图
        if (logo != null)
        {
            float lw = Mathf.Min(w * 0.72f, 1200f * k);
            float lh = lw * logo.height / logo.width;
            GUI.DrawTexture(new Rect((w - lw) * 0.5f, h * 0.03f, lw, lh), logo, ScaleMode.ScaleToFit, true);
        }
        else
        {
            GUI.Label(new Rect(0f, h * 0.06f, w, h * 0.16f), "反向塔防", titleStyle);
            GUI.Label(new Rect(0f, h * 0.06f + h * 0.145f, w, h * 0.07f), "这次我是 Boss", subStyle);
        }

        // 开始按钮（下方草地）
        float bw = 300f * k;
        float bh = 74f * k;
        if (GUI.Button(new Rect((w - bw) * 0.5f, h * 0.80f, bw, bh), "开始游戏", buttonStyle))
            gm.StartGame();

        // 点击标题图里的奶龙 → 隐藏彩蛋（背景按 ScaleAndCrop 铺满，这里换算成屏幕坐标）
        float s = Mathf.Max(w / 1600f, h / 900f);
        float iw = 1600f * s;
        float ih = 900f * s;
        float ox = (w - iw) * 0.5f;
        float oy = (h - ih) * 0.5f;
        Rect eggZone = new Rect(ox + 0.32f * iw, oy + 0.56f * ih, 0.23f * iw, 0.23f * ih);

        // 奶龙头顶常驻提示（代码绘制的文字，上下轻轻浮动）
        float bob = Mathf.Sin(Time.unscaledTime * 2.4f) * 6f;
        Rect tipRect = new Rect(eggZone.x - 60f, eggZone.y - 60f + bob, eggZone.width + 120f, 46f);

        Color oldColor = eggHintStyle.normal.textColor;
        eggHintStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(tipRect.x + 2f, tipRect.y + 2f, tipRect.width, tipRect.height), "隐藏彩蛋哟～", eggHintStyle);
        eggHintStyle.normal.textColor = oldColor;
        GUI.Label(tipRect, "隐藏彩蛋哟～", eggHintStyle);

        Vector2 mp = Event.current.mousePosition;
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && eggZone.Contains(mp))
        {
            Fx.Play(SfxId.HiddenEgg);
            BossDuel.Begin(null);
        }

        GUI.Label(new Rect(0f, h * 0.905f, w, h * 0.06f),
                  "按任意键开始    ·    按 1 召唤怪兽  ·  鼠标拖动移动 / 合成", hintStyle);

        if (Event.current.type == EventType.KeyDown &&
            Event.current.keyCode != KeyCode.None &&
            Event.current.keyCode != KeyCode.Escape)
            gm.StartGame();
    }
}
