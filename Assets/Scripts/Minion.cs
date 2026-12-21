using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 怪兽：站在生成台上，自动攻击范围内最近的勇者。
/// 有五种兵种（盾/弓/法/剑/治疗），等级越高越强，同兵种同级可以合成升级。
/// </summary>
public class Minion : MonoBehaviour
{
    /// <summary>场上所有活着的怪兽，勇者从这里找目标，血条也从这里取。</summary>
    public static readonly List<Minion> All = new List<Minion>();

    [Header("兵种")]
    [Tooltip("兵种决定基础数值，见 Balance.cs")] public MonsterKind kind = MonsterKind.Swordsman;
    [Tooltip("等级 1~5，巢穴等级决定新放的等级，同级同兵种可合成 +1")] public int level = 1;

    [Header("攻击")]
    [Tooltip("攻击半径")] public float range = 4f;
    [Tooltip("单次伤害")] public float damage = 7.5f;
    [Tooltip("攻击间隔（秒）")] public float attackInterval = 0.8f;
    [Tooltip("只打这一层的敌人，默认全部")] public LayerMask enemyMask = ~0;

    [Header("生存")]
    [Tooltip("怪兽血量：勇者要打几下才能拆掉它")] public float maxHp = 25f;

    [Header("表现")]
    public bool showBeam = true;
    public float flashDuration = 0.08f;
    public float deathDuration = 0.14f;

    /// <summary>所在生成台，死掉或合成消失时要还回去。</summary>
    [System.NonSerialized] public SpawnPad pad;

    /// <summary>占用的格子（拖动时更新）。</summary>
    [System.NonSerialized] public int cellX, cellZ;
    [System.NonSerialized] public bool hasCell;

    public float Hp { get; private set; }
    public float Hp01 => maxHp <= 0f ? 0f : Mathf.Clamp01(Hp / maxHp);
    public bool IsDead => Hp <= 0f;
    public bool IsHealer => kind == MonsterKind.Healer;

    static float nextMergeScan;

    float cooldown;
    LineRenderer beam;
    float beamTimer;
    readonly Collider[] hits = new Collider[32];

    Renderer bodyRenderer;
    MaterialPropertyBlock block;
    Color baseColor = Color.white;
    float flashTimer;
    bool dying;
    bool artAttached;

    void Awake()
    {
        Hp = maxHp;

        if (showBeam) beam = CreateBeam();

        bodyRenderer = GetComponentInChildren<Renderer>();
        if (bodyRenderer != null)
        {
            block = new MaterialPropertyBlock();
            baseColor = VisualUtil.ReadColor(bodyRenderer);
        }
    }

    void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
        if (pad != null && pad.occupant == this) pad.occupant = null;
        if (hasCell)
        {
            MonsterGrid.Release(cellX, cellZ, this);
            hasCell = false;
        }
    }

    /// <summary>放置/商店调用：换兵种和等级，并把数值刷成对应的值。</summary>
    public void Init(MonsterKind k, int lvl)
    {
        kind = k;
        level = Mathf.Clamp(lvl, 1, Balance.MaxMonsterLevel);
        RefreshStats(true);
        ApplyKindVisual();
    }

    void RefreshStats(bool fullHeal)
    {
        maxHp = Balance.MonsterHpAtLevel(kind, level);
        damage = Balance.MonsterDamageAtLevel(kind, level);
        range = Balance.MonsterRange(kind);
        attackInterval = Balance.MonsterInterval(kind);
        if (fullHeal) Hp = maxHp;
    }

    void ApplyKindVisual()
    {
        Color c = Balance.MonsterColors[(int)kind];
        if (bodyRenderer != null)
        {
            VisualUtil.SetColor(bodyRenderer.material, c);
            baseColor = c;
        }

        if (!artAttached)
        {
            string key = "monster_" + Balance.MonsterKey(kind);
            bool ok = SpriteArt.TryAttachModel(transform, key, 0f, 1f);
            if (!ok) ok = SpriteArt.TryAttach(transform, key, 0.9f, 2.0f);

            if (ok)
            {
                artAttached = true;
                if (bodyRenderer != null) bodyRenderer.enabled = false;
            }
        }
    }

    void Update()
    {
        UpdateFlash();

        if (beamTimer > 0f)
        {
            beamTimer -= Time.deltaTime;
            if (beamTimer <= 0f && beam != null) beam.enabled = false;
        }

        if (dying || IsDead) return;
        if (!GameManager.Ok) return;

        TryMergeScan();

        if (IsHealer)
        {
            UpdateHeal();
            return;
        }

        if (cooldown > 0f)
        {
            cooldown -= Time.deltaTime;
            return;
        }

        if (FindTarget(out HeroEnemy target)) Attack(target);
    }

    // ---------------------------------------------------------- 攻击

    bool FindTarget(out HeroEnemy best)
    {
        best = null;

        int count = Physics.OverlapSphereNonAlloc(transform.position, range, hits, enemyMask,
                                                 QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider c = hits[i];
            if (c == null) continue;

            HeroEnemy enemy = c.GetComponentInParent<HeroEnemy>();
            if (enemy == null || enemy.IsDead) continue;

            float d = (enemy.transform.position - transform.position).sqrMagnitude;
            if (d < nearest)
            {
                nearest = d;
                best = enemy;
            }
        }

        return best != null;
    }

    void Attack(HeroEnemy target)
    {
        Vector3 from = transform.position + Vector3.up * 0.6f;
        Vector3 to = target.transform.position + Vector3.up * 0.4f;

        float dmg = damage;
        if (ShopSystem.I != null) dmg *= ShopSystem.I.DamageMultiplier;

        if (kind == MonsterKind.Mage)
        {
            // 法师溅射：目标周围 1.4 米内的勇者都吃伤害
            int n = Physics.OverlapSphereNonAlloc(target.transform.position, 1.4f, hits, enemyMask,
                                                  QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = hits[i];
                if (c == null) continue;
                HeroEnemy h = c.GetComponentInParent<HeroEnemy>();
                if (h != null && !h.IsDead) h.TakeDamage(dmg);
            }
        }
        else
        {
            target.TakeDamage(dmg);
        }

        cooldown = attackInterval;
        if (beam != null) ShowBeam(from, to);
    }

    // ---------------------------------------------------------- 治疗

    void UpdateHeal()
    {
        if (cooldown > 0f)
        {
            cooldown -= Time.deltaTime;
            return;
        }

        Minion target = FindWounded();
        if (target == null) return;

        float amount = Balance.HealAmount(level);
        target.Heal(amount);
        cooldown = attackInterval;

        Vector3 from = transform.position + Vector3.up * 0.6f;
        Vector3 to = target.transform.position + Vector3.up * 0.6f;
        if (beam != null) ShowBeam(from, to);
        Fx.Damage(to, amount, new Color(0.45f, 1f, 0.65f));
    }

    Minion FindWounded()
    {
        Minion best = null;
        float bestRatio = 0.985f;
        float rangeSqr = range * range;

        for (int i = 0; i < All.Count; i++)
        {
            Minion m = All[i];
            if (m == null || m == this || m.dying || m.IsDead) continue;
            if (m.Hp01 >= bestRatio) continue;
            if ((m.transform.position - transform.position).sqrMagnitude > rangeSqr) continue;

            bestRatio = m.Hp01;
            best = m;
        }

        return best;
    }

    public void Heal(float amount)
    {
        if (dying || IsDead) return;
        Hp = Mathf.Min(maxHp, Hp + amount);
    }

    public static void HealAll()
    {
        for (int i = 0; i < All.Count; i++)
        {
            Minion m = All[i];
            if (m != null && !m.IsDead) m.Hp = m.maxHp;
        }
    }

    // ---------------------------------------------------------- 合成

    /// <summary>同兵种同级、距离 3 米内会自动合成，等级 +1。</summary>
    void TryMergeScan()
    {
        if (Time.time < nextMergeScan) return;
        nextMergeScan = Time.time + 0.7f;

        for (int i = 0; i < All.Count; i++)
        {
            Minion a = All[i];
            if (a == null || a.dying || a.IsDead) continue;
            if (a.level >= Balance.MaxMonsterLevel) continue;

            for (int j = i + 1; j < All.Count; j++)
            {
                Minion b = All[j];
                if (b == null || b.dying || b.IsDead) continue;
                if (a.kind != b.kind || a.level != b.level) continue;
                if ((a.transform.position - b.transform.position).sqrMagnitude > 9f) continue;

                a.Absorb(b);
                return;
            }
        }
    }

    void Absorb(Minion other)
    {
        level = Mathf.Min(Balance.MaxMonsterLevel, level + 1);
        RefreshStats(true);
        ApplyKindVisual();

        Fx.Play(SfxId.Place);
        Fx.Damage(transform.position + Vector3.up * 1.3f, level, new Color(1f, 0.95f, 0.4f));

        if (other != null) other.MergeOut();
    }

    void MergeOut()
    {
        if (dying) return;
        dying = true;
        StartCoroutine(MergeOutRoutine());
    }

    IEnumerator MergeOutRoutine()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        Vector3 startScale = transform.localScale;
        float t = 0f;

        while (t < 0.16f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.16f);
            transform.localScale = startScale * (1f - k);
            yield return null;
        }

        Destroy(gameObject);
    }

    // ---------------------------------------------------------- 受击

    public void TakeDamage(float amount)
    {
        if (dying || IsDead) return;

        Hp -= amount;
        flashTimer = flashDuration;

        Fx.Damage(transform.position + Vector3.up * 1.2f, amount, new Color(1f, 0.55f, 0.45f));

        if (Hp <= 0f)
        {
            Hp = 0f;
            Die();
        }
    }

    void Die()
    {
        if (dying) return;

        dying = true;
        Fx.Play(SfxId.MinionDie);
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

            transform.localScale = startScale * (1f - k * 0.85f);
            transform.position += Vector3.up * (0.4f * Time.deltaTime);

            yield return null;
        }

        Destroy(gameObject);
    }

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

    // ---------------------------------------------------------- 光束

    void ShowBeam(Vector3 from, Vector3 to)
    {
        if (beam == null) return;

        Color c = kind == MonsterKind.Healer
            ? new Color(0.4f, 1f, 0.6f, 1f)
            : Balance.MonsterColors[(int)kind];

        beam.startColor = c;
        beam.endColor = new Color(c.r, c.g, c.b, 0.55f);

        beam.enabled = true;
        beam.SetPosition(0, from);
        beam.SetPosition(1, to);
        beamTimer = 0.09f;
    }

    LineRenderer CreateBeam()
    {
        var go = new GameObject("AttackBeam");
        go.transform.SetParent(transform, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.startWidth = 0.08f;
        lr.endWidth = 0.02f;
        lr.material = VisualUtil.LineMaterial();
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.enabled = false;
        return lr;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.25f, 0.85f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, range);
    }
}
