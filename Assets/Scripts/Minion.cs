using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 小怪（防守单位）：自动攻击范围内最近的敌人，攻击时有可见光束。
/// 现在它自己也会被打死 —— 勇者会停下来拆它。
/// </summary>
public class Minion : MonoBehaviour
{
    /// <summary>场上所有活着的小怪，勇者从这里找目标，血条也从这里取。</summary>
    public static readonly List<Minion> All = new List<Minion>();

    [Header("攻击")]
    [Tooltip("攻击半径，放置预览圈就是这个大小")] public float range = 4f;
    [Tooltip("单次伤害")] public float damage = 7.5f;
    [Tooltip("攻击间隔（秒）")] public float attackInterval = 0.8f;
    [Tooltip("只打这一层的敌人，默认全部")] public LayerMask enemyMask = ~0;

    [Header("生存")]
    [Tooltip("小怪血量：勇者要打几下才能拆掉它")] public float maxHp = 25f;

    [Header("表现")]
    public bool showBeam = true;
    public float flashDuration = 0.08f;
    public float deathDuration = 0.14f;

    public float Hp { get; private set; }
    public float Hp01 => maxHp <= 0f ? 0f : Mathf.Clamp01(Hp / maxHp);
    public bool IsDead => Hp <= 0f;

    float cooldown;
    LineRenderer beam;
    float beamTimer;
    readonly Collider[] hits = new Collider[32];

    Renderer bodyRenderer;
    MaterialPropertyBlock block;
    Color baseColor = Color.white;
    float flashTimer;
    bool dying;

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
        All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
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

        if (cooldown > 0f)
        {
            cooldown -= Time.deltaTime;
            return;
        }

        if (FindTarget(out HeroEnemy target)) Attack(target);
    }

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

        target.TakeDamage(damage);
        cooldown = attackInterval;

        if (beam != null) ShowBeam(from, to);
    }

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

    void ShowBeam(Vector3 from, Vector3 to)
    {
        if (beam == null) return;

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
        lr.startColor = new Color(1f, 0.45f, 0.2f, 1f);
        lr.endColor = new Color(1f, 0.95f, 0.5f, 0.6f);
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
