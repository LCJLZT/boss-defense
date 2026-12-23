using UnityEngine;

/// <summary>
/// 运行时材质工具：自动适配 Built-in / URP，避免出现粉色材质。
/// </summary>
public static class VisualUtil
{
    /// <summary>取当前渲染管线可用的受光 Shader。</summary>
    public static Shader LitShader()
    {
        Shader s = null;

        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
        {
            s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("HDRP/Lit");
        }

        if (s == null) s = Shader.Find("Standard");
        if (s == null) s = Shader.Find("Sprites/Default");
        return s;
    }

    /// <summary>给 LineRenderer 之类的特效用的无光照材质。</summary>
    public static Material LineMaterial()
    {
        Shader s = Shader.Find("Sprites/Default");
        if (s == null) s = Shader.Find("Unlit/Color");
        if (s == null) s = Shader.Find("Standard");
        if (s == null) return null;

        return new Material(s) { name = "RuntimeLineMat" };
    }

    /// <summary>改颜色时同时照顾 Built-in(_Color) 与 URP(_BaseColor)。</summary>
    public static void SetColor(Material mat, Color color)
    {
        if (mat == null) return;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
    }

    /// <summary>读出物体当前材质的主色，用来做"闪白后还原"。</summary>
    public static Color ReadColor(Renderer r)
    {
        if (r == null) return Color.white;

        Material mat = r.sharedMaterial;
        if (mat == null) return Color.white;
        if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor");
        if (mat.HasProperty("_Color")) return mat.GetColor("_Color");
        return Color.white;
    }

    static Font uiFont;

    /// <summary>
    /// 取一个能显示中文的系统字体。
    /// 打包后 Unity 内置字体常常显示成方块，用系统字体可以规避。
    /// </summary>
    public static Font UIFont()
    {
        if (uiFont != null) return uiFont;

        // 优先使用打进包里的中文字体（编辑器/打包效果一致，不依赖系统字体）
        uiFont = Resources.Load<Font>("Fonts/ui");
        if (uiFont != null) return uiFont;

        string[] candidates =
        {
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "微软雅黑",
            "SimHei",
            "黑体",
            "SimSun",
            "宋体",
            "Noto Sans CJK SC",
            "Arial Unicode MS"
        };

        uiFont = Font.CreateDynamicFontFromOSFont(candidates, 16);
        return uiFont;
    }
}
