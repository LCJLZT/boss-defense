using UnityEngine;

/// <summary>
/// 陷阱：范围内敌人被减速。放在地面上，靠 Trigger 检测。
/// 注意：陷阱 Collider 需勾 Is Trigger，且敌人需要有 Rigidbody（Is Kinematic）。
/// </summary>
public class Trap : MonoBehaviour
{
    public float slowMultiplier = 0.5f;
    public float slowDuration = 1.5f;
    public float lifeTime = 30f;

    void Update()
    {
        lifeTime -= Time.deltaTime;
        if (lifeTime <= 0f) Destroy(gameObject);
    }

    void OnTriggerStay(Collider other)
    {
        HeroEnemy enemy = other.GetComponent<HeroEnemy>();
        if (enemy != null)
            enemy.ApplySlow(slowMultiplier, slowDuration);
    }
}
