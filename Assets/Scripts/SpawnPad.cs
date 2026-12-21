using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 怪物生成台：怪兽只能放在台子上，一个台子一只。
/// 台子由编辑器工具在场景里摆好。
/// </summary>
public class SpawnPad : MonoBehaviour
{
    public static readonly List<SpawnPad> All = new List<SpawnPad>();

    public Minion occupant;

    public bool IsFree => occupant == null;

    /// <summary>怪物站立的位置。</summary>
    public Vector3 MountPoint => transform.position + Vector3.up * 0.55f;

    void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
    }

    public static SpawnPad FirstFree()
    {
        for (int i = 0; i < All.Count; i++)
        {
            SpawnPad p = All[i];
            if (p != null && p.IsFree) return p;
        }
        return null;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 0.6f, 0.6f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * 0.1f, new Vector3(1.2f, 0.2f, 1.2f));
    }
}
