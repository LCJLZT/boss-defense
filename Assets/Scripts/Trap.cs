using UnityEngine;

/// <summary>
/// 陷阱：范围内敌人被减速，有寿命限制。
/// 触发条件：陷阱 Collider 勾 Is Trigger，敌人带 Rigidbody（Is Kinematic）。
/// </summary>
public class Trap : MonoBehaviour
{
    [Header("减速")]
    [Tooltip("0.45 = 降到原速的 45%")] public float slowMultiplier = 0.45f;
    [Tooltip("离开陷阱后减速还会持续多久")] public float slowDuration = 2f;

    [Header("寿命")]
    [Tooltip("存活秒数，0 = 永久")] public float lifeTime = 30f;
    [Tooltip("剩这么多秒时开始闪烁提示")] public float warnTime = 5f;

    [Header("表现")]
    [Tooltip("视觉子物体，闪烁只缩放它，不影响触发范围")] public Transform visual;

    float age;
    Vector3 visualBaseScale;

    void Awake()
    {
        if (visual != null) visualBaseScale = visual.localScale;

        Renderer body = GetComponentInChildren<Renderer>();
        if (SpriteArt.TryAttach(transform, "trap", 0.06f, 1.7f, true))
        {
            if (body != null) body.enabled = false;
        }
    }

    void Update()
    {
        if (!GameManager.Ok) return;

        age += Time.deltaTime;

        if (lifeTime <= 0f) return;

        float left = lifeTime - age;

        // 快过期时收缩闪烁，避免玩家以为是 bug
        if (visual != null && warnTime > 0f && left <= warnTime)
        {
            float k = 0.7f + 0.3f * Mathf.PingPong(Time.time * 4f, 1f);
            visual.localScale = new Vector3(visualBaseScale.x * k, visualBaseScale.y, visualBaseScale.z * k);
        }

        if (left <= 0f) Destroy(gameObject);
    }

    void OnTriggerStay(Collider other)
    {
        HeroEnemy enemy = other.GetComponentInParent<HeroEnemy>();
        if (enemy != null && !enemy.IsDead)
            enemy.ApplySlow(slowMultiplier, slowDuration);
    }

    void OnDrawGizmosSelected()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.7f);
        Gizmos.DrawWireCube(transform.TransformPoint(box.center), box.size);
    }
}
