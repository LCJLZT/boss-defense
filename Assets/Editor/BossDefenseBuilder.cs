using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 一键搭建 Demo 场景（编辑器脚本，不会进包）。
/// 菜单：Tools → 反向塔防 → ① 一键搭建场景
///
/// 它会自动完成 README 里"第二节 搭场景"的全部手工作业：
/// 建层、建材质、建三个预制体、摆路线与路面、放巢穴、挂管理器并接线、配相机与灯光、存场景。
/// 可以重复执行（会把旧场景和预制体重建一遍）。
/// </summary>
public static class BossDefenseBuilder
{
    const string PrefabDir = "Assets/Prefabs";
    const string MaterialDir = "Assets/Materials";
    const string SceneDir = "Assets/Scenes";
    const string ScenePath = "Assets/Scenes/BossDefense.unity";

    // 路线点（和 README 一致，但地面放大到 50×50，避免出生点跑到场外）
    static readonly Vector3[] RoutePoints =
    {
        new Vector3(-18f, 0f, -10f),
        new Vector3( -8f, 0f, -10f),
        new Vector3( -8f, 0f,   2f),
        new Vector3(  2f, 0f,   2f),
        new Vector3(  2f, 0f,  10f),
        new Vector3( 14f, 0f,  10f),
    };

    // 第二条路线：和主路同一个城堡出发，往下绕到巢穴下侧进门
    static readonly Vector3[] RoutePoints2 =
    {
        new Vector3(-18f, 0f, -10f),
        new Vector3( -8f, 0f, -10f),
        new Vector3( -8f, 0f, -18f),
        new Vector3(  8f, 0f, -18f),
        new Vector3(  8f, 0f,   4f),
        new Vector3( 14f, 0f,   4f),
        new Vector3( 14f, 0f,  10f),
    };

    // ---------------------------------------------------------------- 菜单

    [MenuItem("Tools/反向塔防/① 一键搭建场景（推荐）", false, 1)]
    public static void BuildScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        EnsureFolder(SceneDir);
        EnsureFolder(PrefabDir);
        EnsureFolder(MaterialDir);

        int groundLayer = EnsureLayer("Ground");
        if (groundLayer <= 0)
            Debug.LogWarning("[反向塔防] Ground 层没建成功，地面会留在 Default 层，放置射线仍可用但不够干净。可在 Edit → Project Settings → Tags and Layers 手动加一个 Ground 层。");

        // 全新空场景
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        SetupLighting();

        // ---------------- 材质
        Material groundMat = MakeMaterial("Ground", new Color(0.17f, 0.19f, 0.24f));
        Material roadMat = MakeMaterial("Road", new Color(0.30f, 0.27f, 0.23f));
        Material heroMat = MakeMaterial("Hero", new Color(0.90f, 0.32f, 0.28f));
        Material minionMat = MakeMaterial("Minion", new Color(0.30f, 0.62f, 0.98f));
        Material trapMat = MakeMaterial("Trap", new Color(0.99f, 0.83f, 0.25f));
        Material nestMat = MakeMaterial("Nest", new Color(0.66f, 0.32f, 0.90f));

        // ---------------- 预制体
        GameObject heroPrefab = BuildHeroPrefab(heroMat);
        GameObject minionPrefab = BuildMinionPrefab(minionMat);
        GameObject trapPrefab = BuildTrapPrefab(trapMat);

        // ---------------- 地面
        GameObject ground = CreatePrimitive("Ground", PrimitiveType.Plane, Vector3.zero,
                                           new Vector3(8f, 1f, 8f), groundMat, null);
        if (groundLayer > 0) ground.layer = groundLayer;

        // ---------------- 路线
        GameObject pathGo = new GameObject("Path");
        PathRoute route = pathGo.AddComponent<PathRoute>();

        var points = new List<Transform>();
        for (int i = 0; i < RoutePoints.Length; i++)
        {
            var p = new GameObject("P" + i);
            p.transform.SetParent(pathGo.transform, false);
            p.transform.position = RoutePoints[i];
            points.Add(p.transform);
        }
        route.points = points;

        // ---------------- 第二条路线
        GameObject path2Go = new GameObject("Path2");
        PathRoute route2 = path2Go.AddComponent<PathRoute>();

        var points2 = new List<Transform>();
        for (int i = 0; i < RoutePoints2.Length; i++)
        {
            var p = new GameObject("Q" + i);
            p.transform.SetParent(path2Go.transform, false);
            p.transform.position = RoutePoints2[i];
            points2.Add(p.transform);
        }
        route2.points = points2;

        BuildRoad(roadMat, RoutePoints, "Road");
        BuildRoad(roadMat, RoutePoints2, "Road2");

        // ---------------- 生成区（巢穴旁边）
        BuildSpawnZone();

        // ---------------- 巢穴
        Vector3 nestPos = RoutePoints[RoutePoints.Length - 1] + Vector3.up * 1f;
        GameObject nestGo = CreatePrimitive("Nest", PrimitiveType.Cube, nestPos,
                                            new Vector3(2f, 2f, 2f), nestMat, null);
        Nest nest = nestGo.AddComponent<Nest>();
        nest.maxHp = 100f;
        nest.visual = nestGo.transform;

        // ---------------- 管理器
        GameObject game = new GameObject("Game");

        var mana = game.AddComponent<ManaSystem>();
        mana.startMana = 100f;
        mana.regenPerSecond = 3f;
        mana.maxMana = 400f;

        game.AddComponent<ShopSystem>();

        var waves = game.AddComponent<WaveManager>();
        waves.enemyPrefab = heroPrefab;
        waves.route = route;
        waves.route2 = route2;
        waves.nest = nest;

        var place = game.AddComponent<PlacementSystem>();
        place.minionPrefab = minionPrefab;
        place.trapPrefab = trapPrefab;
        place.groundMask = 1 << groundLayer;
        place.minionGroundOffset = 0.7f;
        place.trapGroundOffset = 0.02f;

        game.AddComponent<GameManager>();
        game.AddComponent<GameHUD>();
        game.AddComponent<EnemyHealthBars>();

        // ---------------- 相机
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(0f, 30f, -18f);
        Camera cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 16f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.055f, 0.065f, 0.09f);
        camGo.AddComponent<AudioListener>();

        CameraFit fit = camGo.AddComponent<CameraFit>();
        fit.route = route;
        fit.nest = nest;
        fit.Fit();   // 保存前先取好景，编辑器里打开就是正确视角

        // ---------------- 保存
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeGameObject = game;

        if (!saved)
        {
            Debug.LogError("[反向塔防] 场景保存失败：" + ScenePath);
            EditorUtility.DisplayDialog("出错了", "场景保存失败，请看 Console。", "好");
            return;
        }

        Debug.Log("[反向塔防] 场景已生成：" + ScenePath + "\n预制体：" + PrefabDir + "\n直接点 Play 就能玩。");

        EditorUtility.DisplayDialog("搭建完成",
            "场景已生成：Assets/Scenes/BossDefense.unity\n\n" +
            "接下来：\n" +
            "1. 点顶部的 ▶ Play\n" +
            "2. 按 1 选小怪、按 2 选陷阱，左键点地面放置\n" +
            "3. 守住 5 波即胜利\n\n" +
            "想调数值：选中 Game，在 Inspector 里改 ManaSystem / WaveManager / PlacementSystem。",
            "开玩");
    }

    [MenuItem("Tools/反向塔防/② 检查场景引用", false, 2)]
    public static void Validate()
    {
        int problems = 0;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();

        var waves = Find<WaveManager>();
        if (waves == null)
        {
            sb.AppendLine("× 场景里没有 WaveManager（游戏不会刷怪）");
            problems++;
        }
        else
        {
            if (waves.enemyPrefab == null) { sb.AppendLine("× WaveManager.enemyPrefab 为空"); problems++; }
            if (waves.route == null) { sb.AppendLine("× WaveManager.route 为空（会在运行时自动找）"); }
            if (waves.nest == null) { sb.AppendLine("× WaveManager.nest 为空（会在运行时自动找）"); }
            if (waves.route != null && waves.route.Count < 2)
            { sb.AppendLine("× PathRoute 的 Points 少于 2 个"); problems++; }
        }

        var place = Find<PlacementSystem>();
        if (place == null) { sb.AppendLine("× 场景里没有 PlacementSystem（无法放置）"); problems++; }
        else
        {
            if (place.minionPrefab == null) { sb.AppendLine("× PlacementSystem.minionPrefab 为空"); problems++; }
            if (place.trapPrefab == null) { sb.AppendLine("× PlacementSystem.trapPrefab 为空"); problems++; }
            if (place.groundMask.value == 0) { sb.AppendLine("× PlacementSystem.groundMask 是 Nothing（点地面永远不生效）"); problems++; }
        }

        if (Find<GameManager>() == null) { sb.AppendLine("× 场景里没有 GameManager（没有胜负判定）"); problems++; }
        if (Find<ManaSystem>() == null) { sb.AppendLine("× 场景里没有 ManaSystem"); problems++; }
        if (Find<Nest>() == null) { sb.AppendLine("× 场景里没有 Nest（敌人没有目标）"); problems++; }
        if (Camera.main == null) { sb.AppendLine("× 没有 Tag 为 MainCamera 的相机（点击射线失效）"); problems++; }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            sb.AppendLine("· 主场景文件还不存在，建议先跑「① 一键搭建场景」");

        if (problems == 0)
        {
            Debug.Log("[反向塔防] 引用检查通过，可以 Play。\n" + sb);
            EditorUtility.DisplayDialog("检查通过", "所有关键引用都正常，点 Play 即可。", "好");
        }
        else
        {
            Debug.LogWarning("[反向塔防] 引用检查发现 " + problems + " 个问题：\n" + sb);
            EditorUtility.DisplayDialog("发现问题 " + problems + " 个",
                "详情见 Console。最快的修法是重新执行「① 一键搭建场景」。\n\n" + sb, "好");
        }
    }

    [MenuItem("Tools/反向塔防/③ 打开主场景", false, 3)]
    public static void OpenScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog("还没有场景", "请先执行「① 一键搭建场景」。", "好");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);
    }

    // ---------------------------------------------------------------- 生成区（巢穴旁）

    static void BuildSpawnZone()
    {
        Material zoneMat = MakeMaterial("SpawnZone", new Color(0.13f, 0.20f, 0.20f));

        Vector2 center = new Vector2(21.8f, 1.5f);
        Vector2 size = new Vector2(7.8f, 26f);

        GameObject zone = CreatePrimitive("SpawnZone", PrimitiveType.Cube,
                                          new Vector3(center.x, 0.02f, center.y),
                                          new Vector3(size.x, 0.04f, size.y), zoneMat, null);

        MonsterZone mz = zone.AddComponent<MonsterZone>();
        mz.center = center;
        mz.size = size;
    }

    // ---------------------------------------------------------------- 预制体

    static GameObject BuildHeroPrefab(Material mat)
    {
        GameObject go = CreatePrimitive("Hero", PrimitiveType.Cube, Vector3.zero,
                                        new Vector3(0.8f, 1.4f, 0.8f), mat, null);

        // 陷阱靠触发器检测，敌人必须有 Rigidbody（Kinematic 即可）
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.None;

        var hero = go.AddComponent<HeroEnemy>();
        hero.groundOffset = 0.7f;
        hero.maxHp = 20f;
        hero.speed = 2f;
        hero.arriveDamage = 10f;

        GameObject prefab = SavePrefab(go, PrefabDir + "/Hero.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject BuildMinionPrefab(Material mat)
    {
        GameObject go = CreatePrimitive("Minion", PrimitiveType.Capsule, Vector3.zero,
                                        new Vector3(0.7f, 0.7f, 0.7f), mat, null);

        var minion = go.AddComponent<Minion>();
        minion.range = 4f;
        minion.damage = 7.5f;
        minion.attackInterval = 0.8f;

        GameObject prefab = SavePrefab(go, PrefabDir + "/Minion.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject BuildTrapPrefab(Material mat)
    {
        // 根节点只放碰撞体，视觉用扁平圆柱子物体，
        // 这样避免"圆柱自带的 CapsuleCollider 被压扁后触发范围不可预期"的老坑。
        GameObject root = new GameObject("Trap");

        var box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 0.3f, 0f);
        box.size = new Vector3(1.4f, 0.6f, 1.4f);

        GameObject disc = CreatePrimitive("Disc", PrimitiveType.Cylinder,
                                          new Vector3(0f, 0.03f, 0f),
                                          new Vector3(1.3f, 0.03f, 1.3f), mat, root.transform);
        Collider discCollider = disc.GetComponent<Collider>();
        if (discCollider != null) Object.DestroyImmediate(discCollider);

        var trap = root.AddComponent<Trap>();
        trap.visual = disc.transform;
        trap.slowMultiplier = 0.45f;
        trap.slowDuration = 2f;
        trap.lifeTime = 30f;

        GameObject prefab = SavePrefab(root, PrefabDir + "/Trap.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject SavePrefab(GameObject go, string path)
    {
        AssetDatabase.DeleteAsset(path);   // 保证重复执行时结果一致
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        if (prefab == null) Debug.LogError("[反向塔防] 预制体保存失败：" + path);
        return prefab;
    }

    // ---------------------------------------------------------------- 场景零件

    static void SetupLighting()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.34f, 0.36f, 0.42f);
        RenderSettings.fog = false;

        GameObject lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(1f, 0.96f, 0.90f);
        light.intensity = 1.25f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(48f, -26f, 0f);
    }

    static void BuildRoad(Material mat, Vector3[] pts, string roadName)
    {
        // 路面只是视觉参考，不带碰撞体，也不挂在 Path 下面（否则会被当成路线点）
        GameObject road = new GameObject(roadName);

        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector3 a = pts[i];
            Vector3 b = pts[i + 1];
            Vector3 mid = (a + b) * 0.5f + Vector3.up * 0.015f;
            float len = Vector3.Distance(a, b);

            GameObject seg = CreatePrimitive("Road" + i, PrimitiveType.Cube, mid,
                                             new Vector3(1.2f, 0.03f, len), mat, road.transform);
            seg.transform.rotation = Quaternion.LookRotation((b - a).normalized, Vector3.up);

            Collider segCollider = seg.GetComponent<Collider>();
            if (segCollider != null) Object.DestroyImmediate(segCollider);
        }
    }

    static GameObject CreatePrimitive(string name, PrimitiveType type, Vector3 position,
                                      Vector3 scale, Material mat, Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;

        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null && mat != null) renderer.sharedMaterial = mat;

        return go;
    }

    // ---------------------------------------------------------------- 资源小工具

    static Material MakeMaterial(string fileName, Color color)
    {
        string path = MaterialDir + "/" + fileName + ".mat";

        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        Shader shader = VisualUtil.LitShader();
        if (shader == null)
        {
            Debug.LogWarning("[反向塔防] 找不到可用的受光 Shader，这个物体会用默认材质。");
            return null;
        }

        var mat = new Material(shader) { name = fileName };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.12f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.12f);

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = System.IO.Path.GetDirectoryName(path);
        string name = System.IO.Path.GetFileName(path);

        if (parent != null)
        {
            parent = parent.Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        }

        AssetDatabase.CreateFolder(parent, name);
    }

    /// <summary>在 Tags and Layers 里确保有这个名字的层，返回层号（失败返回 0）。</summary>
    static int EnsureLayer(string layerName)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0)
        {
            Debug.LogWarning("[反向塔防] 读不到 TagManager.asset，请手动在 Tags and Layers 里加一个 Ground 层。");
            return 0;
        }

        var so = new SerializedObject(assets[0]);
        SerializedProperty layers = so.FindProperty("layers");
        if (layers == null) return 0;

        for (int i = 0; i < layers.arraySize; i++)
        {
            if (layers.GetArrayElementAtIndex(i).stringValue == layerName) return i;
        }

        for (int i = 8; i < layers.arraySize; i++)   // 0~7 是 Unity 内置层
        {
            SerializedProperty p = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(p.stringValue))
            {
                p.stringValue = layerName;
                so.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                return i;
            }
        }

        Debug.LogWarning("[反向塔防] 自定义层已满，Ground 层建不出来。请先删掉一个不用的空层再执行。");
        return 0;
    }

    // ---------------------------------------------------------------- 打包

    /// <summary>打包 Windows 64 位版本到 Build/Windows/。</summary>
    [MenuItem("Tools/反向塔防/④ 打包 Windows 版", false, 4)]
    public static void BuildWindowsPlayer()
    {
        // 顺便把玩家设置改成适合发布的值（中文产品名会让 exe 名字变成中文）
        PlayerSettings.productName = "BossDefense";
        PlayerSettings.companyName = "LCJLZT";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            Debug.LogError("[反向塔防] 找不到场景 " + ScenePath + "，请先执行「① 一键搭建场景」。");
            return;
        }

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        const string outDir = "Build/Windows";
        const string exePath = outDir + "/BossDefense.exe";

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log("[反向塔防] 打包成功：" + exePath +
                      "　体积 " + (summary.totalSize / (1024UL * 1024UL)) + " MB");
            EditorUtility.RevealInFinder(exePath);
        }
        else
        {
            Debug.LogError("[反向塔防] 打包失败：" + summary.result +
                           "　错误数 " + summary.totalErrors);
        }
    }

    static T Find<T>() where T : Object
    {
#if UNITY_2023_1_OR_NEWER
        return Object.FindFirstObjectByType<T>();
#else
        return Object.FindObjectOfType<T>();
#endif
    }
}
