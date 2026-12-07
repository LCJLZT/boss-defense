using System.Collections;
using UnityEngine;

/// <summary>
/// 敌人（勇者）：沿路线走向巢穴，可被攻击、被减速，到达巢穴扣血。
/// </summary>
public class HeroEnemy : MonoBehaviour
{
    public float maxHp = 20f;
    public float speed = 2f;
    public float arriveDamage = 10f;
    public float reachDistance = 0.25f;

    float hp;
    int targetIndex = 1;
    float slowMultiplier = 1f;
    PathRoute route;
    Nest nest;

    public void Init(PathRoute r, Nest n, float hpValue, float speedValue, float damage)
    {
        route = r;
        nest = n;
        maxHp = hpValue;
        hp = hpValue;
        speed = speedValue;
        arriveDamage = damage;
        targetIndex = 1;

        if (route != null && route.Count > 0)
            transform.position = route.GetPoint(0);
    }

    void Update()
    {
        if (route == null || route.Count == 0) return;

        Vector3 target = route.GetPoint(targetIndex);
        Vector3 delta = target - transform.position;
        delta.y = 0f;

        if (delta.magnitude <= reachDistance)
        {
            targetIndex++;
            if (targetIndex >= route.Count)
            {
                Arrive();
                return;
            }
            return;
        }

        transform.position += delta.normalized * speed * slowMultiplier * Time.deltaTime;
        if (delta.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(delta.normalized);
    }

    void Arrive()
    {
        WaveManager.I?.OnEnemyRemoved(this);
        if (nest != null) nest.TakeDamage(arriveDamage);
        Destroy(gameObject);
    }

    public void TakeDamage(float damage)
    {
        hp -= damage;
        if (hp <= 0f)
        {
            WaveManager.I?.OnEnemyKilled(this);
            Destroy(gameObject);
        }
    }

    public void ApplySlow(float multiplier, float duration)
    {
        StopAllCoroutines();
        StartCoroutine(SlowRoutine(multiplier, duration));
    }

    IEnumerator SlowRoutine(float multiplier, float duration)
    {
        slowMultiplier = multiplier;
        yield return new WaitForSeconds(duration);
        slowMultiplier = 1f;
    }
}
