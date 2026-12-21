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
    public int highMonsterCost = 30;
    public int rageCost = 25;
    public int healCost = 15;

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

    public bool BuyHighMonster()
    {
        if (SpawnPad.FirstFree() == null) { Say("没有空的生成台"); return false; }
        if (!Pay(highMonsterCost)) return false;

        int lvl = Nest.I != null ? Nest.I.Level : 1;
        MonsterKind k = (MonsterKind)Random.Range(0, 5);
        SpawnOnFreePad(k, lvl);
        Say("买了一只 " + Balance.MonsterName(k) + " Lv." + lvl);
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

    void SpawnOnFreePad(MonsterKind kind, int level)
    {
        SpawnPad pad = SpawnPad.FirstFree();
        PlacementSystem ps = PlacementSystem.I;
        if (pad == null || ps == null || ps.minionPrefab == null) return;

        GameObject go = Instantiate(ps.minionPrefab, pad.MountPoint, Quaternion.identity);
        go.SetActive(false);

        Minion m = go.GetComponentInChildren<Minion>();
        if (m == null) { Destroy(go); return; }

        m.Init(kind, level);
        m.pad = pad;
        pad.occupant = m;

        go.SetActive(true);
        Fx.Play(SfxId.Place);
    }
}
