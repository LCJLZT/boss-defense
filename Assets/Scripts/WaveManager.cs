using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 波次管理：10 波，每波由若干兵种小组组成，清空后打开商店，最后第 10 波是 Boss。
/// </summary>
public class WaveManager : MonoBehaviour
{
    public static WaveManager I;

    [System.Serializable]
    public class Group
    {
        [Tooltip("兵种")] public HeroKind kind = HeroKind.Swordsman;
        [Tooltip("这一组来几只")] public int count = 5;
        [Tooltip("组内出怪间隔（秒）")] public float interval = 1.1f;
    }

    [System.Serializable]
    public class Wave
    {
        [Tooltip("这一波的基础血量（再乘每波加成与兵种倍率）")] public float hp = 20f;
        [Tooltip("移动速度（米/秒）")] public float speed = 2f;
        public List<Group> groups = new List<Group>();

        public int TotalCount
        {
            get
            {
                int n = 0;
                if (groups != null)
                    for (int i = 0; i < groups.Count; i++) n += groups[i].count;
                return n;
            }
        }
    }

    [Header("波次配置（10 波）")]
    public List<Wave> waves = new List<Wave>
    {
        new Wave { hp = 20f, speed = 2.00f, groups = new List<Group> {
            new Group { kind = HeroKind.Swordsman, count = 6, interval = 1.15f } } },
        new Wave { hp = 24f, speed = 2.05f, groups = new List<Group> {
            new Group { kind = HeroKind.Swordsman, count = 4, interval = 1.10f },
            new Group { kind = HeroKind.Archer,    count = 3, interval = 1.10f } } },
        new Wave { hp = 30f, speed = 2.10f, groups = new List<Group> {
            new Group { kind = HeroKind.Shield, count = 3, interval = 1.20f },
            new Group { kind = HeroKind.Archer, count = 4, interval = 1.05f } } },
        new Wave { hp = 36f, speed = 2.15f, groups = new List<Group> {
            new Group { kind = HeroKind.Shield,    count = 3, interval = 1.10f },
            new Group { kind = HeroKind.Swordsman, count = 4, interval = 1.00f },
            new Group { kind = HeroKind.Mage,      count = 2, interval = 1.20f } } },
        new Wave { hp = 44f, speed = 2.20f, groups = new List<Group> {
            new Group { kind = HeroKind.Shield, count = 4, interval = 1.10f },
            new Group { kind = HeroKind.Archer, count = 4, interval = 1.00f },
            new Group { kind = HeroKind.Mage,   count = 2, interval = 1.20f } } },
        new Wave { hp = 52f, speed = 2.25f, groups = new List<Group> {
            new Group { kind = HeroKind.Swordsman, count = 6, interval = 0.95f },
            new Group { kind = HeroKind.Archer,    count = 3, interval = 1.00f },
            new Group { kind = HeroKind.Mage,      count = 2, interval = 1.20f } } },
        new Wave { hp = 62f, speed = 2.30f, groups = new List<Group> {
            new Group { kind = HeroKind.Shield, count = 5, interval = 1.05f },
            new Group { kind = HeroKind.Archer, count = 4, interval = 0.95f },
            new Group { kind = HeroKind.Mage,   count = 3, interval = 1.15f } } },
        new Wave { hp = 72f, speed = 2.35f, groups = new List<Group> {
            new Group { kind = HeroKind.Swordsman, count = 6, interval = 0.90f },
            new Group { kind = HeroKind.Shield,    count = 3, interval = 1.10f },
            new Group { kind = HeroKind.Mage,      count = 3, interval = 1.10f } } },
        new Wave { hp = 84f, speed = 2.40f, groups = new List<Group> {
            new Group { kind = HeroKind.Shield, count = 5, interval = 1.00f },
            new Group { kind = HeroKind.Archer, count = 4, interval = 0.90f },
            new Group { kind = HeroKind.Mage,   count = 4, interval = 1.05f } } },
        new Wave { hp = 96f, speed = 2.45f, groups = new List<Group> {
            new Group { kind = HeroKind.Shield,    count = 4, interval = 1.00f },
            new Group { kind = HeroKind.Archer,    count = 3, interval = 1.00f },
            new Group { kind = HeroKind.Mage,      count = 3, interval = 1.10f },
            new Group { kind = HeroKind.Swordsman, count = 4, interval = 0.90f },
            new Group { kind = HeroKind.Boss,      count = 1, interval = 2.50f } } },
    };

    [Header("引用（留空会自动在场景里找）")]
    public GameObject enemyPrefab;
    public PathRoute route;
    [Tooltip("第二条路线（可选，每波随机挑一条）")] public PathRoute route2;

    PathRoute waveRoute;
    public Nest nest;

    [Header("难度总开关")]
    [Tooltip("全场敌人血量倍率。1.0 = 出厂偏松；实测偏简单就往上加，偏难就往下减")]
    public float waveHpMultiplier = 1f;

    [Header("难度缩放（每波叠加）")]
    [Tooltip("每波血量 +10%")] public float hpScalePerWave = 0.10f;
    [Tooltip("每波速度 +2%")] public float speedScalePerWave = 0.02f;
    [Tooltip("每个敌人走到巢穴造成的伤害")] public float damagePerLeak = 10f;
    [Tooltip("击杀返还的魔力")] public float killReward = 5f;
    [Tooltip("击杀掉落的鬼币")] public float ghostPerKill = 3f;
    [Tooltip("Boss 掉落的鬼币")] public float ghostFromBoss = 30f;

    [Header("节奏")]
    [Tooltip("没有商店时的波间等待")] public float interWaveDelay = 6f;
    [Tooltip("开局到第一波的时间")] public float firstWaveDelay = 3f;
    [Tooltip("勇者出生后停多久才出发（秒）")] public float heroStartDelay = 10f;

    public int currentWave { get; private set; } = -1;
    public int totalWaves => waves != null ? waves.Count : 0;
    public int aliveCount { get { Prune(); return alive.Count; } }
    public IReadOnlyList<HeroEnemy> Alive { get { Prune(); return alive; } }
    public int Killed { get; private set; }
    public int Leaked { get; private set; }
    public float NextWaveCountdown { get; private set; }
    public bool Spawning { get; private set; }

    /// <summary>刚开波时给 HUD 的横幅文字。</summary>
    public string Announcement { get; private set; }
    public float AnnouncementTime { get; private set; }

    readonly List<HeroEnemy> alive = new List<HeroEnemy>();

    void Awake() { I = this; }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    void Start()
    {
        if (!AutoWire()) return;
        StartCoroutine(RunWaves());
    }

    /// <summary>引用没填就自动找，并给出明确报错，避免"点了 Play 什么都没发生"。</summary>
    bool AutoWire()
    {
        if (route == null)
        {
#if UNITY_2023_1_OR_NEWER
            route = Object.FindFirstObjectByType<PathRoute>();
#else
            route = Object.FindObjectOfType<PathRoute>();
#endif
            if (route != null) Debug.Log("[WaveManager] 自动找到 PathRoute：" + route.name);
        }

        if (route2 == null)
        {
            PathRoute[] allRoutes = Object.FindObjectsOfType<PathRoute>();
            for (int i = 0; i < allRoutes.Length; i++)
            {
                if (allRoutes[i] != route) { route2 = allRoutes[i]; break; }
            }
        }

        if (nest == null)
        {
#if UNITY_2023_1_OR_NEWER
            nest = Object.FindFirstObjectByType<Nest>();
#else
            nest = Object.FindObjectOfType<Nest>();
#endif
            if (nest != null) Debug.Log("[WaveManager] 自动找到 Nest：" + nest.name);
        }

        if (enemyPrefab == null)
        {
            Debug.LogError("[WaveManager] 没有设置 Enemy Prefab，无法刷怪。请用 工具 → 反向塔防 → 一键搭建场景。");
            return false;
        }

        if (route == null || route.Count < 2)
        {
            Debug.LogError("[WaveManager] 路线点不足 2 个。检查 Path 上 PathRoute 的 Points 是否按顺序拖好了。");
            return false;
        }

        return true;
    }

    /// <summary>给 HUD 用：看下一波是什么（不一定已经开波）。</summary>
    public bool TryPeekNextWave(out int waveNumber, out Wave wave)
    {
        waveNumber = 0;
        wave = null;

        if (waves == null) return false;

        int next = currentWave + 1;
        if (next < 0 || next >= waves.Count) return false;

        waveNumber = next + 1;
        wave = waves[next];
        return true;
    }

    /// <summary>对决彩蛋期间塔防暂停，但波次协程要继续等下去。</summary>
    static bool Running => GameManager.Ok || BossDuel.InDuel;

    IEnumerator RunWaves()
    {
        if (firstWaveDelay > 0f) yield return new WaitForSeconds(firstWaveDelay);

        for (int w = 0; w < waves.Count; w++)
        {
            if (!Running) yield break;

            currentWave = w;
            Wave cfg = waves[w];
            waveRoute = (route2 != null && Random.value < 0.5f) ? route2 : route;

            bool last = w == waves.Count - 1;
            Announcement = "第 " + (w + 1) + " 波" + (last ? "  Boss 来袭" : "  来袭");
            AnnouncementTime = Time.time;
            Fx.Play(SfxId.WaveStart);

            Spawning = true;

            if (cfg.groups != null)
            {
                for (int g = 0; g < cfg.groups.Count; g++)
                {
                    Group grp = cfg.groups[g];

                    for (int i = 0; i < grp.count; i++)
                    {
                        if (!Running) yield break;

                        SpawnOne(cfg, grp, w);

                        if (grp.interval > 0f) yield return new WaitForSeconds(grp.interval);
                        else yield return null;
                    }
                }
            }

            Spawning = false;

            // 等这一波敌人清空（被击杀 或 到达巢穴）
            while (aliveCount > 0)
            {
                if (!Running) yield break;
                yield return null;
            }

            if (w < waves.Count - 1)
            {
                if (ShopSystem.I != null)
                {
                    // 打完了进商店，等玩家点「开始下一波」
                    ShopSystem.I.Begin(w + 1);
                    while (ShopSystem.I.IsOpen)
                    {
                        if (!Running) yield break;
                        yield return null;
                    }
                }
                else
                {
                    NextWaveCountdown = interWaveDelay;
                    while (NextWaveCountdown > 0f)
                    {
                        if (!Running) yield break;
                        NextWaveCountdown -= Time.deltaTime;
                        yield return null;
                    }
                    NextWaveCountdown = 0f;
                }
            }
        }

        if (GameManager.I != null) GameManager.I.Win();
    }

    void SpawnOne(Wave cfg, Group grp, int waveIndex)
    {
        PathRoute useRoute = waveRoute != null ? waveRoute : route;
        Vector3 pos = useRoute.GetPoint(0);
        GameObject go = Instantiate(enemyPrefab, pos, Quaternion.identity);

        HeroEnemy enemy = go.GetComponentInChildren<HeroEnemy>();
        if (enemy == null)
        {
            Debug.LogError("[WaveManager] 敌人预制体上没有 HeroEnemy 组件：" + enemyPrefab.name);
            Destroy(go);
            return;
        }

        enemy.Init(useRoute, nest,
            cfg.hp * waveHpMultiplier * (1f + hpScalePerWave * waveIndex),
            cfg.speed * (1f + speedScalePerWave * waveIndex),
            damagePerLeak,
            grp.kind,
            heroStartDelay);

        alive.Add(enemy);
    }

    public void OnEnemyKilled(HeroEnemy enemy)
    {
        if (!alive.Remove(enemy)) return;

        Killed++;
        Fx.Play(SfxId.Kill);

        if (ManaSystem.I != null)
        {
            ManaSystem.I.Add(killReward);
            ManaSystem.I.AddGhost(enemy.kind == HeroKind.Boss ? ghostFromBoss : ghostPerKill);
        }
    }

    public void OnEnemyRemoved(HeroEnemy enemy)
    {
        if (!alive.Remove(enemy)) return;
        Leaked++;
    }

    /// <summary>清理已被销毁的引用（重开、外力销毁时兜底）。</summary>
    void Prune()
    {
        for (int i = alive.Count - 1; i >= 0; i--)
            if (alive[i] == null) alive.RemoveAt(i);
    }

    void OnDrawGizmos()
    {
        if (nest == null) return;
        Gizmos.color = new Color(0.7f, 0.3f, 1f, 0.8f);
        Gizmos.DrawWireSphere(nest.transform.position, 2f);
    }
}
