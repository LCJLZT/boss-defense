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

        // 顶部 + 底部压暗，文字才看得清
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.42f);
        GUI.DrawTexture(new Rect(0f, 0f, w, h * 0.40f), Texture2D.whiteTexture);
        GUI.color = new Color(0f, 0f, 0f, 0.38f);
        GUI.DrawTexture(new Rect(0f, h * 0.76f, w, h * 0.24f), Texture2D.whiteTexture);
        GUI.color = old;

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

        GUI.Label(new Rect(0f, h * 0.905f, w, h * 0.06f),
                  "按任意键开始    ·    1 怪兽  2 陷阱  3 筑墙  ·  拖动怪兽可移动 / 合成", hintStyle);

        if (Event.current.type == EventType.KeyDown &&
            Event.current.keyCode != KeyCode.None &&
            Event.current.keyCode != KeyCode.Escape)
            gm.StartGame();
    }
}
