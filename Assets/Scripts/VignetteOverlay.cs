using UnityEngine;

/// <summary>
/// 屏幕暗角：四角轻微压暗，把视觉重心收回到中间；巢穴残血时会变成红色晕影。
/// 用一张程序化生成的径向渐变贴图，零美术资源。
/// </summary>
public class VignetteOverlay : MonoBehaviour
{
    [Tooltip("暗角强度 0~1")]
    public float strength = 0.55f;
    [Tooltip("巢穴血量低于这个比例时开始泛红")]
    public float dangerThreshold = 0.35f;

    Texture2D texture;

    void Awake()
    {
        texture = BuildRadialTexture(128);
    }

    void OnDestroy()
    {
        if (texture != null) Destroy(texture);
    }

    static Texture2D BuildRadialTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "ProceduralVignette"
        };

        var pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float d = Mathf.Sqrt(dx * dx + dy * dy);

                float a = Mathf.Clamp01((d - 0.55f) / 0.75f);
                a = a * a;

                pixels[y * size + x] = new Color32(0, 0, 0, (byte)Mathf.Clamp(a * 255f, 0f, 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    void OnGUI()
    {
        if (texture == null) return;

        Color tint = Color.black;
        float alpha = strength;

        Nest nest = Nest.I;
        if (nest != null && nest.Hp01 < dangerThreshold)
        {
            float k = 1f - Mathf.Clamp01(nest.Hp01 / Mathf.Max(0.01f, dangerThreshold));
            tint = new Color(0.85f, 0.06f, 0.06f);
            alpha = strength + 0.45f * k;
        }

        Color old = GUI.color;
        GUI.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(alpha));
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height),
                        texture, ScaleMode.StretchToFill, true);
        GUI.color = old;
    }
}
