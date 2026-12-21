using UnityEngine;

/// <summary>
/// 可选图片/模型：把资源放进 Assets/Resources/Art/ 或 Models/，文件名对上就会挂到单位上。
/// 找不到就保持原来的几何体，不影响运行。
/// 命名：monster_shield / monster_archer / monster_mage / monster_swordsman / monster_healer
///       hero_shield / hero_archer / hero_mage / hero_swordsman / hero_boss
/// </summary>
public static class SpriteArt
{
    public static bool TryAttach(Transform root, string resourceName, float height, float size, bool flat = false)
    {
        Texture2D tex = Resources.Load<Texture2D>("Art/" + resourceName);
        if (tex == null) return false;

        // 让图片更锐利：不做 mip 模糊，边缘夹紧
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.anisoLevel = 4;
        tex.mipMapBias = -2f;

        var go = new GameObject("Art");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, height, 0f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        sr.sortingOrder = 20;

        float world = tex.width / 100f;
        if (world > 0.001f) go.transform.localScale = Vector3.one * (size / world);

        if (flat) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        else go.AddComponent<Billboard>();

        return true;
    }

    /// <summary>
    /// Blender 导出的模型。文件名和图片同名，例如 monster_shield.fbx。
    /// </summary>
    public static bool TryAttachModel(Transform root, string resourceName, float yOffset, float scale)
    {
        GameObject prefab = Resources.Load<GameObject>("Models/" + resourceName);
        if (prefab == null) return false;

        GameObject go = Object.Instantiate(prefab, root);
        go.name = "Model";
        go.transform.localPosition = new Vector3(0f, yOffset, 0f);
        go.transform.localScale = Vector3.one * scale;

        // 模型自带的碰撞体会挡住鼠标射线，这里删掉
        Collider[] cols = go.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++) Object.Destroy(cols[i]);

        return true;
    }
}

/// <summary>让图片始终面向摄像机。</summary>
public class Billboard : MonoBehaviour
{
    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        transform.rotation = cam.transform.rotation;
    }
}
