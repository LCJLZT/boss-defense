using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 网格地图：把路线两侧切成通道格，墙占住格子，勇者实时绕行。
/// 寻路用带权 A*，代价 = 步长 × (1 + 离路线距离 × 系数)。只用 BFS 求最短步数时，
/// 勇者会斜穿 4.4 米宽的通道、跨过整个拐角，看起来像没按路走。
/// 巢穴格和出生格是保留格，不允许放墙。
public class GridMap : MonoBehaviour
{
    public static GridMap I { get; private set; }

    [Header("网格")]
    [Tooltip("格子边长（米）")] public float cellSize = 1.5f;
    [Tooltip("路线两侧多远算可走通道（等于路面半宽，勇者不会走到草地）")] public float corridorHalfWidth = 1.1f;
    [Tooltip("离路线越远代价越高；数值越大，勇者越贴着路面走（拐角切角也越少）")] public float routeAffinity = 6.5f;
    [Tooltip("路径拉直时，允许偏离路线中心线的最大距离（米）。超过就不许合并成直线")] public float smoothMaxDeviation = 0.9f;

    [Header("统计")]
    public int Width;
    public int Height;

    public Vector3 Origin { get; private set; }
    public bool Ready { get; private set; }

    /// <summary>每次增删墙都会 +1，用来让勇者知道该重新寻路了。</summary>
    public int LayoutVersion { get; private set; }

    bool[,] blocked;
    bool[,] reserved;
    float[,] routeDistance;
    PathRoute route;
    PathRoute route2;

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

        // 可走通道 = 路面宽度，勇士只能踩在路面上，不走草地
        corridorHalfWidth = Mathf.Min(corridorHalfWidth, 1.1f);

        Vector3 min = route.GetPoint(0);
        Vector3 max = min;

        for (int i = 1; i < route.Count; i++)
        {
            Vector3 p = route.GetPoint(i);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        // 自动找第二条路线（没有也不影响）
        if (route2 == null)
        {
            PathRoute[] allRoutes = Object.FindObjectsOfType<PathRoute>();
            for (int i = 0; i < allRoutes.Length; i++)
            {
                if (allRoutes[i] != route) { route2 = allRoutes[i]; break; }
            }
        }

        if (route2 != null)
        {
            for (int i = 0; i < route2.Count; i++)
            {
                Vector3 p = route2.GetPoint(i);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
        }

        // 生成区也要算进网格范围，否则生成区格子会被判成"地图外"
        MonsterZone mz = Object.FindObjectOfType<MonsterZone>();
        if (mz != null)
        {
            Vector2 zc = mz.center;
            Vector2 zs = mz.size;
            min = Vector3.Min(min, new Vector3(zc.x - zs.x * 0.5f, 0f, zc.y - zs.y * 0.5f));
            max = Vector3.Max(max, new Vector3(zc.x + zs.x * 0.5f, 0f, zc.y + zs.y * 0.5f));
        }

        // 再按 SpawnZone 的实际 Transform 兜一次底
        GameObject zoneGo = GameObject.Find("SpawnZone");
        if (zoneGo != null)
        {
            Vector3 zc3 = zoneGo.transform.position;
            Vector3 zs3 = zoneGo.transform.lossyScale;
            min = Vector3.Min(min, new Vector3(zc3.x - zs3.x * 0.5f, 0f, zc3.z - zs3.z * 0.5f));
            max = Vector3.Max(max, new Vector3(zc3.x + zs3.x * 0.5f, 0f, zc3.z + zs3.z * 0.5f));
        }

        // 所有范围（主路 + 第二条路 + 生成区）都算完了再定 Origin / Width / Height
        float margin = corridorHalfWidth + cellSize * 2f;
        Origin = new Vector3(min.x - margin, 0f, min.z - margin);

        Width = Mathf.Max(3, Mathf.CeilToInt((max.x - min.x + margin * 2f) / cellSize));
        Height = Mathf.Max(3, Mathf.CeilToInt((max.z - min.z + margin * 2f) / cellSize));

        blocked = new bool[Width, Height];
        reserved = new bool[Width, Height];
        routeDistance = new float[Width, Height];

        for (int x = 0; x < Width; x++)
        {
            for (int z = 0; z < Height; z++)
            {
                Vector3 center = CellCenter(x, z);
                float dist = DistanceToRoute(center);

                routeDistance[x, z] = dist;
                blocked[x, z] = dist > corridorHalfWidth;
            }
        }

        MarkReserved(route.GetPoint(0));
        MarkReserved(route.GetPoint(route.Count - 1));
        if (route2 != null && route2.Count > 0)
        {
            MarkReserved(route2.GetPoint(0));
            MarkReserved(route2.GetPoint(route2.Count - 1));
        }

        Ready = true;
        LayoutVersion++;
    }

    void MarkReserved(Vector3 worldPos)
    {
        if (!WorldToCell(worldPos, out int x, out int z)) return;

        reserved[x, z] = true;
        if (blocked != null) blocked[x, z] = false;
    }

    float DistanceToRoute(Vector3 p)
    {
        float best = DistanceToPath(route, p);
        if (route2 != null) best = Mathf.Min(best, DistanceToPath(route2, p));
        return best == float.MaxValue ? 999f : best;
    }

    float DistanceToPath(PathRoute r, Vector3 p)
    {
        if (r == null || r.Count < 2) return float.MaxValue;

        float best = float.MaxValue;
        for (int i = 0; i < r.Count - 1; i++)
        {
            float d = DistancePointSegmentXZ(p, r.GetPoint(i), r.GetPoint(i + 1));
            if (d < best) best = d;
        }
        return best;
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

        // 草地也可以放墙：这里只排除禁区，是否已有墙由 PlacementSystem 另外检查
        return true;
    }

    public void SetBlocked(int x, int z, bool value)
    {
        if (!Ready || blocked == null) return;
        if (x < 0 || z < 0 || x >= Width || z >= Height) return;

        blocked[x, z] = value;
        LayoutVersion++;
    }

    /// <summary>把格子恢复成"通道内可走、通道外不可走"的原始状态（拆墙后用）。</summary>
    public void RestoreCorridorBlocking(int x, int z)
    {
        if (x < 0 || z < 0 || x >= Width || z >= Height) return;
        if (routeDistance == null) return;

        blocked[x, z] = routeDistance[x, z] > corridorHalfWidth;
        LayoutVersion++;
    }

    /// <summary>求世界坐标到整条路线的最近点（只算 XZ 平面）。</summary>
    public Vector3 ClosestPointOnRoute(Vector3 worldPos)
    {
        Vector3 best = worldPos;
        float bestSqr = float.MaxValue;

        best = ClosestPointOnPath(route, worldPos, best, ref bestSqr);
        if (route2 != null) best = ClosestPointOnPath(route2, worldPos, best, ref bestSqr);

        return best;
    }

    Vector3 ClosestPointOnPath(PathRoute r, Vector3 worldPos, Vector3 best, ref float bestSqr)
    {
        if (r == null || r.Count < 2) return best;

        for (int i = 0; i < r.Count - 1; i++)
        {
            Vector3 a = r.GetPoint(i);
            Vector3 b = r.GetPoint(i + 1);

            Vector3 ab = b - a;
            ab.y = 0f;

            float len2 = ab.sqrMagnitude;
            if (len2 <= 0.0001f) continue;

            Vector3 ap = worldPos - a;
            ap.y = 0f;

            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / len2);
            Vector3 candidate = a + ab * t;

            float sqr = (candidate - worldPos).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = candidate;
            }
        }

        return best;
    }

    // ------------------------------------------------------------ 寻路（带权 A*）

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

        var gScore = new float[total];
        var fScore = new float[total];
        var prev = new int[total];
        var closed = new bool[total];

        for (int i = 0; i < total; i++)
        {
            gScore[i] = float.MaxValue;
            fScore[i] = float.MaxValue;
            prev[i] = -1;
        }

        var open = new List<int>(64);

        gScore[start] = 0f;
        fScore[start] = Heuristic(sx, sz, gx, gz);
        HeapPush(open, fScore, start);

        int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };

        bool found = start == goal;

        while (open.Count > 0 && !found)
        {
            int cur = HeapPop(open, fScore);
            if (closed[cur]) continue;
            closed[cur] = true;

            if (cur == goal)
            {
                found = true;
                break;
            }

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
                if (closed[ni]) continue;

                float step = (k >= 4) ? 1.41421356f : 1f;
                float tentative = gScore[cur] + step * CellCost(nx, nz);

                if (tentative >= gScore[ni]) continue;

                gScore[ni] = tentative;
                fScore[ni] = tentative + Heuristic(nx, nz, gx, gz);
                prev[ni] = cur;

                HeapPush(open, fScore, ni);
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

    /// <summary>离路面越远，走这格越贵 ，这是"贴着路走"的核心。</summary>
    float CellCost(int x, int z)
    {
        if (routeDistance == null) return 1f;

        float d = routeDistance[x, z];
        float k = Mathf.Clamp01(d / Mathf.Max(0.01f, corridorHalfWidth));

        return 1f + k * k * routeAffinity;
    }

    static float Heuristic(int x, int z, int gx, int gz)
    {
        int dx = Mathf.Abs(x - gx);
        int dz = Mathf.Abs(z - gz);
        int min = Mathf.Min(dx, dz);

        return (dx + dz - min) + 1.41421356f * min;
    }

    // 简易二叉堆（只存格子索引，比较 fScore）

    static void HeapPush(List<int> heap, float[] keys, int value)
    {
        heap.Add(value);

        int i = heap.Count - 1;
        while (i > 0)
        {
            int parent = (i - 1) / 2;
            if (keys[heap[parent]] <= keys[heap[i]]) break;

            int tmp = heap[parent];
            heap[parent] = heap[i];
            heap[i] = tmp;
            i = parent;
        }
    }

    static int HeapPop(List<int> heap, float[] keys)
    {
        int top = heap[0];
        int last = heap.Count - 1;

        heap[0] = heap[last];
        heap.RemoveAt(last);

        int i = 0;
        int count = heap.Count;

        while (true)
        {
            int left = i * 2 + 1;
            int right = left + 1;
            int smallest = i;

            if (left < count && keys[heap[left]] < keys[heap[smallest]]) smallest = left;
            if (right < count && keys[heap[right]] < keys[heap[smallest]]) smallest = right;
            if (smallest == i) break;

            int tmp = heap[i];
            heap[i] = heap[smallest];
            heap[smallest] = tmp;
            i = smallest;
        }

        return top;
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

            // 关键约束：拉直后的直线不许离路面太远。
            // 否则"A* 贴着路算"会被拉直成横跨通道的长弦，勇者看起来就跑到路外了。
            if (routeDistance != null && routeDistance[x, z] > smoothMaxDeviation) return false;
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
