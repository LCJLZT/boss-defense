using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 路线点管理：敌人按 points 顺序从 P0 走到最后一个点（巢穴）。
/// 兼容两种用法：
///   1) 把 P0~P5 拖进 Points（推荐，顺序可控）
///   2) Points 留空，脚本自动按子物体顺序收集
/// </summary>
public class PathRoute : MonoBehaviour
{
    public List<Transform> points = new List<Transform>();

    public int Count => points == null ? 0 : points.Count;

    void Awake()
    {
        CollectChildren();
    }

    /// <summary>Points 为空时，把子物体按顺序收进来。</summary>
    public void CollectChildren()
    {
        if (points != null && points.Count > 0) return;
        points = new List<Transform>();
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child != null) points.Add(child);
        }
    }

    public Vector3 GetPoint(int index)
    {
        if (points == null || points.Count == 0) return transform.position;
        if (index < 0) index = 0;
        if (index >= points.Count) index = points.Count - 1;
        return points[index] != null ? points[index].position : transform.position;
    }

    /// <summary>整条路线的长度，调数值时要看这个数。</summary>
    public float TotalLength
    {
        get
        {
            if (Count < 2) return 0f;
            float len = 0f;
            for (int i = 0; i < Count - 1; i++)
                len += Vector3.Distance(GetPoint(i), GetPoint(i + 1));
            return len;
        }
    }

    // 在 Scene 视图里画出路线，方便摆点
    void OnDrawGizmos()
    {
        if (points == null || points.Count < 2) return;

        Gizmos.color = Color.yellow;
        for (int i = 0; i < points.Count - 1; i++)
        {
            if (points[i] == null || points[i + 1] == null) continue;
            Gizmos.DrawLine(points[i].position, points[i + 1].position);
            Gizmos.DrawSphere(points[i].position, 0.3f);
        }

        if (points[points.Count - 1] != null)
            Gizmos.DrawSphere(points[points.Count - 1].position, 0.5f);
    }
}
