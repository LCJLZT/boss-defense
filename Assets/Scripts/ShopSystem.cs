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
        if (!FindFreeCell(out int fx, out int fz)) { Say("生成区已经放满了"); return false; }
        if (!Pay(highMonsterCost)) return false;

        int lvl = Nest.I != null ? Nest.I.Level : 1;
        MonsterKind k = (MonsterKind)Random.Range(0, 5);
        SpawnOnFreeCell(k, lvl, fx, fz);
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

    bool FindFreeCell(out int cx, out int cz)
    {
        cx = cz = 0;

        GridMap grid = GridMap.I;
        if (grid == null || !grid.Ready) return false;

        Vector2 zc = MonsterZone.I != null ? MonsterZone.I.center : new Vector2(21.8f, 1.5f);
        Vector2 zs = MonsterZone.I != null ? MonsterZone.I.size : new Vector2(7.8f, 26f);

        int cols = Mathf.Max(1, Mathf.FloorToInt(zs.x / grid.cellSize));
        int rows = Mathf.Max(1, Mathf.FloorToInt(zs.y / grid.cellSize));

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                Vector3 p = new Vector3(zc.x - zs.x * 0.5f + grid.cellSize * (c + 0.5f),
                                        0f,
                                        zc.y - zs.y * 0.5f + grid.cellSize * (r + 0.5f));

                if (!grid.WorldToCell(p, out int x, out int z)) continue;
                if (!MonsterGrid.IsFree(x, z)) continue;

                cx = x;
                cz = z;
                return true;
            }
        }

        return false;
    }

    void SpawnOnFreeCell(MonsterKind kind, int level, int cx, int cz)
    {
        PlacementSystem ps = PlacementSystem.I;
        GridMap grid = GridMap.I;
        if (ps == null || ps.minionPrefab == null || grid == null) return;

        Vector3 center = grid.CellCenter(cx, cz);

        GameObject go = Instantiate(ps.minionPrefab, new Vector3(center.x, 0.05f, center.z), Quaternion.identity);
        go.SetActive(false);

        Minion m = go.GetComponentInChildren<Minion>();
        if (m == null) { Destroy(go); return; }

        m.Init(kind, level);
        m.cellX = cx;
        m.cellZ = cz;
        m.hasCell = true;
        MonsterGrid.TryReserve(cx, cz, m);

        go.SetActive(true);
        Fx.Play(SfxId.Place);
    }
}
