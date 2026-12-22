using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敌人（勇者）：沿路线冲向巢穴，会拆挡路的小怪和墙。
/// 寻路：优先用 GridMap 的网格路线（墙会让它改道）；
/// 网格不可用时自动退回 PathRoute 折线 ，保证任何情况下游戏都能跑。
/// </summary>
public class HeroEnemy : MonoBehaviour
{
    [Header("兵种")]
    [Tooltip("兵种决定血量/攻击/速度，见 Balance.cs")] public HeroKind kind = HeroKind.Swordsman;

    [Header("数值")]
    [Tooltip("基础血量，运行时会被 WaveManager 覆盖")] public float maxHp = 20f;
    [Tooltip("移动速度（米/秒）")] public float speed = 2f;
    [Tooltip("走到巢穴时对巢穴造成的伤害")] public float arriveDamage = 10f;

    [Header("移动")]
    [Tooltip("出生后停多久才出发（秒）")] public float startDelay = 0f;
    [Tooltip("距目标点多近算到达")] public float reachDistance = 0.4f;
    [Tooltip("模型半高：Cube 高 1.4 就填 0.7，用来把模型正好放在地面上")] public float groundOffset = 0.7f;

    [Header("攻击（打小怪 / 砸墙）")]
    [Tooltip("关掉就退回老行为：勇者无视一切，直接冲向巢穴")] public bool fightMinions = true;
    [Tooltip("攻击半径")] public float attackRange = 1.9f;
    [Tooltip("每次攻击的伤害")] public float attackDamage = 6f;
    [Tooltip("攻击间隔（秒）")] public float attackInterval = 0.85f;
    [Tooltip("锁定目标后第一次出手的延迟")] public float firstHitDelay = 0.35f;

    [Header("寻路")]
    [Tooltip("用网格寻路（墙能改变路线）；关掉则永远走原来的折线")] public bool useGridPath = true;
    [Tooltip("重新算路的间隔（秒），越小越跟手，越大越省性能")] public float repathInterval = 0.4f;

    [Header("表现")]
    public float flashDuration = 0.09f;
    public float deathDuration = 0.18f;

    public float Hp { get; private set; }
    public float Hp01 => maxHp <= 0f ? 0f : Mathf.Clamp01(Hp / maxHp);
    public bool IsDead => Hp <= 0f;
    public bool IsFighting => currentTarget != null || targetWall != null;

    PathRoute route;
    Nest nest;
    int targetIndex = 1;
    float slowMultiplier = 1f;
    float slowTimer;
    bool reported;
    bool dying;

    Renderer bodyRenderer;
    MaterialPropertyBlock block;
    Color baseColor = Color.white;
    float flashTimer;
    bool artAttached;
    int artStyle;
    float startTimer;

    Minion currentTarget;
    Wall targetWall;
    float attackTimer;

    List<Vector3> path;
    int pathIndex;
    float repathTimer;
    int layoutVersion = -1;

    LineRenderer beam;
    float beamTimer;

    /// <summary>调试：在场景里画出勇者的当前路径（按空格开关）。</summary>
    public static bool DebugPath = false;
    LineRenderer pathLine;

    void Awake()
    {
        if (Hp <= 0f) Hp = maxHp;

        bodyRenderer = GetComponentInChildren<Renderer>();
        if (bodyRenderer != null)
        {
            block = new MaterialPropertyBlock();
            baseColor = VisualUtil.ReadColor(bodyRenderer);
        }

        beam = CreateBeam();
    }

    public void Init(PathRoute r, Nest n, float hpValue, float speedValue, float damage,
                     HeroKind heroKind = HeroKind.Swordsman, float startDelaySeconds = 0f)
    {
        kind = heroKind;
        startDelay = startDelaySeconds;
        startTimer = startDelaySeconds;
        route = r;
        nest = n;

        maxHp = Mathf.Max(1f, hpValue * Balance.HeroHpMul(kind));
        Hp = maxHp;
        speed = Mathf.Max(0.1f, speedValue * Balance.HeroSpeedMul(kind));
        arriveDamage = damage;

        attackDamage = Balance.HeroDamage(kind);
        attackRange = Balance.HeroRange(kind);
        attackInterval = Balance.HeroInterval(kind);

        artStyle = Random.Range(0, 2);   // 咕咕嘎嘎 或 牛来，随机一种外形
        ApplyKindVisual();

        targetIndex = 1;
        slowMultiplier = 1f;
        slowTimer = 0f;
        reported = false;
        dying = false;
        currentTarget = null;
        targetWall = null;
        attackTimer = 0f;
        path = null;
        pathIndex = 0;
        repathTimer = 0f;
        layoutVersion = -1;

        if (useGridPath) GridMap.Ensure(route);

        if (route != null && route.Count > 0)
            transform.position = route.GetPoint(0) + Vector3.up * groundOffset;
    }

    void ApplyKindVisual()
    {
        Color c = Balance.HeroColor(kind);
        if (bodyRenderer != null)
        {
            VisualUtil.SetColor(bodyRenderer.material, c);
            baseColor = c;
        }

        if (!artAttached)
        {
            bool boss = kind == HeroKind.Boss;
            string baseKey = "hero_" + Balance.HeroKey(kind);
            string key = boss ? baseKey : baseKey + (artStyle == 0 ? "_gugugaga" : "_niulai");

            float h = boss ? 1.6f : 0.6f;
            float size = boss ? 4.8f : 2.6f;

            bool ok = SpriteArt.TryAttachModel(transform, key, 0f, 1f);
            if (!ok) ok = SpriteArt.TryAttach(transform, key, h, size);

            // 图片对不上时退回旧命名
            if (!ok)
            {
                ok = SpriteArt.TryAttachModel(transform, baseKey, 0f, 1f);
                if (!ok) ok = SpriteArt.TryAttach(transform, baseKey, h, size);
            }

            if (ok)
            {
                artAttached = true;
                if (bodyRenderer != null) bodyRenderer.enabled = false;
            }
        }
    }

    void Update()
    {
        if (InputCompat.GetKeyDown(KeyCode.Space)) DebugPath = !DebugPath;

        UpdateFlash();
        UpdateBeam();
        UpdateDebugLine();

        if (dying || IsDead) return;
        if (!GameManager.Ok) return;

        if (startTimer > 0f)
        {
            startTimer -= Time.deltaTime;
            return;
        }

        UpdateSlowTimer();

        if (fightMinions && TryFightMinion()) return;
        if (TryFightWall()) return;

        Move();
    }

    // ------------------------------------------------ 移动

    void Move()
    {
        if (useGridPath && GridMap.I != null && GridMap.I.Ready)
        {
            UpdatePath();

            if (path != null)
            {
                FollowPath();
                return;
            }

            // 无路可走：去砸最近的那堵墙
            if (MoveTowardNearestWall()) return;
        }

        MoveAlongRoute();
    }

    void UpdatePath()
    {
        GridMap grid = GridMap.I;
        if (grid == null) return;

        bool layoutChanged = grid.LayoutVersion != layoutVersion;
        repathTimer -= Time.deltaTime;

        if (!layoutChanged && repathTimer > 0f && path != null) return;

        repathTimer = repathInterval;
        layoutVersion = grid.LayoutVersion;

        Vector3 goal = nest != null
            ? nest.transform.position
            : (route != null ? route.GetPoint(route.Count - 1) : transform.position);

        path = grid.FindPath(transform.position, goal);
        pathIndex = (path != null && path.Count > 1) ? 1 : 0;

        if (path != null) targetWall = null;
    }

    void FollowPath()
    {
        if (path == null) return;

        if (pathIndex >= path.Count)
        {
            Arrive();
            return;
        }

        Vector3 waypoint = path[pathIndex];
        Vector3 delta = new Vector3(waypoint.x, 0f, waypoint.z) - new Vector3(transform.position.x, 0f, transform.position.z);

        if (delta.magnitude <= reachDistance)
        {
            pathIndex++;
            if (pathIndex >= path.Count) Arrive();
            return;
        }

        StepToward(delta.normalized);
    }

    void StepToward(Vector3 dir)
    {
        transform.position += dir * (speed * slowMultiplier * Time.deltaTime);
        if (dir.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(dir);
    }

    void MoveAlongRoute()
    {
        if (route == null || route.Count == 0) return;

        Vector3 target = route.GetPoint(targetIndex);
        Vector3 delta = target - transform.position;
        delta.y = 0f;

        if (delta.magnitude <= reachDistance)
        {
            targetIndex++;
            if (targetIndex >= route.Count) Arrive();
            return;
        }

        StepToward(delta.normalized);
    }

    void Arrive()
    {
        // 隐藏彩蛋：刀盾狗 Boss 走到巢穴时触发 3D 魔王对决
        if (kind == HeroKind.Boss && BossDuel.CanStart && BossDuel.Begin(this)) return;

        if (nest != null) nest.TakeDamage(arriveDamage);
        Die(false);
    }

    // ------------------------------------------------ 砸墙

    bool TryFightWall()
    {
        // 有路就走，不砸墙 ，墙的价值是"引流"，不是"必须被拆"
        if (path != null) return false;

        if (targetWall == null || targetWall.IsDead) targetWall = FindNearestWall();
        if (targetWall == null) return false;

        if (FlatDistance(targetWall.transform.position) > attackRange) return false;

        attackTimer -= Time.deltaTime;
        if (attackTimer <= 0f)
        {
            targetWall.TakeDamage(attackDamage);
            ShowBeam(transform.position + Vector3.up * 0.8f, targetWall.transform.position + Vector3.up * 0.8f);
            attackTimer = attackInterval;
        }

        return true;
    }

    bool MoveTowardNearestWall()
    {
        if (targetWall == null || targetWall.IsDead) targetWall = FindNearestWall();
        if (targetWall == null) return false;

        Vector3 wallPos = targetWall.transform.position;
        Vector3 delta = FlatTo(wallPos);
        if (delta.magnitude <= attackRange) return false;

        // 还在路上：沿着自己这条路的折线走，不直线穿草地
        if (route != null && route.Count >= 2)
        {
            int heroSeg = ClosestSegmentIndex(transform.position);
            int wallSeg = ClosestSegmentIndex(wallPos);

            if (heroSeg < wallSeg)
            {
                Vector3 next = route.GetPoint(heroSeg + 1);
                Vector3 toNext = new Vector3(next.x - transform.position.x, 0f,
                                             next.z - transform.position.z);
                if (toNext.magnitude > 0.35f)
                {
                    StepToward(toNext.normalized);
                    return true;
                }
            }
            else if (heroSeg > wallSeg)
            {
                Vector3 prev = route.GetPoint(heroSeg);
                Vector3 toPrev = new Vector3(prev.x - transform.position.x, 0f,
                                             prev.z - transform.position.z);
                if (toPrev.magnitude > 0.35f)
                {
                    StepToward(toPrev.normalized);
                    return true;
                }
            }
        }

        StepToward(delta.normalized);
        return true;
    }

    // 自己这条路线折线上，离某点最近的那一段编号
    int ClosestSegmentIndex(Vector3 p)
    {
        if (route == null || route.Count < 2) return 0;

        int best = 0;
        float bestSqr = float.MaxValue;

        for (int i = 0; i < route.Count - 1; i++)
        {
            Vector3 a = route.GetPoint(i);
            Vector3 b = route.GetPoint(i + 1);

            Vector3 ab = b - a;
            ab.y = 0f;
            float len2 = ab.sqrMagnitude;
            if (len2 < 0.0001f) continue;

            Vector3 ap = p - a;
            ap.y = 0f;
            float u = Mathf.Clamp01(Vector3.Dot(ap, ab) / len2);
            Vector3 c = a + ab * u;

            float sqr = (c - p).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = i;
            }
        }

        return best;
    }

    // 自己这条路线折线上离某点最近的点
    Vector3 ClosestPointOnOwnRoute(Vector3 p)
    {
        if (route == null || route.Count < 2) return p;

        Vector3 best = p;
        float bestSqr = float.MaxValue;

        for (int i = 0; i < route.Count - 1; i++)
        {
            Vector3 a = route.GetPoint(i);
            Vector3 b = route.GetPoint(i + 1);

            Vector3 ab = b - a;
            ab.y = 0f;

            float len2 = ab.sqrMagnitude;
            if (len2 < 0.0001f) continue;

            Vector3 ap = p - a;
            ap.y = 0f;

            float u = Mathf.Clamp01(Vector3.Dot(ap, ab) / len2);
            Vector3 c = a + ab * u;

            float sqr = (c - p).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = c;
            }
        }

        return best;
    }

    Wall FindNearestWall()
    {
        Wall best = null;
        float bestSqr = float.MaxValue;
        Wall fallback = null;
        float fallbackSqr = float.MaxValue;

        var list = Wall.All;
        for (int i = 0; i < list.Count; i++)
        {
            Wall w = list[i];
            if (w == null || w.IsDead) continue;

            float sqr = FlatDistance(w.transform.position);
            sqr *= sqr;

            if (sqr < fallbackSqr)
            {
                fallbackSqr = sqr;
                fallback = w;
            }

            // 优先砸自己这条路上的墙，不跑到对面去
            if (route != null && DistanceToOwnRoute(w.transform.position) > 2.8f) continue;

            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = w;
            }
        }

        return best != null ? best : fallback;
    }

    // 自己这条路线到某点的距离（只算 XZ）
    float DistanceToOwnRoute(Vector3 p)
    {
        if (route == null || route.Count < 2) return 0f;

        float best = float.MaxValue;
        for (int i = 0; i < route.Count - 1; i++)
        {
            best = Mathf.Min(best, DistPointSegmentXZ(p, route.GetPoint(i), route.GetPoint(i + 1)));
        }
        return best;
    }

    static float DistPointSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        ab.y = 0f;
        Vector3 ap = p - a;
        ap.y = 0f;

        float len2 = ab.sqrMagnitude;
        float t = len2 < 0.0001f ? 0f : Mathf.Clamp01(Vector3.Dot(ap, ab) / len2);
        Vector3 c = a + ab * t;

        return new Vector2(p.x - c.x, p.z - c.z).magnitude;
    }

    // ------------------------------------------------ 打小怪

    bool TryFightMinion()
    {
        if (currentTarget == null || currentTarget.IsDead)
        {
            currentTarget = FindMinion();

            if (currentTarget == null) return false;

            attackTimer = firstHitDelay;
        }

        attackTimer -= Time.deltaTime;
        if (attackTimer <= 0f)
        {
            AttackMinion(currentTarget);
            attackTimer = attackInterval;
        }

        return true;
    }

    Minion FindMinion()
    {
        Minion best = null;
        float bestSqr = attackRange * attackRange;

        var list = Minion.All;
        for (int i = 0; i < list.Count; i++)
        {
            Minion m = list[i];
            if (m == null || m.IsDead) continue;

            float dist = FlatDistance(m.transform.position);
            float sqr = dist * dist;

            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = m;
            }
        }

        return best;
    }

    void AttackMinion(Minion target)
    {
        if (target == null) return;

        Vector3 from = transform.position + Vector3.up * 0.8f;
        Vector3 to = target.transform.position + Vector3.up * 0.4f;

        target.TakeDamage(attackDamage);
        ShowBeam(from, to);
    }

    // ------------------------------------------------ 工具

    float FlatDistance(Vector3 worldPos)
    {
        return FlatTo(worldPos).magnitude;
    }

    Vector3 FlatTo(Vector3 worldPos)
    {
        Vector3 d = worldPos - transform.position;
        d.y = 0f;
        return d;
    }

    void UpdateSlowTimer()
    {
        if (slowTimer <= 0f) return;

        slowTimer -= Time.deltaTime;
        if (slowTimer <= 0f) slowMultiplier = 1f;
    }

    // ------------------------------------------------ 伤害与死亡

    public void TakeDamage(float damage)
    {
        if (dying || IsDead) return;

        Hp -= damage;
        flashTimer = flashDuration;

        if (Hp > 0f)
        {
            Fx.Damage(transform.position + Vector3.up * 1.1f, damage, new Color(1f, 0.94f, 0.62f));
            return;
        }

        Hp = 0f;
        Die(true);
    }

    void Die(bool killed)
    {
        if (dying) return;

        dying = true;
        currentTarget = null;
        targetWall = null;
        Report(killed);

        if (beam != null) beam.enabled = false;

        StartCoroutine(DeathRoutine());
    }

    IEnumerator DeathRoutine()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        Vector3 startScale = transform.localScale;
        float t = 0f;

        while (t < deathDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, deathDuration));

            float pop = 1f + 0.35f * Mathf.Sin(k * Mathf.PI);
            transform.localScale = startScale * (pop * (1f - k * 0.9f));
            transform.position += Vector3.up * (0.5f * Time.deltaTime);

            yield return null;
        }

        Destroy(gameObject);
    }

    /// <summary>减速：取最强的减速倍率，并刷新持续时间。</summary>
    public void ApplySlow(float multiplier, float duration)
    {
        if (multiplier < slowMultiplier) slowMultiplier = multiplier;
        if (duration > slowTimer) slowTimer = duration;
    }

    void Report(bool killed)
    {
        if (reported) return;
        reported = true;

        if (WaveManager.I == null) return;
        if (killed) WaveManager.I.OnEnemyKilled(this);
        else WaveManager.I.OnEnemyRemoved(this);
    }

    // ------------------------------------------------ 表现

    void UpdateFlash()
    {
        if (flashTimer <= 0f || block == null || bodyRenderer == null) return;

        flashTimer -= Time.deltaTime;

        float k = Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, flashDuration));
        Color c = Color.Lerp(baseColor, Color.white, k * 0.9f);

        block.SetColor("_Color", c);
        block.SetColor("_BaseColor", c);
        bodyRenderer.SetPropertyBlock(block);

        if (flashTimer <= 0f) bodyRenderer.SetPropertyBlock(null);
    }

    void UpdateBeam()
    {
        if (beamTimer <= 0f) return;

        beamTimer -= Time.deltaTime;
        if (beamTimer <= 0f && beam != null) beam.enabled = false;
    }

    void ShowBeam(Vector3 from, Vector3 to)
    {
        if (beam == null) return;

        beam.enabled = true;
        beam.SetPosition(0, from);
        beam.SetPosition(1, to);
        beamTimer = 0.1f;
    }

    LineRenderer CreateBeam()
    {
        var go = new GameObject("HeroBeam");
        go.transform.SetParent(transform, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.startWidth = 0.09f;
        lr.endWidth = 0.03f;
        lr.material = VisualUtil.LineMaterial();
        lr.startColor = new Color(1f, 0.25f, 0.2f, 1f);
        lr.endColor = new Color(1f, 0.7f, 0.5f, 0.65f);
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.enabled = false;
        return lr;
    }

    void UpdateDebugLine()
    {
        if (!DebugPath)
        {
            if (pathLine != null) pathLine.enabled = false;
            return;
        }

        if (pathLine == null) pathLine = CreatePathLine();

        if (path == null || path.Count == 0)
        {
            pathLine.enabled = false;
            return;
        }

        pathLine.enabled = true;
        pathLine.positionCount = path.Count;

        for (int i = 0; i < path.Count; i++)
            pathLine.SetPosition(i, path[i] + Vector3.up * 0.12f);
    }

    LineRenderer CreatePathLine()
    {
        var go = new GameObject("DebugPath");
        go.transform.SetParent(transform, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.startWidth = 0.06f;
        lr.endWidth = 0.06f;
        lr.material = VisualUtil.LineMaterial();
        lr.startColor = new Color(1f, 0.2f, 1f, 0.95f);
        lr.endColor = new Color(0.6f, 0.2f, 1f, 0.95f);
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.enabled = false;
        return lr;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.9f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * 0.9f, new Vector3(0.5f, 0.1f, 0.5f));

        if (!fightMinions) return;
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.25f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
