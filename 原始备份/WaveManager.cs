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
        public int count = 6;
        public float hp = 20f;
        public float speed = 2f;
        public float spawnInterval = 1.2f;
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

    [Header("引用")]
    public GameObject enemyPrefab;
    public PathRoute route;
    public Nest nest;

    [Header("难度缩放（每波叠加）")]
    public float hpScalePerWave = 0.10f;
    public float speedScalePerWave = 0.02f;
    public float killReward = 5f;
    public float interWaveDelay = 6f;
    public float firstWaveDelay = 2f;

    public int currentWave { get; private set; } = -1;
    public int aliveCount => alive.Count;

    readonly List<HeroEnemy> alive = new List<HeroEnemy>();

    void Awake() { I = this; }

    void Start() { StartCoroutine(RunWaves()); }

    IEnumerator RunWaves()
    {
        yield return new WaitForSeconds(firstWaveDelay);

        for (int w = 0; w < waves.Count; w++)
        {
            currentWave = w;
            Wave cfg = waves[w];

            for (int i = 0; i < cfg.count; i++)
            {
                if (enemyPrefab == null || route == null) yield break;

                GameObject go = Instantiate(enemyPrefab, route.GetPoint(0), Quaternion.identity);
                HeroEnemy enemy = go.GetComponent<HeroEnemy>();
                if (enemy != null)
                {
                    enemy.Init(route, nest,
                        cfg.hp * (1f + hpScalePerWave * w),
                        cfg.speed * (1f + speedScalePerWave * w),
                        10f);
                    alive.Add(enemy);
                }
                yield return new WaitForSeconds(cfg.spawnInterval);
            }

            // 等这一波敌人清空（被击杀或到达巢穴）
            while (alive.Count > 0) yield return null;

            if (w < waves.Count - 1)
                yield return new WaitForSeconds(interWaveDelay);
        }

        GameManager.I?.Win();
    }

    public void OnEnemyKilled(HeroEnemy enemy)
    {
        if (alive.Remove(enemy))
            ManaSystem.I?.Add(killReward);
    }

    public void OnEnemyRemoved(HeroEnemy enemy)
    {
        alive.Remove(enemy);
    }
}
