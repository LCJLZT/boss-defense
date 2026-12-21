using UnityEngine;

/// <summary>
/// 血条层：敌人头顶常显血条，小怪只在掉血后才显示。
/// 用 OnGUI 绘制，不需要 Canvas / 材质，任何渲染管线都能用。
/// </summary>
public class EnemyHealthBars : MonoBehaviour
{
    [Tooltip("血条宽度（像素）")] public float width = 46f;
    public float height = 5f;
    [Tooltip("血条在世界里离敌人脚底的高度")] public float worldOffsetY = 1.5f;

    static readonly Color BarBack = new Color(0f, 0f, 0f, 0.65f);
    static readonly Color EnemyFill = new Color(0.35f, 1f, 0.4f);
    static readonly Color EnemyLow = new Color(1f, 0.25f, 0.2f);
    static readonly Color MinionFill = new Color(0.35f, 0.7f, 1f);

    static readonly Color[] LevelColors =
    {
        Color.white,
        new Color(0.75f, 1f, 0.8f),
        new Color(0.6f, 0.95f, 1f),
        new Color(0.85f, 0.75f, 1f),
        new Color(1f, 0.9f, 0.45f),
    };

    GUIStyle levelStyle;

    void OnGUI()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        // 商店打开、开始画面时不画血条和等级，避免压到界面上
        if (GameManager.I != null && GameManager.I.State != "playing") return;
        if (ShopSystem.I != null && ShopSystem.I.IsOpen) return;

        // 敌人：常显
        WaveManager wm = WaveManager.I;
        if (wm != null)
        {
            var list = wm.Alive;
            for (int i = 0; i < list.Count; i++)
            {
                HeroEnemy enemy = list[i];
                if (enemy == null) continue;

                DrawBar(cam, enemy.transform.position, enemy.Hp01,
                        Color.Lerp(EnemyLow, EnemyFill, enemy.Hp01), width, height);
            }
        }

        // 小怪：只在掉血时显示，避免满屏血条
        var minions = Minion.All;
        for (int i = 0; i < minions.Count; i++)
        {
            Minion m = minions[i];
            if (m == null || m.IsDead) continue;
            if (m.Hp01 > 0.999f) continue;

            DrawBar(cam, m.transform.position, m.Hp01, MinionFill, width * 0.8f, height * 0.85f);
        }

        // 小怪等级：常显在头顶
        for (int i = 0; i < minions.Count; i++)
        {
            Minion m = minions[i];
            if (m == null || m.IsDead) continue;
            DrawLevelLabel(cam, m.transform.position, "Lv." + m.level, m.level);
        }
    }

    void DrawLevelLabel(Camera cam, Vector3 worldPos, string text, int level)
    {
        if (levelStyle == null)
        {
            levelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow
            };
            Font font = VisualUtil.UIFont();
            if (font != null) levelStyle.font = font;
        }

        Vector3 sp = cam.WorldToScreenPoint(worldPos + Vector3.up * (worldOffsetY + 0.55f));
        if (sp.z <= 0f) return;

        float y = Screen.height - sp.y;
        var rect = new Rect(sp.x - 50f, y - 11f, 100f, 22f);

        Color col = LevelColors[Mathf.Clamp(level - 1, 0, LevelColors.Length - 1)];

        levelStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, levelStyle);

        levelStyle.normal.textColor = col;
        GUI.Label(rect, text, levelStyle);
    }

    void DrawBar(Camera cam, Vector3 worldPos, float fill01, Color fill, float w, float h)
    {
        Vector3 sp = cam.WorldToScreenPoint(worldPos + Vector3.up * worldOffsetY);
        if (sp.z <= 0f) return;

        float x = sp.x - w * 0.5f;
        float y = Screen.height - sp.y;

        Color old = GUI.color;

        GUI.color = BarBack;
        GUI.DrawTexture(new Rect(x - 1f, y - 1f, w + 2f, h + 2f), Texture2D.whiteTexture);

        GUI.color = fill;
        GUI.DrawTexture(new Rect(x, y, w * Mathf.Clamp01(fill01), h), Texture2D.whiteTexture);

        GUI.color = old;
    }
}
