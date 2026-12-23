using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 表现层自动修缮：进游戏时自动把画面从"占位灰度图"收拾成"有美术方向的极简风"。
///
/// 做四件事（全部纯代码，不需要美术资源）：
///   1. 打开阴影并调好参数 ，解决"物体像贴纸浮在地面上"
///   2. 给地面程序化生成网格贴图，并对齐放墙用的格子 ，把大片空白灰面变成"关卡图纸"
///   3. 加深路面并加两条亮边线 ，一眼看出"这是通道"
///   4. 屏幕四角压暗（VignetteOverlay），视觉重心回到中间
///
/// 用 BeforeSceneLoad 挂 SceneManager.sceneLoaded：启动时和每次场景重新加载后都会执行，
/// 这样按 R 重开、彩蛋结束回到开始画面再进游戏，地面/路面/城堡/生成区都会重新搭好。
/// </summary>
public static class VisualBootstrap
{
    const float GroundPlaneSize = 10f;   // Unity 内置 Plane 是 10×10

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Apply();
    }

    static void Apply()
    {
        EnsureSecondRoute();   // 旧场景没有第二条路时，运行时补上

        SetupQuality();
        SetupLights();

        // 生成区必须在 SetupGround 之前摆好：GridMap 在 SetupGround 里首次构建，
        // 网格范围要包含生成区，否则生成区格子会被判成地图外
        SetupSpawnZone();

        SetupCamera();
        SetupGround();
        SetupRoad();
        SetupCastle();
        SetupTitle();
        SetupVignette();
    }

    // ------------------------------------------------------------ 第二条路线（运行时兜底）

    static readonly Vector3[] SecondRoutePoints =
    {
        new Vector3(-18f, 0f, -10f),
        new Vector3( -8f, 0f, -10f),
        new Vector3(  8f, 0f, -10f),
        new Vector3(  8f, 0f,   4f),
        new Vector3( 14f, 0f,   4f),
        new Vector3( 14f, 0f,  10f),
    };

    static void EnsureSecondRoute()
    {
        PathRoute[] routes = Object.FindObjectsOfType<PathRoute>();
        if (routes.Length == 0) return;

        // 主路优先取名为 Path 的
        PathRoute main = null;
        for (int i = 0; i < routes.Length; i++)
            if (routes[i] != null && routes[i].name == "Path") { main = routes[i]; break; }
        if (main == null) main = routes[0];

        PathRoute route2 = null;
        for (int i = 0; i < routes.Length; i++)
            if (routes[i] != null && routes[i] != main) { route2 = routes[i]; break; }

        if (route2 == null)
        {
            GameObject pathGo = new GameObject("Path2Runtime");
            route2 = pathGo.AddComponent<PathRoute>();
        }

        // 路线点永远按最新坐标重建，旧场景里的点会被刷新
        for (int i = route2.transform.childCount - 1; i >= 0; i--)
        {
            Transform old = route2.transform.GetChild(i);
            if (old != null) Object.Destroy(old.gameObject);
        }

        var list = new System.Collections.Generic.List<Transform>();
        for (int i = 0; i < SecondRoutePoints.Length; i++)
        {
            var p = new GameObject("Q" + i);
            p.transform.SetParent(route2.transform, false);
            p.transform.position = SecondRoutePoints[i];
            list.Add(p.transform);
        }
        route2.points = list;

        // 清掉所有旧的 Road2* 根物体（场景里可能残留多份，只删一份会留下一条没贴图的灰路）
        GameObject[] allObjs = Object.FindObjectsOfType<GameObject>();
        for (int i = 0; i < allObjs.Length; i++)
        {
            GameObject g = allObjs[i];
            if (g == null || g.transform.parent != null) continue;
            if (g.name == "Road2" || g.name.StartsWith("Road2_"))
            {
                g.name = g.name + "_dead";
                Object.Destroy(g);
            }
        }

        // 路面的材质先复制主路第一段的（贴图会在 SetupRoad 里统一刷上）
        Material mat = null;
        GameObject mainRoad = GameObject.Find("Road");
        if (mainRoad != null && mainRoad.transform.childCount > 0)
        {
            Renderer r0 = mainRoad.transform.GetChild(0).GetComponent<Renderer>();
            if (r0 != null) mat = r0.sharedMaterial;
        }
        if (mat == null) mat = MakeLitMaterial("Road2Runtime", new Color(0.16f, 0.14f, 0.12f));

        GameObject roadGo = new GameObject("Road2");

        for (int i = 0; i < SecondRoutePoints.Length - 1; i++)
        {
            Vector3 a = SecondRoutePoints[i];
            Vector3 b = SecondRoutePoints[i + 1];
            Vector3 mid = (a + b) * 0.5f + Vector3.up * 0.012f;
            float len = Vector3.Distance(a, b);

            GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = "Road2_" + i;
            seg.transform.SetParent(roadGo.transform, false);
            seg.transform.position = mid;
            seg.transform.localScale = new Vector3(1.2f, 0.03f, len);
            seg.transform.rotation = Quaternion.LookRotation((b - a).normalized, Vector3.up);

            Collider c = seg.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);

            Renderer rr = seg.GetComponent<Renderer>();
            if (rr != null) rr.sharedMaterial = mat;
        }

        // 建好就立刻刷贴图 / 加宽 / 加路缘，不依赖后续按名字查找
        ProcessRoad(roadGo);
    }

    // ------------------------------------------------------------ 阴影

    static void SetupQuality()
    {
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowProjection = ShadowProjection.StableFit;
        QualitySettings.shadowCascades = 4;
        QualitySettings.shadowDistance = 70f;

        // 动漫风场景更亮一点，草地才不发闷
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.31f, 0.35f);
    }

    static void SetupLights()
    {
        Light[] lights = Object.FindObjectsOfType<Light>();
        for (int i = 0; i < lights.Length; i++)
        {
            Light l = lights[i];
            if (l == null || l.type != LightType.Directional) continue;

            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.88f;
            l.shadowBias = 0.03f;
            l.shadowNormalBias = 0.35f;
            l.intensity = 1.25f;
            l.color = new Color(1f, 0.97f, 0.92f);

            // 正交俯视 + 高角度太阳 = 影子几乎藏在物体正下方，等于看不见。
            // 把太阳压低到 32°，影子就会明显甩出去，物体才"立"得住。
            l.transform.rotation = Quaternion.Euler(32f, -40f, 0f);
        }
    }

    // ------------------------------------------------------------ 相机

    static void SetupCamera()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        cam.backgroundColor = new Color(0.37f, 0.56f, 0.32f);
        cam.clearFlags = CameraClearFlags.SolidColor;

        CameraFit fit = FindOne<CameraFit>();
        if (fit == null) return;

        // 收紧取景：主体占比从约 30% 拉到 60%
        fit.padding = 0.98f;
        fit.Fit();
    }

    // ------------------------------------------------------------ 地面网格

    static void SetupGround()
    {
        GameObject ground = GameObject.Find("Ground");
        if (ground == null) return;

        // 旧场景的地面只有 50×50，镜头放大后四边会露黑，这里直接扩到 80×80
        if (ground.transform.lossyScale.x < 7f)
            ground.transform.localScale = new Vector3(8f, 1f, 8f);

        Renderer renderer = ground.GetComponent<Renderer>();
        if (renderer == null) return;

        Material mat = renderer.material;   // 取实例，不改动工程里的材质资产
        if (mat == null) return;

        Vector3 scale = ground.transform.lossyScale;
        float sizeX = Mathf.Abs(scale.x) * GroundPlaneSize;
        float sizeZ = Mathf.Abs(scale.z) * GroundPlaneSize;
        if (sizeX < 1f || sizeZ < 1f) return;

        // 格子尺寸尽量对齐"放墙用的格子"，这样墙看起来是"落在格子里"的
        float cell = 1.5f;
        float originX = -sizeX * 0.5f;
        float originZ = -sizeZ * 0.5f;

        PathRoute route = FindOne<PathRoute>();
        GridMap grid = route != null ? GridMap.Ensure(route) : GridMap.I;

        if (grid != null && grid.Ready && grid.cellSize > 0.01f)
        {
            cell = grid.cellSize;
            originX = grid.Origin.x;
            originZ = grid.Origin.z;
        }

        // 有动漫草地图就用它，没有才退回程序化网格
        Texture2D animeGround = Resources.Load<Texture2D>("Art/ground");
        if (animeGround != null)
        {
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", animeGround);
                mat.SetTextureScale("_MainTex", new Vector2(sizeX / 5f, sizeZ / 5f));
                mat.SetTextureOffset("_MainTex", Vector2.zero);
            }

            VisualUtil.SetColor(mat, Color.white);
            return;
        }

        float tilingX = sizeX / cell;
        float tilingZ = sizeZ / cell;

        Vector2 offset = new Vector2(
            -((originX + sizeX * 0.5f) / sizeX) * tilingX,
            -((originZ + sizeZ * 0.5f) / sizeZ) * tilingZ);

        if (mat.HasProperty("_MainTex"))
        {
            mat.SetTexture("_MainTex", BuildGridTexture());
            mat.SetTextureScale("_MainTex", new Vector2(tilingX, tilingZ));
            mat.SetTextureOffset("_MainTex", offset);
        }

        VisualUtil.SetColor(mat, new Color(0.24f, 0.26f, 0.31f));
    }

    /// <summary>生成一张 128×128 的格线贴图：浅底 + 一格一条细线。</summary>
    static Texture2D BuildGridTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            name = "ProceduralGrid"
        };

        var pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool line = x < 2 || y < 2;

                // 轻微噪点，避免大面积死平
                // 地面反照率低，贴图的明暗差必须拉大，否则线会被"压没"
                int n = (x * 73 + y * 151) & 7;
                byte v = (byte)(line ? 118 : 232 - n * 2);

                pixels[y * size + x] = new Color32(v, v, (byte)Mathf.Min(255, v + 4), 255);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------ 路面

    static void SetupRoad()
    {
        ProcessRoad(GameObject.Find("Road"));
    }

    static void ProcessRoad(GameObject road)
    {
        if (road == null) return;

        Color roadColor = new Color(0.16f, 0.14f, 0.12f);
        Color edgeColor = new Color(0.60f, 0.54f, 0.40f);

        Material edgeMat = null;

        for (int i = 0; i < road.transform.childCount; i++)
        {
            Transform seg = road.transform.GetChild(i);
            if (seg == null) continue;

            // 路面加宽到 2.2 米：寻路的最优车道是格子中心，最宽会偏离中心线 ±0.75 米，
            // 路比这个窄就会出现"勇者走在路外面"的观感。
            seg.localScale = new Vector3(2.2f, seg.localScale.y, seg.localScale.z);

            Renderer renderer = seg.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material m = renderer.material;

                Texture2D roadTex = Resources.Load<Texture2D>("Art/road");
                if (roadTex != null)
                {
                    if (m.HasProperty("_MainTex"))
                    {
                        m.SetTexture("_MainTex", roadTex);
                        m.SetTextureScale("_MainTex",
                            new Vector2(Mathf.Max(1f, Mathf.Abs(seg.lossyScale.x) / 2.2f),
                                        Mathf.Max(1f, Mathf.Abs(seg.lossyScale.z) / 2.2f)));
                    }
                    VisualUtil.SetColor(m, Color.white);
                }
                else
                {
                    VisualUtil.SetColor(m, roadColor);
                }
            }

            if (edgeMat == null) edgeMat = MakeLitMaterial("RoadEdgeRuntime", edgeColor);

            float halfWidth = Mathf.Abs(seg.lossyScale.x) * 0.5f - 0.04f;
            float length = Mathf.Abs(seg.lossyScale.z);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = seg.position + seg.right * (side * halfWidth);
                p.y = 0.022f;

                GameObject edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                edge.name = "RoadEdge";
                edge.transform.position = p;
                edge.transform.rotation = seg.rotation;
                edge.transform.localScale = new Vector3(0.05f, 0.03f, length);

                Collider col = edge.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);

                Renderer er = edge.GetComponent<Renderer>();
                if (er != null && edgeMat != null) er.sharedMaterial = edgeMat;
            }
        }

        AddRoadCorners(road);
    }

    /// <summary>每两段路的连接处补一块 2.2x2.2 的转角方块，把直角缺的那块填满。</summary>
    static void AddRoadCorners(GameObject road)
    {
        int n = road.transform.childCount;
        if (n < 2) return;

        Color roadColor = new Color(0.16f, 0.14f, 0.12f);
        Texture2D roadTex = Resources.Load<Texture2D>("Art/road");

        for (int i = 1; i < n; i++)
        {
            Transform prev = road.transform.GetChild(i - 1);
            Transform cur = road.transform.GetChild(i);
            if (prev == null || cur == null) continue;

            // 只处理拐角（两段不平行）
            float dot = Mathf.Abs(Vector3.Dot(prev.forward.normalized, cur.forward.normalized));
            if (dot > 0.5f) continue;

            Vector3 prevEnd = prev.position + prev.forward * (Mathf.Abs(prev.lossyScale.z) * 0.5f);
            Vector3 curStart = cur.position - cur.forward * (Mathf.Abs(cur.lossyScale.z) * 0.5f);
            Vector3 corner = (prevEnd + curStart) * 0.5f;
            corner.y = prev.position.y + 0.001f;

            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = "RoadCorner";
            c.transform.SetParent(road.transform, true);
            c.transform.position = corner;
            c.transform.rotation = Quaternion.identity;
            c.transform.localScale = new Vector3(2.2f, 0.03f, 2.2f);

            Collider cc = c.GetComponent<Collider>();
            if (cc != null) Object.Destroy(cc);

            Renderer pr = prev.GetComponent<Renderer>();
            Renderer cr = c.GetComponent<Renderer>();
            if (cr != null)
            {
                Material cm = (pr != null) ? new Material(pr.sharedMaterial) : MakeLitMaterial("RoadCornerRuntime", roadColor);

                if (roadTex != null && cm != null && cm.HasProperty("_MainTex"))
                {
                    cm.SetTexture("_MainTex", roadTex);
                    cm.SetTextureScale("_MainTex", Vector2.one);
                    VisualUtil.SetColor(cm, Color.white);
                }
                else if (cm != null)
                {
                    VisualUtil.SetColor(cm, roadColor);
                }

                cr.sharedMaterial = cm;
            }
        }
    }

    static Material MakeLitMaterial(string name, Color color)
    {
        Shader shader = VisualUtil.LitShader();
        if (shader == null) return null;

        var mat = new Material(shader) { name = name };
        VisualUtil.SetColor(mat, color);

        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.05f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);

        return mat;
    }

    // ------------------------------------------------------------ 生成区

    static void SetupSpawnZone()
    {
        GameObject zone = GameObject.Find("SpawnZone");
        if (zone == null) return;

        Renderer renderer = zone.GetComponent<Renderer>();
        if (renderer == null) return;

        const int cols = 3;
        const int rows = 10;
        const float step = 2.6f;                 // 每格间距：给 2.6 米高的怪兽留空间
        Vector2 want = new Vector2(21.8f, 1.5f); // 巢穴右下方，互不遮挡

        Vector3 pos = zone.transform.position;
        Vector3 sc = zone.transform.lossyScale;

        zone.transform.position = new Vector3(want.x, pos.y, want.y);
        zone.transform.localScale = new Vector3(cols * step, sc.y, rows * step);

        MonsterZone mz = zone.GetComponent<MonsterZone>();
        if (mz != null)
        {
            mz.center = want;
            mz.size = new Vector2(cols * step, rows * step);
            mz.cols = cols;
            mz.rows = rows;
        }

        // 底板改成暗色，格子之间的空隙就是露出来的这一层
        Material mat = renderer.material;
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null);
        VisualUtil.SetColor(mat, new Color(0.20f, 0.15f, 0.10f));

        BuildSpawnCells(zone.transform.position, cols, rows, step, step);
    }

    /// <summary>每个小格子做一个小木板，四周留出空隙。</summary>
    static void BuildSpawnCells(Vector3 center, int cols, int rows, float stepX, float stepZ)
    {
        Texture2D tex = Resources.Load<Texture2D>("Art/zone");
        Material mat = MakeZoneMaterial(tex);

        GameObject root = new GameObject("SpawnCells");
        float pad = Mathf.Min(stepX, stepZ) * 0.62f;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                float x = center.x - cols * stepX * 0.5f + stepX * (c + 0.5f);
                float z = center.z - rows * stepZ * 0.5f + stepZ * (r + 0.5f);

                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Cell_" + c + "_" + r;
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(x, center.y + 0.035f, z);
                go.transform.localScale = new Vector3(pad, 0.06f, pad);

                Collider col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);

                Renderer rr = go.GetComponent<Renderer>();
                if (rr != null && mat != null) rr.sharedMaterial = mat;
            }
        }
    }

    static Material MakeZoneMaterial(Texture2D tex)
    {
        Shader shader = VisualUtil.LitShader();
        if (shader == null) return null;

        var mat = new Material(shader) { name = "SpawnCellRuntime" };
        VisualUtil.SetColor(mat, Color.white);

        if (tex != null && mat.HasProperty("_MainTex"))
        {
            mat.SetTexture("_MainTex", tex);
            mat.SetTextureScale("_MainTex", Vector2.one);
            mat.SetTextureOffset("_MainTex", Vector2.zero);
        }

        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.05f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);

        return mat;
    }

    /// <summary>在生成区上画格子线，网格和放怪用的格子一致。</summary>
    static void DrawZoneGrid(Transform zoneT)
    {
        PathRoute route = FindOne<PathRoute>();
        GridMap grid = route != null ? GridMap.Ensure(route) : GridMap.I;
        if (grid == null || !grid.Ready) return;

        float cell = grid.cellSize;
        Vector3 c = zoneT.position;
        Vector3 s = zoneT.lossyScale;

        float x0 = c.x - s.x * 0.5f;
        float x1 = c.x + s.x * 0.5f;
        float z0 = c.z - s.z * 0.5f;
        float z1 = c.z + s.z * 0.5f;
        float y = c.y + 0.05f;

        GameObject root = new GameObject("SpawnZoneGrid");
        root.transform.SetParent(zoneT, true);

        Material mat = VisualUtil.LineMaterial();
        Color col = new Color(0.22f, 0.15f, 0.08f, 0.55f);

        int k0 = Mathf.CeilToInt((x0 - grid.Origin.x) / cell);
        int k1 = Mathf.FloorToInt((x1 - grid.Origin.x) / cell);
        for (int k = k0; k <= k1; k++)
        {
            float x = grid.Origin.x + k * cell;
            AddGridLine(root.transform, mat, new Vector3(x, y, z0), new Vector3(x, y, z1), col);
        }

        int j0 = Mathf.CeilToInt((z0 - grid.Origin.z) / cell);
        int j1 = Mathf.FloorToInt((z1 - grid.Origin.z) / cell);
        for (int j = j0; j <= j1; j++)
        {
            float z = grid.Origin.z + j * cell;
            AddGridLine(root.transform, mat, new Vector3(x0, y, z), new Vector3(x1, y, z), col);
        }
    }

    static void AddGridLine(Transform parent, Material mat, Vector3 a, Vector3 b, Color col)
    {
        var go = new GameObject("GridLine");
        go.transform.SetParent(parent, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
        lr.startWidth = 0.05f;
        lr.endWidth = 0.05f;
        lr.material = mat;
        lr.startColor = col;
        lr.endColor = col;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
    }

    // ------------------------------------------------------------ 勇士出生点城堡

    static void SetupCastle()
    {
        // 两条路共用同一个城堡，只放一座
        PathRoute[] routes = Object.FindObjectsOfType<PathRoute>();

        for (int r = 0; r < routes.Length; r++)
        {
            PathRoute route = routes[r];
            if (route == null || route.Count == 0) continue;

            Vector3 p0 = route.GetPoint(0);
            Vector3 dir = Vector3.forward;

            if (route.Count > 1)
            {
                dir = route.GetPoint(1) - p0;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                dir.Normalize();
            }

            // 两条路的起点重合时，只建一座城堡
            Vector3 castlePos = p0 - dir * 2.4f;
            if (FindCastleNear(castlePos, 4f)) break;

            GameObject castle = new GameObject("HeroCastle");
            castle.transform.position = castlePos;

            if (!SpriteArt.TryAttach(castle.transform, "castle", 2.0f, 4.4f))
                Object.Destroy(castle);

            break;
        }
    }

    static bool FindCastleNear(Vector3 pos, float radius)
    {
        GameObject old = GameObject.Find("HeroCastle");
        if (old == null) return false;
        return (old.transform.position - pos).sqrMagnitude < radius * radius;
    }

    // ------------------------------------------------------------ 开始画面

    static void SetupTitle()
    {
        GameManager gm = FindOne<GameManager>();
        if (gm == null) return;

        if (gm.GetComponent<TitleScreen>() == null)
            gm.gameObject.AddComponent<TitleScreen>();
    }

    // ------------------------------------------------------------ 暗角

    static void SetupVignette()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        if (cam.GetComponent<VignetteOverlay>() == null)
            cam.gameObject.AddComponent<VignetteOverlay>();
    }

    static T FindOne<T>() where T : Object
    {
#if UNITY_2023_1_OR_NEWER
        return Object.FindFirstObjectByType<T>();
#else
        return Object.FindObjectOfType<T>();
#endif
    }
}
