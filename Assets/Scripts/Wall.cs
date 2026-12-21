using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家放的墙：占住一个网格格子，被勇者砸会掉血，塌了就把格子让出来。
/// 由 PlacementSystem 在运行时生成（不需要预制体）。
/// </summary>
public class Wall : MonoBehaviour
{
    public static readonly List<Wall> All = new List<Wall>();

    [Header("耐久")]
    [Tooltip("墙的血量：勇者要砸几下才能拆穿")] public float maxHp = 45f;

    [Header("反弹伤害")]
    [Tooltip("勇者砸墙时自己受多少伤（0 = 不受伤）")] public float thorns = 0f;

    [Header("表现")]
    public float flashDuration = 0.08f;
    public float collapseDuration = 0.18f;

    public int CellX;
    public int CellZ;

    [Tooltip("这堵墙封住的格子（含两侧，保证整条路被封死）")]
    public System.Collections.Generic.List<Vector2Int> blockedCells = new System.Collections.Generic.List<Vector2Int>();

    public float Hp { get; private set; }
    public float Hp01 => maxHp <= 0f ? 0f : Mathf.Clamp01(Hp / maxHp);
    public bool IsDead => Hp <= 0f;

    Renderer bodyRenderer;
    MaterialPropertyBlock block;
    Color baseColor = Color.white;
    float flashTimer;
    bool dying;

    void Awake()
    {
        Hp = maxHp;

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
        if (flashTimer <= 0f || block == null || bodyRenderer == null) return;

        flashTimer -= Time.deltaTime;

        float k = Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, flashDuration));
        Color c = Color.Lerp(baseColor, Color.white, k * 0.85f);

        block.SetColor("_Color", c);
        block.SetColor("_BaseColor", c);
        bodyRenderer.SetPropertyBlock(block);

        if (flashTimer <= 0f) bodyRenderer.SetPropertyBlock(null);
    }

    public void TakeDamage(float amount)
    {
        if (dying || IsDead) return;

        Hp -= amount;
        flashTimer = flashDuration;

        Fx.Damage(transform.position + Vector3.up * 1.2f, amount, new Color(1f, 0.72f, 0.35f));

        if (Hp <= 0f)
        {
            Hp = 0f;
            Collapse();
        }
    }

    void Collapse()
    {
        if (dying) return;

        dying = true;

        // 立刻把封住的格子全部让出来，让勇者能马上重新算路
        if (GridMap.I != null)
        {
            if (blockedCells != null && blockedCells.Count > 0)
            {
                for (int i = 0; i < blockedCells.Count; i++)
                {
                    Vector2Int cell = blockedCells[i];

                    bool covered = false;
                    for (int j = 0; j < All.Count; j++)
                    {
                        Wall other = All[j];
                        if (other == null || other == this || other.IsDead) continue;
                        if (other.blockedCells != null && other.blockedCells.Contains(cell)) { covered = true; break; }
                    }

                    if (!covered) GridMap.I.RestoreCorridorBlocking(cell.x, cell.y);
                }
            }
            else
            {
                GridMap.I.RestoreCorridorBlocking(CellX, CellZ);
            }
        }

        Fx.Play(SfxId.MinionDie);
        StartCoroutine(CollapseRoutine());
    }

    IEnumerator CollapseRoutine()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        Vector3 startScale = transform.localScale;
        float t = 0f;

        while (t < collapseDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, collapseDuration));

            transform.localScale = new Vector3(startScale.x, startScale.y * (1f - k * 0.9f), startScale.z);
            yield return null;
        }

        Destroy(gameObject);
    }
}
