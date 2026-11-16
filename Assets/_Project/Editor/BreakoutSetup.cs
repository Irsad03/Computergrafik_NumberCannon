using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// EDITOR-ONLY HELPER - students never need to touch this file.
///
/// It builds the entire whitelabel project from code so that everything is
/// reproducible: URP settings, materials, prefabs, the scene, and the build
/// list. Run it from the menu "Breakout > Rebuild Whitelabel Project".
/// </summary>
public static class BreakoutSetup
{
    const string Root = "Assets/_Project";
    const string ScenePath = Root + "/Scenes/Breakout.unity";
    const string PrefabDir = Root + "/Prefabs";
    const string MaterialDir = Root + "/Materials";
    const string SettingsDir = Root + "/Settings";
    const string AudioDir = Root + "/Audio";

    // ---------- colour palette ----------
    static readonly Color ColBackdrop = Hex("#0B0E17");
    static readonly Color ColPaddle = Hex("#6366F1");
    static readonly Color ColBall = Hex("#F8FAFF");
    static readonly Color ColWall = Hex("#1A2033");
    static readonly Color ColTrail = Hex("#8B9BFF");
    static readonly Color ColText = Hex("#E2E8F0");
    static readonly Color ColTextSoft = Hex("#A5B4FC");
    static readonly Color ColTextDim = Hex("#475569");

    static readonly Color[] ColBricks =
    {
        Hex("#818CF8"),
        Hex("#6366F1"),
        Hex("#4F46E5"),
        Hex("#A78BFA"),
        Hex("#22D3EE")
    };

    // =====================================================================
    //  1. MAIN ENTRY POINT
    // =====================================================================

    [MenuItem("Breakout/Rebuild Whitelabel Project", false, 1)]
    public static void BuildAll()
    {
        Debug.Log("=== BREAKOUT SETUP: start ===");

        EnsureFolders();
        UniversalRenderPipelineAsset urp = EnsureURP();
        ConfigurePlayer();

        Material mBackdrop = MakeMaterial("M_Backdrop", ColBackdrop, 0.10f, 0f, 0f);
        Material mPaddle = MakeMaterial("M_Paddle", ColPaddle, 0.55f, 0.05f, 0f);
        Material mBall = MakeMaterial("M_Ball", ColBall, 0.80f, 0f, 0.35f);
        Material mWall = MakeMaterial("M_Wall", ColWall, 0.25f, 0f, 0f);

        Material[] mBricks = new Material[ColBricks.Length];
        for (int i = 0; i < ColBricks.Length; i++)
            mBricks[i] = MakeMaterial("M_Brick_" + (i + 1), ColBricks[i], 0.45f, 0f, 0.10f);

        Material mTrail = MakeParticleMaterial("M_Trail", ColTrail);
        Material mBurst = MakeParticleMaterial("M_Burst", Color.white);

        PhysicsMaterial bounce = EnsurePhysicsMaterial("PM_Bouncy", 1f, 0f);

        // Start from a clean scene, so prefabs are built in an empty scene.
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject burstPrefab = BuildBurstPrefab(mBurst);
        GameObject paddlePrefab = BuildPaddlePrefab(mPaddle, bounce);
        GameObject ballPrefab = BuildBallPrefab(mBall, mTrail, bounce);

        // One prefab per brick type. Students replace the "Visual" child of
        // each prefab with their own Blender model.
        GameObject[] brickPrefabs = new GameObject[ColBricks.Length];
        for (int i = 0; i < ColBricks.Length; i++)
        {
            int hitPoints = (i == 2) ? 2 : 1;   // the third type is tougher
            brickPrefabs[i] = BuildBrickPrefab("Brick_" + (i + 1), mBricks[i], burstPrefab, hitPoints);
        }

        BuildSceneContent(urp, scene, paddlePrefab, ballPrefab, brickPrefabs, mBackdrop, mWall, bounce);

        // Add the scene to the build list, so File > Build works immediately.
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("=== BREAKOUT SETUP: done ===");
    }

    [MenuItem("Breakout/Open Breakout Scene", false, 2)]
    public static void OpenScene()
    {
        if (File.Exists(ScenePath))
            EditorSceneManager.OpenScene(ScenePath);
        else
            Debug.LogWarning("Scene not found. Run 'Breakout > Rebuild Whitelabel Project' first.");
    }

    [MenuItem("Breakout/Open Documentation Folder", false, 3)]
    public static void OpenDocs()
    {
        EditorUtility.RevealInFinder(Root + "/Docs");
    }

    [MenuItem("Breakout/Enable Input System", false, 4)]
    public static void EnableInputSystem()
    {
        SetActiveInputHandler(1);
        Debug.Log("Active Input Handling set to the Input System package. " +
                  "Restart Unity if the deprecation warning is still shown.");
    }

    // =====================================================================
    //  2. PROJECT SETTINGS
    // =====================================================================

    static void ConfigurePlayer()
    {
        PlayerSettings.companyName = "Computer Graphics Course";
        PlayerSettings.productName = "Breakout Whitelabel";

        // Linear colour space makes lighting and bloom look physically correct.
        PlayerSettings.colorSpace = ColorSpace.Linear;

        // Windowed 1280x720 is a safe default for a classroom projector.
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        QualitySettings.vSyncCount = 1;

        // 0 = old Input Manager, 1 = Input System package, 2 = both.
        // The project uses the Input System package, so the deprecation
        // warning about the old Input Manager disappears.
        SetActiveInputHandler(1);
    }

    /// <summary>
    /// Switches Player Settings > Active Input Handling.
    /// 0 = old Input Manager, 1 = Input System package, 2 = both.
    /// </summary>
    static void SetActiveInputHandler(int handler)
    {
        Object[] settingsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (settingsAssets == null || settingsAssets.Length == 0)
        {
            Debug.LogWarning("Could not find ProjectSettings.asset - active input handler unchanged.");
            return;
        }

        SerializedObject settings = new SerializedObject(settingsAssets[0]);
        SerializedProperty property = settings.FindProperty("activeInputHandler");

        if (property == null)
        {
            Debug.LogWarning("activeInputHandler property not found.");
            return;
        }

        if (property.intValue == handler)
            return;

        property.intValue = handler;
        settings.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("Active input handler set to " + handler + " (1 = Input System package).");
    }

    static UniversalRenderPipelineAsset EnsureURP()
    {
        string rendererPath = SettingsDir + "/URP_Renderer.asset";
        string assetPath = SettingsDir + "/URP_Asset.asset";

        UniversalRendererData rendererData =
            AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);

        if (rendererData == null)
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, rendererPath);
        }

        UniversalRenderPipelineAsset asset =
            AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);

        if (asset == null)
        {
            asset = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(asset, assetPath);
        }

        // HDR + MSAA + bloom is what gives the game its clean, glowing look.
        asset.supportsHDR = true;
        asset.msaaSampleCount = 4;
        asset.renderScale = 1f;
        asset.shadowDistance = 30f;
        EditorUtility.SetDirty(asset);

        GraphicsSettings.defaultRenderPipeline = asset;

        // Apply the same pipeline asset to every quality level, otherwise the
        // game would fall back to the built-in pipeline if a player changes
        // the quality setting.
        int originalLevel = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = asset;
        }
        QualitySettings.SetQualityLevel(originalLevel, false);

        return asset;
    }

    // =====================================================================
    //  3. MATERIALS
    // =====================================================================

    static Material MakeMaterial(string name, Color color, float smoothness, float metallic, float emission)
    {
        string path = MaterialDir + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);

        if (emission > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * emission);
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// Creates a transparent, unlit material used for particles and the ball
    /// trail. URP needs a few blend settings that the shader cannot guess.
    /// </summary>
    static Material MakeParticleMaterial(string name, Color color)
    {
        string path = MaterialDir + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.SetFloat("_Surface", 1f);   // 1 = transparent
        mat.SetFloat("_Blend", 0f);     // 0 = alpha blend
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
        mat.SetColor("_BaseColor", color);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    static PhysicsMaterial EnsurePhysicsMaterial(string name, float bounciness, float friction)
    {
        string path = SettingsDir + "/" + name + ".asset";
        PhysicsMaterial pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);

        if (pm == null)
        {
            pm = new PhysicsMaterial(name);
            AssetDatabase.CreateAsset(pm, path);
        }

        pm.bounciness = bounciness;
        pm.dynamicFriction = friction;
        pm.staticFriction = friction;
        pm.bounceCombine = PhysicsMaterialCombine.Maximum;
        pm.frictionCombine = PhysicsMaterialCombine.Minimum;

        EditorUtility.SetDirty(pm);
        return pm;
    }

    // =====================================================================
    //  4. PREFABS
    // =====================================================================

    /// <summary>
    /// Creates a child object that holds ONLY the visible mesh.
    /// Students can replace this child with their own Blender model without
    /// touching the collider or the scripts on the parent.
    /// </summary>
    static GameObject MakeVisual(string name, PrimitiveType type, Transform parent, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;

        // The parent already has the collider, so remove this one.
        Object.DestroyImmediate(go.GetComponent<Collider>());

        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localScale = scale;

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null && mat != null)
            renderer.sharedMaterial = mat;

        return go;
    }

    static GameObject BuildPaddlePrefab(Material mat, PhysicsMaterial bounce)
    {
        GameObject root = new GameObject("Paddle");
        root.transform.position = new Vector3(0f, PlayArea.PaddleY, 0f);

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(2.2f, 0.45f, 0.6f);
        col.sharedMaterial = bounce;

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

        root.AddComponent<PaddleController>();

        MakeVisual("Visual", PrimitiveType.Cube, root.transform,
            new Vector3(2.2f, 0.45f, 0.6f), mat);

        string path = PrefabDir + "/Paddle.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildBallPrefab(Material mat, Material trailMat, PhysicsMaterial bounce)
    {
        GameObject root = new GameObject("Ball");
        root.transform.position = new Vector3(0f, PlayArea.BallRestY, -0.3f);

        SphereCollider col = root.AddComponent<SphereCollider>();
        col.radius = 0.18f;
        col.sharedMaterial = bounce;

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        root.AddComponent<BallController>();

        TrailRenderer trail = root.AddComponent<TrailRenderer>();
        trail.time = 0.28f;
        trail.startWidth = 0.16f;
        trail.endWidth = 0f;
        trail.minVertexDistance = 0.05f;
        trail.numCapVertices = 2;
        trail.sharedMaterial = trailMat;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Hex("#C7D2FE"), 0f), new GradientColorKey(Hex("#6366F1"), 1f) },
            new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = gradient;

        MakeVisual("Visual", PrimitiveType.Sphere, root.transform, Vector3.one * 0.36f, mat);

        string path = PrefabDir + "/Ball.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildBrickPrefab(string prefabName, Material mat, GameObject burstPrefab, int hitPoints)
    {
        GameObject root = new GameObject(prefabName);

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(1.4f, 0.45f, 0.4f);

        Brick brick = root.AddComponent<Brick>();
        brick.hitPoints = hitPoints;
        brick.points = hitPoints * 10;
        brick.burstPrefab = burstPrefab;

        MakeVisual("Visual", PrimitiveType.Cube, root.transform,
            new Vector3(1.4f, 0.45f, 0.4f), mat);

        string path = PrefabDir + "/" + prefabName + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    /// <summary>
    /// Turns the brick prefabs into the BrickType list used by the LevelBuilder.
    /// Each entry is one kind of brick the level grid can paint with.
    /// </summary>
    static BrickType[] BuildBrickTypes(GameObject[] prefabs)
    {
        string[] labels = { "Indigo Light", "Indigo", "Indigo Deep", "Violet", "Cyan" };
        BrickType[] types = new BrickType[prefabs.Length];

        for (int i = 0; i < prefabs.Length; i++)
        {
            int hitPoints = (i == 2) ? 2 : 1;

            types[i] = new BrickType
            {
                label = i < labels.Length ? labels[i] : "Brick " + (i + 1),
                prefab = prefabs[i],
                hitPoints = hitPoints,
                points = hitPoints * 10
            };
        }

        return types;
    }

    /// <summary>
    /// A one-shot particle burst that is spawned when a brick breaks.
    /// </summary>
    static GameObject BuildBurstPrefab(Material particleMat)
    {
        GameObject go = new GameObject("Brick Burst");
        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        var main = ps.main;
        main.duration = 0.4f;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
        main.startColor = Color.white;
        main.gravityModifier = 0.7f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)16) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;

        // Particles fade out over their lifetime.
        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = particleMat;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        string path = PrefabDir + "/BrickBurst.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // =====================================================================
    //  5. SCENE
    // =====================================================================

    static void BuildSceneContent(
        UniversalRenderPipelineAsset urp,
        Scene scene,
        GameObject paddlePrefab,
        GameObject ballPrefab,
        GameObject[] brickPrefabs,
        Material mBackdrop,
        Material mWall,
        PhysicsMaterial bounce)
    {
        // ---------- Camera ----------
        GameObject camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        camGO.transform.position = new Vector3(0f, 0f, -12f);

        Camera cam = camGO.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = ColBackdrop;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 60f;
        cam.allowHDR = true;

        camGO.AddComponent<AudioListener>();
        camGO.AddComponent<CameraFit>();
        camGO.AddComponent<CameraShake>();

        UniversalAdditionalCameraData camData = camGO.GetComponent<UniversalAdditionalCameraData>();
        if (camData == null)
            camData = camGO.AddComponent<UniversalAdditionalCameraData>();

        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camData.antialiasingQuality = AntialiasingQuality.High;

        // ---------- Lights ----------
        GameObject keyGO = new GameObject("Key Light");
        Light key = keyGO.AddComponent<Light>();
        key.type = LightType.Directional;
        key.color = Hex("#FFF4E6");
        key.intensity = 1.3f;
        key.shadows = LightShadows.Soft;
        key.shadowStrength = 0.8f;
        keyGO.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

        GameObject fillGO = new GameObject("Fill Light");
        Light fill = fillGO.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = Hex("#8FA6FF");
        fill.intensity = 0.35f;
        fill.shadows = LightShadows.None;
        fillGO.transform.rotation = Quaternion.Euler(18f, 40f, 0f);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.16f, 0.18f, 0.26f);

        // ---------- Post-processing ----------
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(SettingsDir + "/PostFX_Profile.asset");
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, SettingsDir + "/PostFX_Profile.asset");

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.intensity.value = 0.55f;
            bloom.threshold.value = 1.0f;
            bloom.scatter.value = 0.65f;

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.3f;
            vignette.smoothness.value = 0.45f;

            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.value = TonemappingMode.ACES;
        }

        GameObject fxGO = new GameObject("Post FX");
        Volume volume = fxGO.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 0f;
        volume.sharedProfile = profile;

        // ---------- Play field ----------
        GameObject playRoot = new GameObject("Play Area");

        GameObject backdrop = GameObject.CreatePrimitive(PrimitiveType.Cube);
        backdrop.name = "Backdrop";
        backdrop.transform.SetParent(playRoot.transform, false);
        backdrop.transform.localPosition = new Vector3(0f, 0f, 2f);
        backdrop.transform.localScale = new Vector3(PlayArea.Width + 1.6f, PlayArea.Height + 1.6f, 0.12f);
        backdrop.GetComponent<Renderer>().sharedMaterial = mBackdrop;
        Object.DestroyImmediate(backdrop.GetComponent<Collider>());

        MakeWall("Wall Left", new Vector3(-PlayArea.HalfWidth - PlayArea.WallThickness * 0.5f, 0f, 0f),
            new Vector3(PlayArea.WallThickness, PlayArea.Height + 1f, 1f), mWall, bounce, playRoot.transform);

        MakeWall("Wall Right", new Vector3(PlayArea.HalfWidth + PlayArea.WallThickness * 0.5f, 0f, 0f),
            new Vector3(PlayArea.WallThickness, PlayArea.Height + 1f, 1f), mWall, bounce, playRoot.transform);

        MakeWall("Wall Top", new Vector3(0f, PlayArea.HalfHeight + PlayArea.WallThickness * 0.5f, 0f),
            new Vector3(PlayArea.Width + 2f, PlayArea.WallThickness, 1f), mWall, bounce, playRoot.transform);

        // ---------- Game logic ----------
        GameObject gameRoot = new GameObject("Game");

        GameObject managerGO = new GameObject("Game Manager");
        managerGO.transform.SetParent(gameRoot.transform, false);

        GameManager manager = managerGO.AddComponent<GameManager>();
        manager.startingLives = 3;

        AudioManager audio = managerGO.AddComponent<AudioManager>();
        audio.paddleHit = LoadClip("paddle_hit");
        audio.brickBreak = LoadClip("brick_break");
        audio.wallHit = LoadClip("wall_hit");
        audio.lifeLost = LoadClip("life_lost");

        AudioSource source = managerGO.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        GameObject levelGO = new GameObject("Level");
        levelGO.transform.SetParent(gameRoot.transform, false);

        GameObject bricksParent = new GameObject("Bricks");
        bricksParent.transform.SetParent(levelGO.transform, false);

        LevelBuilder level = levelGO.AddComponent<LevelBuilder>();
        level.brickParent = bricksParent.transform;
        level.brickTypes = BuildBrickTypes(brickPrefabs);

        // ---------- Actors ----------
        GameObject paddleInstance = (GameObject)PrefabUtility.InstantiatePrefab(paddlePrefab);
        paddleInstance.transform.SetParent(gameRoot.transform, false);
        paddleInstance.transform.position = new Vector3(0f, PlayArea.PaddleY, 0f);

        GameObject ballInstance = (GameObject)PrefabUtility.InstantiatePrefab(ballPrefab);
        ballInstance.transform.SetParent(gameRoot.transform, false);
        ballInstance.transform.position = new Vector3(0f, PlayArea.BallRestY, -0.3f);

        manager.ball = ballInstance.GetComponent<BallController>();

        // ---------- HUD ----------
        GameObject canvasGO = new GameObject("HUD");
        canvasGO.transform.SetParent(gameRoot.transform, false);

        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        HUD hud = canvasGO.AddComponent<HUD>();

        hud.scoreText = MakeText(canvasGO.transform, "Score", "SCORE  000", 40,
            TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(50f, -40f), ColText);

        hud.livesText = MakeText(canvasGO.transform, "Lives", "LIVES  3", 40,
            TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-50f, -40f), ColText);

        MakeText(canvasGO.transform, "Title", "BREAKOUT", 24,
            TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -38f), ColTextDim);

        hud.statusText = MakeText(canvasGO.transform, "Status", "CLICK TO LAUNCH", 32,
            TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 40f), ColTextSoft);

        // ---------- Save ----------
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("Scene saved: " + saved + " -> " + ScenePath);
    }

    static GameObject MakeWall(string name, Vector3 position, Vector3 scale,
        Material mat, PhysicsMaterial bounce, Transform parent)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = name;
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = position;
        wall.transform.localScale = scale;

        wall.GetComponent<Renderer>().sharedMaterial = mat;
        wall.GetComponent<BoxCollider>().sharedMaterial = bounce;

        return wall;
    }

    static Text MakeText(Transform parent, string name, string content, int fontSize,
        TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPosition, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(900f, 80f);

        Text text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = content;
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        return text;
    }

    static AudioClip LoadClip(string name)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + name + ".wav");
        if (clip == null)
            Debug.LogWarning("Audio clip missing: " + AudioDir + "/" + name + ".wav");
        return clip;
    }

    // =====================================================================
    //  6. FOLDERS
    // =====================================================================

    static void EnsureFolders()
    {
        string[] folders =
        {
            Root,
            Root + "/Scenes",
            Root + "/Scripts",
            Root + "/Prefabs",
            Root + "/Materials",
            Root + "/Settings",
            Root + "/Audio",
            Root + "/Docs"
        };

        foreach (string folder in folders)
        {
            if (AssetDatabase.IsValidFolder(folder))
                continue;

            string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
            string leaf = Path.GetFileName(folder);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }

    // =====================================================================
    //  7. BUILD A WINDOWS PLAYER
    // =====================================================================

    [MenuItem("Breakout/Build Windows Player", false, 20)]
    public static void BuildWindows()
    {
        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        string outDir = Path.Combine(projectRoot, "Build/Windows");
        Directory.CreateDirectory(outDir);

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outDir + "/BreakoutWhitelabel.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(options);

        Debug.Log("BUILD RESULT: " + report.summary.result
            + " | size: " + report.summary.totalSize
            + " | errors: " + report.summary.totalErrors);

        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    // ---------- tiny helper ----------
    static Color Hex(string hex)
    {
        Color color;
        ColorUtility.TryParseHtmlString(hex, out color);
        return color;
    }
}
