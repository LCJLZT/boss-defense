using UnityEngine;

/// <summary>
/// 两种资源：魔力（自动回复，战时放怪/陷阱/墙）、鬼币（击杀掉落，波间商店花）。
/// </summary>
public class ManaSystem : MonoBehaviour
{
    public static ManaSystem I;

    [Header("魔力")]
    [Tooltip("开局魔力，越大越轻松")] public float startMana = 100f;
    [Tooltip("每秒自然回复，决定经济循环速度")] public float regenPerSecond = 3f;
    [Tooltip("上限，防止无限囤积")] public float maxMana = 400f;

    [Header("鬼币")]
    [Tooltip("开局鬼币")] public float startGhost = 10f;

    public float Mana { get; private set; }
    public float Ghost { get; private set; }

    public float Mana01 => maxMana <= 0f ? 0f : Mathf.Clamp01(Mana / maxMana);

    void Awake()
    {
        I = this;
        Mana = startMana;
        Ghost = startGhost;
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    void Update()
    {
        if (!GameManager.Ok) return;
        if (ShopSystem.I != null && ShopSystem.I.IsOpen) return;   // 逛商店时不回魔力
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

    public void AddGhost(float value)
    {
        Ghost += Mathf.Max(0f, value);
    }

    public bool TrySpendGhost(float cost)
    {
        if (Ghost < cost) return false;
        Ghost -= cost;
        return true;
    }
}
