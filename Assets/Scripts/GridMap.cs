using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 网格地图：把路线两侧的"可走通道"切成格子，墙会占住格子，
/// 勇者用 BFS 实时算绕行路线。
///
/// 设计要点：
///   1. 只有通道内的格子可走 —— 这样勇者仍然沿着你设计的那条路走，不会抄近道横穿地图
///   2. 巢穴格和出生格是"保留格"，不允许放墙（否则玩家可以把胜利条件直接抹掉）
///   3. 找不到路时返回 null，由 HeroEnemy 决定去砸墙
/// </summary>
public class GridMap : MonoBehaviour
{
    public static GridMap I { get; private set; }

    [Header("网格")]
    [Tooltip("格子边长（米）")] public float cellSize = 1.5f;
    [Tooltip("路线两侧多远算可走通道")] public float corridorHalfWidth = 2.2f;

    [Header("统计")]
    public int Width;
    public int Height;

    public Vector3 Origin { get; private set; }
    public bool Ready { get; private set; }

    /// <summary>每次增删墙都会 +1，用来让勇者知道该重新寻路了。</summary>
    public int LayoutVersion { get; private set; }

    bool[,] blocked;
    bool[,] reserved;
    PathRoute route;

    public static GridMap Ensure(PathRoute pathRoute)
    {
        if (I != null)
        {
            if (!I.Ready) I.Build(pathRoute);
            return I;
        }

        var go = new GameObject("[GridMap]");
        I = go.AddComponent<GridMap>();
        I.Build(pathRoute);
        return I;
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    // ------------------------------------------------------------ 构建

    public void Build(PathRoute pathRoute)
    {
        if (pathRoute != null) route = pathRoute;
        if (route == null || route.Count < 2)
        {
            Ready = false;
            return;
        }

        Vector3 min = route.GetPoint(0);
        Vector3 max = min;

        for (int i = 1; i < route.Count; i++)
        {
            Vector3 p = route.GetPoint(i);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        float margin = corridorHalfWidth + cellSize * 2f;
        Origin = new Vector3(min.x - margin, 0f, min.z - margin);

        Width = Mathf.Max(3, Mathf.CeilToInt((max.x - min.x + margin * 2f) / cellSize));
        Height = Mathf.Max(3, Mathf.CeilToInt((max.z - min.z + margin * 2f) / cellSize));

        blocked = new bool[Width, Height];
        reserved = new bool[Width, Height];

        for (int x = 0; x < Width; x++)
        {
            for (int z = 0; z < Height; z++)
            {
                Vector3 center = CellCenter(x, z);
                blocked[x, z] = !InCorridor(center);
            }
        }

        MarkReserved(route.GetPoint(0));
        MarkReserved(route.GetPoint(route.Count - 1));

        Ready = true;
        LayoutVersion++;
    }

    void MarkReserved(Vector3 worldPos)
    {
        if (!WorldToCell(worldPos, out int x, out int z)) return;

        reserved[x, z] = true;
        if (blocked != null) blocked[x, z] = false;
    }

    bool InCorridor(Vector3 p)
    {
        for (int i = 0; i < route.Count - 1; i++)
        {
            Vector3 a = route.GetPoint(i);
            Vector3 b = route.GetPoint(i + 1);
            if (DistancePointSegmentXZ(p, a, b) <= corridorHalfWidth) return true;
        }
        return false;
    }

    static float DistancePointSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
    {
        var pp = new Vector2(p.x, p.z);
        var aa = new Vector2(a.x, a.z);
        var bb = new Vector2(b.x, b.z);

        Vector2 ab = bb - aa;
        float len2 = ab.sqrMagnitude;

        if (len2 <= 0.0001f) return Vector2.Distance(pp, aa);

        float t = Mathf.Clamp01(Vector2.Dot(pp - aa, ab) / len2);
        return Vector2.Distance(pp, aa + ab * t);
    }

    // ------------------------------------------------------------ 坐标换算

    public Vector3 CellCenter(int x, int z)
    {
        return new Vector3(Origin.x + (x + 0.5f) * cellSize, 0f, Origin.z + (z + 0.5f) * cellSize);
    }

    public bool WorldToCell(Vector3 p, out int x, out int z)
    {
        x = Mathf.FloorToInt((p.x - Origin.x) / cellSize);
        z = Mathf.FloorToInt((p.z - Origin.z) / cellSize);
        return x >= 0 && x < Width && z >= 0 && z < Height;
    }

    public bool IsBlocked(int x, int z)
    {
        if (!Ready || blocked == null) return true;
        if (x < 0 || z < 0 || x >= Width || z >= Height) return true;
        return blocked[x, z];
    }

    public bool IsReserved(int x, int z)
    {
        if (!Ready || reserved == null) return false;
        if (x < 0 || z < 0 || x >= Width || z >= Height) return false;
        return reserved[x, z];
    }

    /// <summary>能不能在这里放墙。</summary>
    public bool CanPlaceWall(int x, int z)
    {
        if (!Ready) return false;
        if (x < 0 || z < 0 || x >= Width || z >= Height) return false;
        if (reserved != null && reserved[x, z]) return false;
        return !IsBlocked(x, z);
    }

    public void SetBlocked(int x, int z, bool value)
    {
        if (!Ready || blocked == null) return;
        if (x < 0 || z < 0 || x >= Width || z >= Height) return;

        blocked[x, z] = value;
        LayoutVersion++;
    }

    // ------------------------------------------------------------ 寻路

    /// <summary>从 from 走到 to；无路可走时返回 null。</summary>
    public List<Vector3> FindPath(Vector3 fromWorld, Vector3 toWorld)
    {
        if (!Ready) return null;
        if (!WorldToCell(fromWorld, out int sx, out int sz)) return null;
        if (!WorldToCell(toWorld, out int gx, out int gz)) return null;

        int w = Width;
        int h = Height;
        int total = w * h;

        int start = sx + sz * w;
        int goal = gx + gz * w;

        var prev = new int[total];
        var visited = new bool[total];
        for (int i = 0; i < total; i++) prev[i] = -1;

        var queue = new int[total];
        int head = 0;
        int tail = 0;

        visited[start] = true;
        queue[tail++] = start;

        int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };

        bool found = start == goal;

        while (!found && head < tail)
        {
            int cur = queue[head++];
            int cx = cur % w;
            int cz = cur / w;

            for (int k = 0; k < 8; k++)
            {
                int nx = cx + dx[k];
                int nz = cz + dz[k];

                if (nx < 0 || nz < 0 || nx >= w || nz >= h) continue;
                if (blocked[nx, nz]) continue;

                // 斜向不能贴着墙角挤过去
                if (k >= 4 && (blocked[cx + dx[k], cz] || blocked[cx, cz + dz[k]])) continue;

                int ni = nx + nz * w;
                if (visited[ni]) continue;

                visited[ni] = true;
                prev[ni] = cur;
                queue[tail++] = ni;

                if (ni == goal)
                {
                    found = true;
                    break;
                }
            }
        }

        if (!found) return null;

        var cells = new List<int>();
        int node = goal;

        while (node != -1)
        {
            cells.Add(node);
            if (node == start) break;
            node = prev[node];
        }

        cells.Reverse();

        var points = new List<Vector3>(cells.Count);
        for (int i = 0; i < cells.Count; i++)
            points.Add(CellCenter(cells[i] % w, cells[i] / w));

        return Smooth(points);
    }

    /// <summary>把格子折线拉直，避免勇者走出锯齿感。</summary>
    List<Vector3> Smooth(List<Vector3> pts)
    {
        if (pts == null || pts.Count <= 2) return pts;

        var result = new List<Vector3> { pts[0] };
        int i = 0;

        while (i < pts.Count - 1)
        {
            int next = i + 1;

            for (int j = pts.Count - 1; j > i + 1; j--)
            {
                if (LineClear(pts[i], pts[j]))
                {
                    next = j;
                    break;
                }
            }

            result.Add(pts[next]);
            i = next;
        }

        return result;
    }

    bool LineClear(Vector3 a, Vector3 b)
    {
        float dist = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        int steps = Mathf.Max(2, Mathf.CeilToInt(dist / Mathf.Max(0.1f, cellSize * 0.4f)));

        for (int s = 1; s < steps; s++)
        {
            Vector3 p = Vector3.Lerp(a, b, s / (float)steps);
            if (!WorldToCell(p, out int x, out int z)) return false;
            if (blocked[x, z]) return false;
        }

        return true;
    }

    // ------------------------------------------------------------ 调试显示

    void OnDrawGizmosSelected()
    {
        if (!Ready || blocked == null) return;

        for (int x = 0; x < Width; x++)
        {
            for (int z = 0; z < Height; z++)
            {
                Vector3 c = CellCenter(x, z);
                Gizmos.color = blocked[x, z]
                    ? new Color(1f, 0.2f, 0.2f, 0.08f)
                    : new Color(0.2f, 1f, 0.4f, 0.06f);
                Gizmos.DrawCube(c + Vector3.up * 0.05f, new Vector3(cellSize * 0.9f, 0.02f, cellSize * 0.9f));
            }
        }
    }
}
