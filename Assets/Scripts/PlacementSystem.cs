using UnityEngine;

/// <summary>
/// 放置系统：按 1 小怪、2 陷阱、3 墙，左键点地面放置，右键点墙拆除。
/// 带贴地预览圈（蓝色可放 / 红色钱不够），Esc 取消当前选择。
/// </summary>
public class PlacementSystem : MonoBehaviour
{
    public static PlacementSystem I;

    [Header("预制体")]
    public GameObject minionPrefab;
    public GameObject trapPrefab;

    [Header("引用")]
    [Tooltip("留空会自动在场景里找")] public PathRoute route;

    [Header("价格")]
    public float minionCost = 15f;
    public float trapCost = 10f;
    public float wallCost = 12f;
    [Tooltip("拆墙退还的魔力")] public float wallRefund = 6f;

    [Header("放置")]
    [Tooltip("能点击的地面层，通常只勾 Ground")] public LayerMask groundMask = ~0;
    public float maxRayDistance = 300f;
    [Tooltip("小怪/陷阱的网格吸附，0 = 不吸附")] public float gridSize = 1f;
    [Tooltip("小怪预制体的半高，用来贴地")] public float minionGroundOffset = 0.7f;
    [Tooltip("陷阱预制体的贴地高度")] public float trapGroundOffset = 0.02f;

    [Header("墙体外观")]
    public float wallHeight = 1.6f;
    public Color wallColor = new Color(0.55f, 0.45f, 0.35f);
    [Tooltip("墙的耐久：勇者要砸几下才塌。越高压制力越强")]
    public float wallHp = 45f;

    /// <summary>-1 = 不放置，0 = 怪兽，1 = 陷阱，2 = 墙（开局不选中，要按 1 才会放怪）</summary>
    public int Selected { get; private set; } = -1;

    public string Message { get; private set; }
    float messageTime;

    public bool HasMessage => Message != null && Time.time - messageTime < 1.8f;

    LineRenderer ring;
    float minionRange = 4f;

    Minion inspectTarget;
    LineRenderer inspectRing;
    static Material wallMaterial;

    void Awake()
    {
        I = this;
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    void Start()
    {
        if (minionPrefab != null)
        {
            Minion m = minionPrefab.GetComponentInChildren<Minion>();
            if (m != null) minionRange = m.range;
        }

        if (route == null)
        {
#if UNITY_2023_1_OR_NEWER
            route = Object.FindFirstObjectByType<PathRoute>();
#else
            route = Object.FindObjectOfType<PathRoute>();
#endif
        }

        if (route != null) GridMap.Ensure(route);
    }

    void Update()
    {
        if (InputCompat.GetKeyDown(KeyCode.Alpha1))
        {
            Selected = -1;
            TrySpawnMonsterAuto();
        }

        if (InputCompat.GetKeyDown(KeyCode.Alpha4)) TryUsePoison();

        UpdateInspectRing();
        if (InputCompat.GetKeyDown(KeyCode.Alpha2)) Selected = 1;
        if (InputCompat.GetKeyDown(KeyCode.Alpha3)) Selected = 2;
        if (InputCompat.GetKeyDown(KeyCode.Escape)) Selected = -1;

        if (!GameManager.Ok) return;

        if (InputCompat.GetMouseButtonDown(1))
        {
            TryRemoveWall();
            return;
        }

        bool hasGround = TryGetGround(out Vector3 point);
        UpdateRing(hasGround ? point : (Vector3?)null);

        // 拖动怪兽
        if (dragging != null)
        {
            if (InputCompat.GetMouseButton(0))
            {
                if (hasGround)
                {
                    Vector3 p = point;
                    p.y = 0.6f;
                    dragging.transform.position = p;
                }
            }
            else
            {
                DropDragging(hasGround ? point : dragging.transform.position);
            }
            return;
        }

        // 左键点到一只怪兽 → 选中（显示攻击范围）并开始拖动
        if (InputCompat.GetMouseButtonDown(0))
        {
            Minion under = FindMinionUnderMouse();
            if (under != null)
            {
                inspectTarget = under;
                BeginDrag(under);
                return;
            }

            inspectTarget = null;
        }

        if (Selected < 0) return;
        if (!InputCompat.GetMouseButtonDown(0)) return;
        if (!hasGround) return;

        TryPlace(point);
    }

    bool TryGetGround(out Vector3 point)
    {
        point = Vector3.zero;

        Camera cam = Camera.main;
        if (cam == null) return false;
        if (!InputCompat.MouseInsideScreen) return false;

        Vector2 mouse = InputCompat.MousePosition;
        Ray ray = cam.ScreenPointToRay(new Vector3(mouse.x, mouse.y, 0f));

        if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, groundMask, QueryTriggerInteraction.Ignore))
            return false;

        point = hit.point;
        return true;
    }

    void TryPlace(Vector3 point)
    {
        if (Selected == 0)
        {
            TryPlaceMonster();
            return;
        }

        if (Selected == 2)
        {
            TryPlaceWall(point);
            return;
        }

        // 陷阱
        if (trapPrefab == null)
        {
            Say("没有配置预制体，请跑一次 工具 → 反向塔防 → 一键搭建场景");
            return;
        }

        if (ManaSystem.I == null)
        {
            Say("场景里缺少 ManaSystem");
            return;
        }

        if (!ManaSystem.I.TrySpend(trapCost))
        {
            Say("魔力不足，需要 " + trapCost.ToString("F0"));
            return;
        }

        Vector3 pos = Snap(point);
        pos.y = trapGroundOffset;
        Instantiate(trapPrefab, pos, Quaternion.identity);

        Fx.Play(SfxId.Place);
        Say("放下陷阱  -" + trapCost.ToString("F0"));
    }

    /// <summary>按 4 用剧毒药水：在鼠标所指位置放一片毒雾。</summary>
    void TryUsePoison()
    {
        if (GameManager.I != null && GameManager.I.State != "playing") return;

        ShopSystem shop = ShopSystem.I;
        if (shop == null) return;
        if (shop.IsOpen) return;

        if (shop.PoisonCharges <= 0)
        {
            Say("没有剧毒药水了，去商店买");
            return;
        }

        if (!TryGetGround(out Vector3 point))
        {
            Say("把鼠标指到地面上再用");
            return;
        }

        if (!shop.UsePoison()) return;

        var go = new GameObject("PoisonCloud");
        go.transform.position = new Vector3(point.x, 0.06f, point.z);

        var cloud = go.AddComponent<PoisonCloud>();
        cloud.radius = 4f;
        cloud.duration = 15f;

        SpriteArt.TryAttach(go.transform, "poison", 0.04f, cloud.radius * 2f, true);

        Fx.Play(SfxId.Place);
        Say("剧毒药水：范围内每秒 -5% 生命");
    }

    /// <summary>按 1 直接生成：在生成区里从上到下、从左到右找一个空格子，一格一只。</summary>
    void TrySpawnMonsterAuto()
    {
        if (minionPrefab == null) { Say("没有配置怪兽预制体"); return; }
        if (ManaSystem.I == null) { Say("场景里缺少 ManaSystem"); return; }

        GridMap grid = route != null ? GridMap.Ensure(route) : GridMap.I;
        if (grid == null || !grid.Ready) { Say("网格还没准备好（缺 PathRoute）"); return; }

        MonsterZone zone = MonsterZone.I;
        Vector2 zc = zone != null ? zone.center : new Vector2(21.8f, 1.5f);
        Vector2 zs = zone != null ? zone.size : new Vector2(13f, 26f);
        int cols = zone != null ? Mathf.Max(1, zone.cols) : 5;
        int rows = zone != null ? Mathf.Max(1, zone.rows) : 10;

        float stepX = zs.x / cols;
        float stepZ = zs.y / rows;

        // 从上到下、从左到右
        for (int r = rows - 1; r >= 0; r--)
        {
            for (int c = 0; c < cols; c++)
            {
                Vector3 p = new Vector3(zc.x - zs.x * 0.5f + stepX * (c + 0.5f), 0f,
                                        zc.y - zs.y * 0.5f + stepZ * (r + 0.5f));

                if (!grid.WorldToCell(p, out int cx, out int cz)) continue;
                if (!MonsterGrid.IsFree(cx, cz)) continue;

                if (!ManaSystem.I.TrySpend(minionCost))
                {
                    Say("魔力不足，需要 " + minionCost.ToString("F0"));
                    return;
                }

                MonsterKind kind = (MonsterKind)Random.Range(0, 5);
                int lvl = Nest.I != null ? Nest.I.Level : 1;
                Vector3 center = new Vector3(p.x, 0f, p.z);

                GameObject go = Instantiate(minionPrefab, new Vector3(center.x, 0.05f, center.z), Quaternion.identity);
                go.SetActive(false);

                Minion m = go.GetComponent<Minion>();
                if (m == null) { Destroy(go); return; }

                m.Init(kind, lvl);
                m.cellX = cx;
                m.cellZ = cz;
                m.hasCell = true;
                MonsterGrid.TryReserve(cx, cz, m);

                go.SetActive(true);
                Fx.Play(SfxId.Place);
                Say("召唤 " + Balance.MonsterName(kind) + " Lv." + lvl + "  -" + minionCost.ToString("F0"));
                return;
            }
        }

        Say("生成区已经放满了");
    }

    /// <summary>怪兽放在巢穴旁的生成区里，格子随便哪一格都行，一格一只，兵种随机。</summary>
    void TryPlaceMonster()
    {
        if (minionPrefab == null)
        {
            Say("没有配置怪兽预制体");
            return;
        }

        if (ManaSystem.I == null)
        {
            Say("场景里缺少 ManaSystem");
            return;
        }

        if (!TryGetGround(out Vector3 point))
        {
            return;
        }

        MonsterZone zone = MonsterZone.I;
        if (zone != null && !zone.Contains(point))
        {
            Say("只有巢穴旁的生成区能放怪兽");
            return;
        }

        GridMap grid = route != null ? GridMap.Ensure(route) : GridMap.I;
        if (grid == null || !grid.Ready)
        {
            Say("网格还没准备好（缺 PathRoute）");
            return;
        }

        if (!grid.WorldToCell(point, out int cx, out int cz))
        {
            Say("这里放不了");
            return;
        }

        if (!MonsterGrid.IsFree(cx, cz))
        {
            Say("这个格子已经有怪兽了");
            return;
        }

        if (!ManaSystem.I.TrySpend(minionCost))
        {
            Say("魔力不足，需要 " + minionCost.ToString("F0"));
            return;
        }

        MonsterKind kind = (MonsterKind)Random.Range(0, 5);
        int lvl = Nest.I != null ? Nest.I.Level : 1;

        Vector3 center = grid.CellCenter(cx, cz);

        GameObject go = Instantiate(minionPrefab, new Vector3(center.x, 0.05f, center.z), Quaternion.identity);
        go.SetActive(false);

        Minion m = go.GetComponentInChildren<Minion>();
        if (m == null)
        {
            Destroy(go);
            return;
        }

        m.Init(kind, lvl);
        m.cellX = cx;
        m.cellZ = cz;
        m.hasCell = true;
        MonsterGrid.TryReserve(cx, cz, m);

        go.SetActive(true);

        Fx.Play(SfxId.Place);
        Say("召唤 " + Balance.MonsterName(kind) + " Lv." + lvl + "  -" + minionCost.ToString("F0"));
    }

    // ------------------------------------------------------------ 选中查看攻击范围

    void UpdateInspectRing()
    {
        if (inspectTarget == null || inspectTarget.IsDead)
        {
            inspectTarget = null;
            if (inspectRing != null) inspectRing.enabled = false;
            return;
        }

        if (inspectRing == null)
        {
            var go = new GameObject("InspectRing");
            inspectRing = go.AddComponent<LineRenderer>();
            inspectRing.useWorldSpace = true;
            inspectRing.loop = true;
            inspectRing.positionCount = 48;
            inspectRing.startWidth = 0.07f;
            inspectRing.endWidth = 0.07f;
            inspectRing.material = VisualUtil.LineMaterial();
            inspectRing.startColor = new Color(0.55f, 0.9f, 1f, 0.9f);
            inspectRing.endColor = new Color(0.55f, 0.9f, 1f, 0.9f);
            inspectRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            inspectRing.receiveShadows = false;
        }

        inspectRing.enabled = true;

        Vector3 c = inspectTarget.transform.position;
        float r = Mathf.Max(0.5f, inspectTarget.range);

        for (int i = 0; i < inspectRing.positionCount; i++)
        {
            float a = i * Mathf.PI * 2f / inspectRing.positionCount;
            inspectRing.SetPosition(i, new Vector3(c.x + Mathf.Cos(a) * r, 0.09f, c.z + Mathf.Sin(a) * r));
        }
    }

    // ------------------------------------------------------------ 拖动

    Minion dragging;
    Vector3 dragOriginPos;

    void BeginDrag(Minion m)
    {
        if (m == null) return;

        dragging = m;
        dragOriginPos = m.transform.position;

        if (m.hasCell)
        {
            MonsterGrid.Release(m.cellX, m.cellZ, m);
            m.hasCell = false;
        }
    }

    void DropDragging(Vector3 point)
    {
        Minion m = dragging;
        dragging = null;
        if (m == null) return;

        GridMap grid = route != null ? GridMap.Ensure(route) : GridMap.I;

        if (grid != null && grid.WorldToCell(point, out int cx, out int cz))
        {
            Vector3 center = grid.CellCenter(cx, cz);

            MonsterZone z = MonsterZone.I;
            if (z != null && z.cols > 0 && z.rows > 0 && z.Contains(point))
            {
                float sx = z.size.x / z.cols;
                float sz = z.size.y / z.rows;
                int pc = Mathf.Clamp(Mathf.FloorToInt((point.x - z.center.x + z.size.x * 0.5f) / sx), 0, z.cols - 1);
                int pr = Mathf.Clamp(Mathf.FloorToInt((point.z - z.center.y + z.size.y * 0.5f) / sz), 0, z.rows - 1);

                center = new Vector3(z.center.x - z.size.x * 0.5f + sx * (pc + 0.5f), 0f,
                                     z.center.y - z.size.y * 0.5f + sz * (pr + 0.5f));

                // 用木板中心所在的格子做占位
                if (!grid.WorldToCell(center, out cx, out cz)) { }
            }

            {
                Minion other = MonsterGrid.Get(cx, cz);

                // 拖到同兵种同级怪兽身上 → 手动合成
                if (other != null && other.CanMergeWith(m))
                {
                    other.Absorb(m);
                    Say("合成 " + Balance.MonsterName(other.kind) + "  Lv." + other.level);
                    return;
                }

                if (MonsterGrid.TryReserve(cx, cz, m))
                {
                    m.transform.position = new Vector3(center.x, 0.05f, center.z);
                    m.cellX = cx;
                    m.cellZ = cz;
                    m.hasCell = true;
                    Fx.Play(SfxId.Place);
                    return;
                }
            }
        }

        // 放不下：退回原格子
        if (grid != null && grid.WorldToCell(dragOriginPos, out int rx, out int rz) &&
            MonsterGrid.TryReserve(rx, rz, m))
        {
            Vector3 c = grid.CellCenter(rx, rz);
            m.transform.position = new Vector3(c.x, 0.05f, c.z);
            m.cellX = rx;
            m.cellZ = rz;
            m.hasCell = true;
        }

        Say("这个格子放不下");
    }

    Minion FindMinionUnderMouse()
    {
        Camera cam = Camera.main;
        if (cam == null || !InputCompat.MouseInsideScreen) return null;

        Vector2 mouse = InputCompat.MousePosition;
        Ray ray = cam.ScreenPointToRay(new Vector3(mouse.x, mouse.y, 0f));

        if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, ~0, QueryTriggerInteraction.Ignore))
            return null;

        return hit.collider.GetComponentInParent<Minion>();
    }

    // ------------------------------------------------------------ 墙

    void TryPlaceWall(Vector3 point)
    {
        if (ManaSystem.I == null)
        {
            Say("场景里缺少 ManaSystem");
            return;
        }

        GridMap grid = route != null ? GridMap.Ensure(route) : GridMap.I;
        if (grid == null || !grid.Ready)
        {
            Say("网格还没准备好（缺 PathRoute）");
            return;
        }

        if (!grid.WorldToCell(point, out int cx, out int cz))
        {
            Say("这里在地图通道外，放不了墙");
            return;
        }

        if (grid.IsReserved(cx, cz))
        {
            Say("巢穴和出生点是禁区，不能堵");
            return;
        }

        if (!grid.CanPlaceWall(cx, cz))
        {
            Say("这里不能放墙");
            return;
        }

        // 同一格不能放两堵墙；相邻的格子可以（墙可以连着放）
        for (int i = 0; i < Wall.All.Count; i++)
        {
            Wall w = Wall.All[i];
            if (w == null || w.IsDead) continue;
            if (w.CellX == cx && w.CellZ == cz)
            {
                Say("这个格子已经有墙了");
                return;
            }
        }

        if (!ManaSystem.I.TrySpend(wallCost))
        {
            Say("魔力不足，需要 " + wallCost.ToString("F0"));
            return;
        }

        SpawnWall(grid, cx, cz);
        Fx.Play(SfxId.Place);
        Say("筑墙  -" + wallCost.ToString("F0") + "   （右键可拆除）");
    }

    void SpawnWall(GridMap grid, int cx, int cz)
    {
        Vector3 center = grid.CellCenter(cx, cz);
        float cell = Mathf.Max(0.5f, grid.cellSize);

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Wall_" + cx + "_" + cz;
        go.SetActive(false);   // 先关掉，等参数设好再启用，Awake 才会拿到正确的血量
        go.transform.position = new Vector3(center.x, wallHeight * 0.5f, center.z);
        go.transform.localScale = new Vector3(cell * 0.94f, wallHeight, cell * 0.94f);

        Renderer rend = go.GetComponent<Renderer>();
        if (rend != null && WallMaterial() != null) rend.sharedMaterial = WallMaterial();

        var wall = go.AddComponent<Wall>();
        wall.maxHp = wallHp;
        wall.CellX = cx;
        wall.CellZ = cz;

        go.SetActive(true);

        // 封死整条路：本格 + 周围一圈（横跨走廊，避免勇者从旁边的草格子绕过去）
        wall.blockedCells.Clear();
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                int nx = cx + dx;
                int nz = cz + dz;
                if (nx < 0 || nz < 0 || nx >= grid.Width || nz >= grid.Height) continue;
                grid.SetBlocked(nx, nz, true);
                wall.blockedCells.Add(new Vector2Int(nx, nz));
            }
        }
    }

    void TryRemoveWall()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector2 mouse = InputCompat.MousePosition;
        Ray ray = cam.ScreenPointToRay(new Vector3(mouse.x, mouse.y, 0f));

        if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, ~0, QueryTriggerInteraction.Ignore))
            return;

        Wall wall = hit.collider.GetComponentInParent<Wall>();
        if (wall == null) return;

        if (GridMap.I != null)
        {
            if (wall.blockedCells != null && wall.blockedCells.Count > 0)
            {
                for (int i = 0; i < wall.blockedCells.Count; i++)
                {
                    Vector2Int cell = wall.blockedCells[i];

                    bool covered = false;
                    for (int j = 0; j < Wall.All.Count; j++)
                    {
                        Wall other = Wall.All[j];
                        if (other == null || other == wall || other == null) continue;
                        if (other.blockedCells != null && other.blockedCells.Contains(cell)) { covered = true; break; }
                    }

                    if (!covered) GridMap.I.RestoreCorridorBlocking(cell.x, cell.y);
                }
            }
            else
            {
                GridMap.I.RestoreCorridorBlocking(wall.CellX, wall.CellZ);
            }
        }
        if (ManaSystem.I != null) ManaSystem.I.Add(wallRefund);

        Destroy(wall.gameObject);

        Fx.Play(SfxId.Place);
        Say("拆除墙体  +" + wallRefund.ToString("F0"));
    }

    static Material WallMaterial()
    {
        if (wallMaterial != null) return wallMaterial;

        Shader shader = VisualUtil.LitShader();
        if (shader == null) return null;

        wallMaterial = new Material(shader) { name = "RuntimeWallMat" };

        Texture2D brick = Resources.Load<Texture2D>("Art/wall");
        if (brick != null && wallMaterial.HasProperty("_MainTex"))
        {
            wallMaterial.SetTexture("_MainTex", brick);
            wallMaterial.SetTextureScale("_MainTex", new Vector2(1.5f, 1.5f));
            VisualUtil.SetColor(wallMaterial, Color.white);
        }
        else
        {
            VisualUtil.SetColor(wallMaterial, new Color(0.55f, 0.45f, 0.35f));
        }

        return wallMaterial;
    }

    // ------------------------------------------------------------ 预览圈

    Vector3 Snap(Vector3 p)
    {
        if (gridSize <= 0f) return p;
        p.x = Mathf.Round(p.x / gridSize) * gridSize;
        p.z = Mathf.Round(p.z / gridSize) * gridSize;
        return p;
    }

    Vector3 SnapToCell(Vector3 p)
    {
        GridMap grid = GridMap.I;
        if (grid == null || !grid.Ready) return p;
        if (!grid.WorldToCell(p, out int cx, out int cz)) return p;

        Vector3 center = grid.CellCenter(cx, cz);
        return new Vector3(center.x, 0f, center.z);
    }

    void UpdateRing(Vector3? groundPoint)
    {
        if (ring == null) ring = CreateRing();
        if (ring == null) return;

        if (groundPoint == null || Selected < 0 || !GameManager.Ok || ManaSystem.I == null)
        {
            ring.enabled = false;
            return;
        }

        bool isWall = Selected == 2;
        bool isMinion = Selected == 0;

        float cost = isWall ? wallCost : (isMinion ? minionCost : trapCost);
        float radius = isWall ? 0.75f : (isMinion ? minionRange : 0.7f);

        Vector3 p = isWall ? SnapToCell(groundPoint.Value) : Snap(groundPoint.Value);
        p.y = 0.04f;

        ring.transform.position = p;
        ring.enabled = true;

        Color c = ManaSystem.I.CanAfford(cost)
            ? new Color(0.3f, 0.85f, 1f, 0.9f)
            : new Color(1f, 0.35f, 0.3f, 0.9f);

        if (isWall && GridMap.I != null)
        {
            GridMap.I.WorldToCell(p, out int cx, out int cz);
            if (!GridMap.I.CanPlaceWall(cx, cz)) c = new Color(1f, 0.35f, 0.3f, 0.9f);
        }

        ring.startColor = c;
        ring.endColor = c;

        const int segments = 48;
        ring.positionCount = segments;
        ring.loop = true;

        for (int i = 0; i < segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
    }

    LineRenderer CreateRing()
    {
        var go = new GameObject("PlacementRing");
        go.transform.SetParent(transform, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.startWidth = 0.06f;
        lr.endWidth = 0.06f;
        lr.material = VisualUtil.LineMaterial();
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.enabled = false;
        return lr;
    }

    void Say(string msg)
    {
        Message = msg;
        messageTime = Time.time;
    }
}
