using UnityEngine;

/// <summary>
/// 魔力：放置小怪/陷阱的唯一资源，随时间回复，击杀敌人返还。
/// </summary>
public class ManaSystem : MonoBehaviour
{
    public static ManaSystem I;

    [Header("经济参数")]
    public float startMana = 100f;
    public float regenPerSecond = 2f;
    public float maxMana = 400f;

    public float Mana { get; private set; }

    void Awake()
    {
        I = this;
        Mana = startMana;
    }

    void Update()
    {
        Mana = Mathf.Min(maxMana, Mana + regenPerSecond * Time.deltaTime);
    }

    public bool TrySpend(float cost)
    {
        if (Mana < cost) return false;
        Mana -= cost;
        return true;
    }

    public void Add(float value)
    {
        Mana = Mathf.Min(maxMana, Mana + value);
    }
}
