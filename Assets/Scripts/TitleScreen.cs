using UnityEngine;

/// <summary>
/// 开始画面：全屏标题图 + 开始按钮，按任意键也能开始。
/// </summary>
public class TitleScreen : MonoBehaviour
{
    GUIStyle titleStyle;
    GUIStyle subStyle;
    GUIStyle hintStyle;
    GUIStyle buttonStyle;
    Texture2D bg;

    void EnsureStyles()
    {
        if (titleStyle != null) return;

        bg = Resources.Load<Texture2D>("Art/title_bg");
        Font font = VisualUtil.UIFont();

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 88,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        titleStyle.normal.textColor = Color.white;
        if (font != null) titleStyle.font = font;

        subStyle = new GUIStyle(titleStyle) { fontSize = 30, fontStyle = FontStyle.Normal };
        subStyle.normal.textColor = new Color(1f, 0.95f, 0.78f);

        hintStyle = new GUIStyle(titleStyle) { fontSize = 18, fontStyle = FontStyle.Normal };
        hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);

        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
        if (font != null) buttonStyle.font = font;
    }

    void OnGUI()
    {
        GameManager gm = GameManager.I;
        if (gm == null || gm.State != "menu") return;

        EnsureStyles();

        if (bg != null)
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), bg, ScaleMode.ScaleAndCrop);
        else
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

        // 上半部分压暗，标题才看得清
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.32f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height * 0.55f), Texture2D.whiteTexture);
        GUI.color = old;

        GUI.Label(new Rect(0f, Screen.height * 0.18f, Screen.width, 110f), "反向塔防", titleStyle);
        GUI.Label(new Rect(0f, Screen.height * 0.31f, Screen.width, 44f), "这次我是 Boss", subStyle);

        if (GUI.Button(new Rect(Screen.width * 0.5f - 130f, Screen.height * 0.62f, 260f, 64f), "开始游戏", buttonStyle))
            gm.StartGame();

        GUI.Label(new Rect(0f, Screen.height * 0.78f, Screen.width, 30f),
                  "按任意键开始    ·    1 怪兽  2 陷阱  3 筑墙  ·  拖动怪兽可移动 / 合成", hintStyle);

        if (Event.current.type == EventType.KeyDown &&
            Event.current.keyCode != KeyCode.None &&
            Event.current.keyCode != KeyCode.Escape)
            gm.StartGame();
    }
}
