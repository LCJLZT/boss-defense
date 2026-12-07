using UnityEngine;

/// <summary>
/// 魔力：放置小怪/陷阱的唯一资源，随时间回复，击杀敌人返还。
/// </summary>
public class ManaSystem : MonoBehaviour
{
    public static ManaSystem I;

    [Header("经济参数")]
    [Tooltip("开局魔力，越大越轻松")] public float startMana = 100f;
    [Tooltip("每秒自然回复，决定经济循环速度")] public float regenPerSecond = 2f;
    [Tooltip("上限，防止无限囤积")] public float maxMana = 400f;

    public float Mana { get; private set; }

    public float Mana01 => maxMana <= 0f ? 0f : Mathf.Clamp01(Mana / maxMana);

    void Awake()
    {
        I = this;
        Mana = startMana;
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    void Update()
    {
        if (!GameManager.Ok) return;          // 胜负已分就停止回复
        if (Mana >= maxMana) return;
        Mana = Mathf.Min(maxMana, Mana + regenPerSecond * Time.deltaTime);
    }

    public bool CanAfford(float cost) => Mana >= cost;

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
