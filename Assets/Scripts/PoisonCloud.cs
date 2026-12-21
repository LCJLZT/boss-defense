using UnityEngine;

/// <summary>
/// 剧毒药水留下的毒雾：持续 10 秒，每秒扣范围内生命值的 5%。
/// 勇者和己方怪兽都掉血，墙不受影响。
/// </summary>
public class PoisonCloud : MonoBehaviour
{
    [Tooltip("毒雾半径（米）")] public float radius = 4f;
    [Tooltip("持续秒数")] public float duration = 15f;
    [Tooltip("每隔多久结算一次")] public float tickInterval = 1f;
    [Tooltip("每次结算扣最大生命的比例")] public float percentPerTick = 0.05f;

    float age;
    float tickTimer;

    void Update()
    {
        if (!GameManager.Ok) return;

        age += Time.deltaTime;
        tickTimer += Time.deltaTime;

        while (tickTimer >= tickInterval)
        {
            tickTimer -= tickInterval;
            Tick();
        }

        if (age >= duration) Destroy(gameObject);
    }

    void Tick()
    {
        Vector3 c = transform.position;

        // 敌方（勇者）
        WaveManager wm = WaveManager.I;
        if (wm != null)
        {
            var list = wm.Alive;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                HeroEnemy h = list[i];
                if (h == null || h.IsDead) continue;
                if (FlatDist(h.transform.position, c) > radius) continue;

                h.TakeDamage(h.maxHp * percentPerTick);
            }
        }

        // 自己人（怪兽）也会被毒到
        var minions = Minion.All;
        for (int i = minions.Count - 1; i >= 0; i--)
        {
            Minion m = minions[i];
            if (m == null || m.IsDead) continue;
            if (FlatDist(m.transform.position, c) > radius) continue;

            m.TakeDamage(m.maxHp * percentPerTick);
        }
    }

    static float FlatDist(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
