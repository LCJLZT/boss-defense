using UnityEngine;

/// <summary>
/// 小怪：自动攻击范围内最近的敌人。
/// </summary>
public class Minion : MonoBehaviour
{
    public float range = 4f;
    public float damage = 6f;
    public float attackInterval = 0.8f;

    float cooldown;

    void Update()
    {
        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;

        HeroEnemy nearest = null;
        float best = float.MaxValue;

        Collider[] hits = Physics.OverlapSphere(transform.position, range);
        foreach (Collider hit in hits)
        {
            HeroEnemy enemy = hit.GetComponent<HeroEnemy>();
            if (enemy == null) continue;

            float dist = (enemy.transform.position - transform.position).sqrMagnitude;
            if (dist < best)
            {
                best = dist;
                nearest = enemy;
            }
        }

        if (nearest != null)
        {
            nearest.TakeDamage(damage);
            cooldown = attackInterval;
            // 简单攻击反馈：画一条线
            Debug.DrawLine(transform.position + Vector3.up * 0.5f,
                           nearest.transform.position + Vector3.up * 0.5f,
                           Color.red, 0.15f);
        }
    }
}
