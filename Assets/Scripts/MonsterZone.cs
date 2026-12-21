using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 生成区：巢穴旁边的矩形区域，新怪兽只能放这里（格子上随便哪一格都行）。
/// </summary>
public class MonsterZone : MonoBehaviour
{
    public static MonsterZone I;

    [Tooltip("区域中心（世界坐标 XZ）")] public Vector2 center = new Vector2(21.8f, 1.5f);
    [Tooltip("区域大小（宽、深）")] public Vector2 size = new Vector2(7.8f, 26f);
    [Tooltip("列数 / 行数")] public int cols = 3;
    public int rows = 10;

    void Awake()
    {
        I = this;
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    public bool Contains(Vector3 world)
    {
        float dx = Mathf.Abs(world.x - center.x);
        float dz = Mathf.Abs(world.z - center.y);
        return dx <= size.x * 0.5f && dz <= size.y * 0.5f;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.35f, 0.85f, 0.55f, 0.8f);
        Gizmos.DrawWireCube(new Vector3(center.x, 0.05f, center.y),
                            new Vector3(size.x, 0.1f, size.y));
    }
}

/// <summary>
/// 格子占用表：一个格子只能站一只怪兽。
/// </summary>
public static class MonsterGrid
{
    static readonly Dictionary<long, Minion> map = new Dictionary<long, Minion>();

    static long Key(int x, int z)
    {
        return ((long)x << 32) ^ (uint)z;
    }

    public static Minion Get(int x, int z)
    {
        map.TryGetValue(Key(x, z), out Minion m);
        return m;
    }

    public static bool IsFree(int x, int z)
    {
        Minion m = Get(x, z);
        return m == null || m.IsDead;
    }

    public static bool TryReserve(int x, int z, Minion m)
    {
        if (m == null) return false;
        if (!IsFree(x, z)) return false;

        map[Key(x, z)] = m;
        return true;
    }

    public static void Release(int x, int z, Minion m)
    {
        long k = Key(x, z);
        if (!map.TryGetValue(k, out Minion cur)) return;
        if (cur == m) map.Remove(k);
    }

    public static void Clear()
    {
        map.Clear();
    }
}
