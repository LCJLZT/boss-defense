using UnityEngine;

/// <summary>
/// 巢穴：敌人的目标点，血量归零即失败。
/// </summary>
public class Nest : MonoBehaviour
{
    public static Nest I;

    public float maxHp = 100f;
    public float Hp { get; private set; }

    void Awake()
    {
        I = this;
        Hp = maxHp;
    }

    public void TakeDamage(float damage)
    {
        Hp -= damage;
        if (Hp <= 0f)
        {
            Hp = 0f;
            GameManager.I?.Lose();
        }
    }
}
