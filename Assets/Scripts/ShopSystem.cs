using UnityEngine;

/// <summary>
/// 波间商店：用击杀掉落的鬼币买巢穴升级、高阶怪兽、狂暴、治疗。
/// 打开期间游戏暂停计时由 WaveManager 控制。
/// </summary>
public class ShopSystem : MonoBehaviour
{
    public static ShopSystem I;

    public bool IsOpen { get; private set; }
    public int ClearedWave { get; private set; }

    public string Message { get; private set; }
    float messageTime;
    public bool HasMessage => Message != null && Time.time - messageTime < 2.4f;

    [Header("价格（鬼币）")]
    public int poisonCost = 50;
    public int rageCost = 25;
    public int healCost = 15;

    /// <summary>背包里的剧毒药水数量（商店购买）。</summary>
    public int PoisonCharges { get; private set; }

    bool rageForNextWave;

    /// <summary>狂暴：下一波所有怪兽伤害乘这个数。</summary>
    public float DamageMultiplier => rageForNextWave ? 1.5f : 1f;

    public bool RageArmed => rageForNextWave;

    void Awake()
    {
        I = this;
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    public void Begin(int clearedWave)
    {
        IsOpen = true;
        ClearedWave = clearedWave;
        Message = null;
    }

    public void Close()
    {
        IsOpen = false;
        rageForNextWave = false;
        Message = null;
    }

    public int NestUpgradeCost => Nest.I != null ? Nest.I.UpgradeCost : 0;

    public bool CanUpgradeNest => Nest.I != null && Nest.I.Level < Nest.I.maxLevel;

    // ---------------------------------------------------------- 购买

    public bool BuyNestUpgrade()
    {
        if (Nest.I == null) return false;
        if (Nest.I.Level >= Nest.I.maxLevel) { Say("巢穴已经满级"); return false; }

        int cost = Nest.I.UpgradeCost;
        if (!Pay(cost)) return false;

        Nest.I.Upgrade();
        Say("巢穴升到 " + Nest.I.Level + " 级，新放出的怪兽也是 " + Nest.I.Level + " 级");
        return true;
    }

    public bool BuyPoison()
    {
        if (!Pay(poisonCost)) return false;

        PoisonCharges++;
        Say("剧毒药水 +1（按 4 使用）");
        return true;
    }

    /// <summary>用掉一瓶。</summary>
    public bool UsePoison()
    {
        if (PoisonCharges <= 0) return false;
        PoisonCharges--;
        return true;
    }

    public bool BuyRage()
    {
        if (rageForNextWave) { Say("这一波已经狂暴了"); return false; }
        if (!Pay(rageCost)) return false;

        rageForNextWave = true;
        Say("狂暴：下一波怪兽伤害 +50%");
        return true;
    }

    public bool BuyHeal()
    {
        if (!Pay(healCost)) return false;

        Minion.HealAll();
        Say("全体怪兽回满血");
        return true;
    }

    bool Pay(int cost)
    {
        if (ManaSystem.I == null) return false;
        if (!ManaSystem.I.TrySpendGhost(cost))
        {
            Say("鬼币不够，需要 " + cost);
            return false;
        }
        return true;
    }

    void Say(string msg)
    {
        Message = msg;
        messageTime = Time.time;
    }

}
