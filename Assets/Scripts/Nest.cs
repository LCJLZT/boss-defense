using UnityEngine;

/// <summary>
/// 巢穴：敌人的目标点，血量归零即失败。
/// 表现层：受击缩放、屏幕震动、受击音效、飘伤害数字。
/// </summary>
public class Nest : MonoBehaviour
{
    public static Nest I;

    [Header("血量")]
    [Tooltip("巢穴血量 ÷ 漏怪伤害 = 允许漏掉的敌人数量")] public float maxHp = 100f;

    [Header("等级")]
    [Tooltip("巢穴等级 = 新放出的怪兽等级")] public int level = 1;
    public int maxLevel = 4;
    [Tooltip("每升一级增加的血量")] public float hpPerLevel = 30f;

    /// <summary>下一级要多少鬼币：先少后多（20 / 60 / 150）。</summary>
    public int UpgradeCost
    {
        get
        {
            switch (level)
            {
                case 1: return 20;
                case 2: return 60;
                case 3: return 150;
            }
            return 999;
        }
    }

    /// <summary>等级（外部读取用）。</summary>
    public int Level => level;

    [Header("受击反馈")]
    [Tooltip("留空则用自己，填子物体会更自然（不缩放碰撞体）")] public Transform visual;
    public float flashTime = 0.18f;
    public float shakeAmplitude = 0.18f;
    public float shakeDuration = 0.22f;

    public float Hp { get; private set; }
    public float Hp01 => maxHp <= 0f ? 0f : Mathf.Clamp01(Hp / maxHp);

    Vector3 baseScale;
    float flash;

    void Awake()
    {
        I = this;
        Hp = maxHp;
        baseScale = Target.localScale;

        ApplyArt();
    }

    void ApplyArt()
    {
        if (SpriteArt.TryAttachModel(transform, "nest", 0f, 1f)) return;

        // 根节点缩放是 2，所以局部尺寸取一半，世界尺寸才是 3
        if (SpriteArt.TryAttach(transform, "nest", 0.3f, 1.5f))
        {
            Renderer r = GetComponent<Renderer>();
            if (r != null) r.enabled = false;
        }
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    Transform Target => visual != null ? visual : transform;

    void Update()
    {
        Transform t = Target;

        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            float k = Mathf.Clamp01(flash / Mathf.Max(0.01f, flashTime));
            t.localScale = baseScale * (1f + 0.12f * k);
        }
        else if (t.localScale != baseScale)
        {
            t.localScale = baseScale;
        }
    }

    public bool Upgrade()
    {
        if (level >= maxLevel) return false;

        level++;
        maxHp += hpPerLevel;
        Hp = maxHp;
        flash = flashTime;
        Fx.Play(SfxId.NestHit);
        return true;
    }

    public void TakeDamage(float damage)
    {
        if (!GameManager.Ok) return;

        Hp -= damage;
        flash = flashTime;

        Fx.Play(SfxId.NestHit);
        Fx.Shake(shakeAmplitude, shakeDuration);
        Fx.Damage(transform.position + Vector3.up * 1.7f, damage, new Color(1f, 0.45f, 0.9f));

        if (Hp <= 0f)
        {
            Hp = 0f;
            if (GameManager.I != null) GameManager.I.Lose();
        }
    }
}
