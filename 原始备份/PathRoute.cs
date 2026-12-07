using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 路线点管理：敌人按 points 顺序从 P0 走到最后一个点（巢穴）。
/// 用法：把本脚本挂在空物体 Path 上，然后把 P0~P5 拖进 Points 列表。
/// </summary>
public class PathRoute : MonoBehaviour
{
    public List<Transform> points = new List<Transform>();

    public int Count => points == null ? 0 : points.Count;

    public Vector3 GetPoint(int i)
    {
        if (points == null || points.Count == 0) return transform.position;
        i = Mathf.Clamp(i, 0, points.Count - 1);
        return points[i].position;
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
