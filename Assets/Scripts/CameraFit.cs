using UnityEngine;

/// <summary>
/// 摄像机取景：自动把整条路线和巢穴框进画面，等比缩放（正交相机）。
/// 滚轮可以临时拉近拉远，不影响 HUD。
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFit : MonoBehaviour
{
    [Header("要框进来的对象")]
    public PathRoute route;
    public Nest nest;

    [Header("取景")]
    [Tooltip("俯角，52 左右是常见的斜俯视")] public float pitch = 52f;
    [Tooltip("水平旋转")] public float yaw = 0f;
    [Tooltip("画面留白系数，1.14 表示多留 14% 边距")] public float padding = 1.14f;
    [Tooltip("底部留给 HUD 的比例（0.16 ≈ 屏幕高度的 16%）")] public float bottomHudFraction = 0.16f;
    public bool allowZoom = true;

    float baseSize;

    void Start()
    {
        Fit();
    }

    [ContextMenu("重新取景")]
    public void Fit()
    {
        var cam = GetComponent<Camera>();
        cam.orthographic = true;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 400f;

        if (!TryGetBounds(out Vector3 center, out float extent))
        {
            cam.orthographicSize = 16f;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.position = new Vector3(0f, 26f, -18f);
            baseSize = cam.orthographicSize;
            return;
        }

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

        float distance = extent * 2.5f + 30f;
        transform.position = center - transform.forward * distance;

        float need = extent;
        for (int pass = 0; pass < 3; pass++)
        {
            need = 0.01f;
            foreach (Vector3 corner in Corners(center, extent))
            {
                Vector3 local = transform.InverseTransformPoint(corner);
                need = Mathf.Max(need, Mathf.Abs(local.y), Mathf.Abs(local.x) / Mathf.Max(0.05f, cam.aspect));
            }
            cam.orthographicSize = need * padding;
        }

        // 给底部 HUD 让出空间：视野放大 1/(1-f)，再把镜头下移，让地图整体上移
        float f = Mathf.Clamp(bottomHudFraction, 0f, 0.4f);
        cam.orthographicSize /= Mathf.Max(0.05f, 1f - f);

        baseSize = cam.orthographicSize;
        if (f > 0f) transform.position -= transform.up * (cam.orthographicSize * f);
    }

    void Update()
    {
        if (!allowZoom) return;

        float scroll = InputCompat.MouseScroll;
        if (Mathf.Abs(scroll) < 0.01f) return;

        var cam = GetComponent<Camera>();
        if (!cam.orthographic || baseSize <= 0f) return;

        cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * (1f - scroll * 0.08f),
                                           baseSize * 0.55f, baseSize * 1.6f);
    }

    bool TryGetBounds(out Vector3 center, out float extent)
    {
        center = Vector3.zero;
        extent = 0f;

        // 所有路线（含第二条）一起算取景范围
        bool has = false;
        Vector3 min = Vector3.zero, max = Vector3.zero;

        PathRoute[] all = FindObjectsOfType<PathRoute>();
        for (int r = 0; r < all.Length; r++)
        {
            PathRoute rt = all[r];
            if (rt == null || rt.Count == 0) continue;

            for (int i = 0; i < rt.Count; i++)
            {
                Vector3 p = rt.GetPoint(i);
                if (!has) { min = max = p; has = true; }
                else { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            }
        }

        if (has)
        {
            center = (min + max) * 0.5f;
            Vector3 size = max - min;
            extent = Mathf.Max(size.x, size.z) * 0.5f;
            return true;
        }

        if (nest != null)
        {
            center = nest.transform.position;
            extent = 8f;
            return true;
        }

        return false;
    }

    static Vector3[] Corners(Vector3 center, float extent)
    {
        return new[]
        {
            center + new Vector3(-extent, 0f, -extent),
            center + new Vector3( extent, 0f, -extent),
            center + new Vector3(-extent, 0f,  extent),
            center + new Vector3( extent, 0f,  extent),
            center + new Vector3(0f, 2f, 0f),
        };
    }

    void OnDrawGizmosSelected()
    {
        if (!TryGetBounds(out Vector3 center, out float extent)) return;
        Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.6f);
        Gizmos.DrawWireCube(center, new Vector3(extent * 2f, 0.2f, extent * 2f));
    }
}
