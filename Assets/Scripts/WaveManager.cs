using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 波次管理：按 Waves 表刷怪，一波清空后进入下一波，全部守住即胜利。
/// </summary>
public class WaveManager : MonoBehaviour
{
    public static WaveManager I;

    [System.Serializable]
    public class Wave
    {
        [Tooltip("这一波的数量")] public int count = 6;
        [Tooltip("基础血量（会再乘上每波加成）")] public float hp = 20f;
        [Tooltip("移动速度（米/秒）")] public float speed = 2f;
        [Tooltip("出怪间隔（秒），越小压力越大")] public float spawnInterval = 1.2f;
    }

    [Header("波次配置")]
    public List<Wave> waves = new List<Wave>
    {
        new Wave { count = 6,  hp = 20f, speed = 2.0f, spawnInterval = 1.2f },
        new Wave { count = 8,  hp = 30f, speed = 2.1f, spawnInterval = 1.1f },
        new Wave { count = 10, hp = 45f, speed = 2.2f, spawnInterval = 1.0f },
        new Wave { count = 12, hp = 65f, speed = 2.3f, spawnInterval = 0.9f },
        new Wave { count = 15, hp = 90f, speed = 2.5f, spawnInterval = 0.8f },
    };

    [Header("引用（留空会自动在场景里找）")]
    public GameObject enemyPrefab;
    public PathRoute route;
    public Nest nest;

    [Header("难度总开关")]
    [Tooltip("全场敌人血量倍率。1.0 = 出厂偏松；实测偏简单就往上加，偏难就往下减")]
    public float waveHpMultiplier = 1f;

    [Header("难度缩放（每波叠加）")]
    [Tooltip("每波血量 +10%")] public float hpScalePerWave = 0.10f;
    [Tooltip("每波速度 +2%")] public float speedScalePerWave = 0.02f;
    [Tooltip("每个敌人走到巢穴造成的伤害")] public float damagePerLeak = 10f;
    [Tooltip("击杀返还的魔力")] public float killReward = 5f;

    [Header("节奏")]
    [Tooltip("两波之间的准备时间")] public float interWaveDelay = 6f;
    [Tooltip("开局到第一波的时间")] public float firstWaveDelay = 3f;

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

    IEnumerator RunWaves()
    {
        if (firstWaveDelay > 0f) yield return new WaitForSeconds(firstWaveDelay);

        for (int w = 0; w < waves.Count; w++)
        {
            if (!GameManager.Ok) yield break;

            currentWave = w;
            Wave cfg = waves[w];

            Announcement = "第 " + (w + 1) + " 波  来袭";
            AnnouncementTime = Time.time;
            Fx.Play(SfxId.WaveStart);

            Spawning = true;
            for (int i = 0; i < cfg.count; i++)
            {
                if (!GameManager.Ok) yield break;

                SpawnOne(cfg, w);

                if (cfg.spawnInterval > 0f) yield return new WaitForSeconds(cfg.spawnInterval);
                else yield return null;
            }
            Spawning = false;

            // 等这一波敌人清空（被击杀 或 到达巢穴）
            while (aliveCount > 0)
            {
                if (!GameManager.Ok) yield break;
                yield return null;
            }

            if (w < waves.Count - 1)
            {
                NextWaveCountdown = interWaveDelay;
                while (NextWaveCountdown > 0f)
                {
                    if (!GameManager.Ok) yield break;
                    NextWaveCountdown -= Time.deltaTime;
                    yield return null;
                }
                NextWaveCountdown = 0f;
            }
        }

        if (GameManager.I != null) GameManager.I.Win();
    }

    void SpawnOne(Wave cfg, int waveIndex)
    {
        Vector3 pos = route.GetPoint(0);
        GameObject go = Instantiate(enemyPrefab, pos, Quaternion.identity);

        HeroEnemy enemy = go.GetComponentInChildren<HeroEnemy>();
        if (enemy == null)
        {
            Debug.LogError("[WaveManager] 敌人预制体上没有 HeroEnemy 组件：" + enemyPrefab.name);
            Destroy(go);
            return;
        }

        enemy.Init(route, nest,
            cfg.hp * waveHpMultiplier * (1f + hpScalePerWave * waveIndex),
            cfg.speed * (1f + speedScalePerWave * waveIndex),
            damagePerLeak);

        alive.Add(enemy);
    }

    public void OnEnemyKilled(HeroEnemy enemy)
    {
        if (!alive.Remove(enemy)) return;

        Killed++;
        Fx.Play(SfxId.Kill);
        if (ManaSystem.I != null) ManaSystem.I.Add(killReward);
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
