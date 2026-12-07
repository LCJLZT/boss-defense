using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 飘字层：用 OnGUI 在世界坐标位置画伤害数字 / 提示文字。
/// 不依赖 Canvas、字体资源或渲染管线，由 Fx 自动创建。
/// </summary>
public class FxOverlay : MonoBehaviour
{
    struct Pop
    {
        public Vector3 world;
        public string text;
        public Color color;
        public float size;
        public float born;
        public float life;
    }

    readonly List<Pop> pops = new List<Pop>();
    GUIStyle style;

    public void Push(Vector3 worldPos, string text, Color color, float size, float life)
    {
        if (pops.Count > 80) pops.RemoveAt(0);

        pops.Add(new Pop
        {
            world = worldPos,
            text = text,
            color = color,
            size = size,
            born = Time.time,
            life = life
        });
    }

    void Update()
    {
        for (int i = pops.Count - 1; i >= 0; i--)
        {
            if (Time.time - pops[i].born > pops[i].life) pops.RemoveAt(i);
        }
    }

    void OnGUI()
    {
        if (pops.Count == 0) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false
            };

            Font font = VisualUtil.UIFont();
            if (font != null) style.font = font;
        }

        for (int i = 0; i < pops.Count; i++)
        {
            Pop p = pops[i];
            float k = Mathf.Clamp01((Time.time - p.born) / Mathf.Max(0.01f, p.life));

            Vector3 sp = cam.WorldToScreenPoint(p.world + Vector3.up * (0.5f + k * 1.2f));
            if (sp.z <= 0f) continue;

            float y = Screen.height - sp.y;
            style.fontSize = Mathf.Max(9, Mathf.RoundToInt(p.size * Mathf.Lerp(1.15f, 0.8f, k)));

            Color c = p.color;
            c.a = 1f - k * k;

            var rect = new Rect(sp.x - 60f, y, 120f, 30f);

            style.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.85f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), p.text, style);

            style.normal.textColor = c;
            GUI.Label(rect, p.text, style);
        }
    }
}
