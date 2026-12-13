using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Editor only: rebuilds scenes + prefabs from Blender exports (overwrites manual edits)
public static class NumberCannonSetup
{
    const string Root = "Assets/_Project";
    const string ArtDir = Root + "/Art";
    const string ModelDir = ArtDir + "/Models";
    const string TextureDir = ArtDir + "/Textures";
    const string BackgroundDir = ArtDir + "/Backgrounds";
    const string JuiceDir = Root + "/Resources/Juice";          // Blender UI renders
    const string PrefabDir = Root + "/Prefabs";
    const string MaterialDir = Root + "/Materials";
    const string SettingsDir = Root + "/Settings";
    const string SceneDir = Root + "/Scenes";
    const string GameScene = SceneDir + "/Breakout.unity";
    const string TitleScene = SceneDir + "/Title.unity";

    static readonly Quaternion Facing = Quaternion.Euler(0f, 180f, 0f);

    static Dictionary<string, Material> M;      // materials by name
    static Material[] brickMaterials;
    static GameObject smokePrefab;              // Blender smoke, used by BuildCannonVisual
    static GameObject dustPrefab;

    struct Clip
    {
        public string name;
        public int first, last;
        public WrapMode wrap;

        public Clip(string name, int first, int last, WrapMode wrap = WrapMode.Once)
        {
            this.name = name;
            this.first = first;
            this.last = last;
            this.wrap = wrap;
        }
    }

    // --- Entry points ---

    [MenuItem("Number Cannon/Rebuild Scenes and Prefabs", false, 1)]
    public static void BuildAll()
    {
        Debug.Log("=== NUMBER CANNON SETUP: start ===");

        EnsureFolders();
        ConfigurePlayer();
        ConfigureTextures();
        ConfigureModels();
        BuildMaterials();

        // Prefabs in an empty scene
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Juice first: cannon needs smoke
        smokePrefab = BuildEffectPrefab("Smoke", "Smoke.fbx", "Puff", 1.6f, 1.3f, new Color(4f, 1.5f, 0.3f), 0.35f);
        dustPrefab = BuildEffectPrefab("Dust", "Dust.fbx", "Dust", 1.9f, 1.35f, Color.black, 0f);

        GameObject ballPrefab = BuildBallPrefab();
        GameObject titleBallPrefab = BuildTitleBallPrefab();
        GameObject cannonPrefab = BuildCannonPrefab();
        GameObject burstPrefab = BuildBurstPrefab();
        GameObject brickPrefab = BuildBrickPrefab(burstPrefab);
        GameObject powerUpPrefab = BuildPowerUpPrefab();

        VolumeProfile postFx = BuildPostFx();

        BuildGameScene(ballPrefab, cannonPrefab, brickPrefab, powerUpPrefab, postFx);
        BuildTitleScene(titleBallPrefab, burstPrefab, postFx);

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(TitleScene, true),
            new EditorBuildSettingsScene(GameScene, true)
        };

        RemoveWhitelabelLeftovers();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("=== NUMBER CANNON SETUP: done ===");
    }

    [MenuItem("Number Cannon/Open Title Scene", false, 2)]
    public static void OpenTitle()
    {
        EditorSceneManager.OpenScene(TitleScene);
    }

    [MenuItem("Number Cannon/Open Game Scene", false, 3)]
    public static void OpenGame()
    {
        EditorSceneManager.OpenScene(GameScene);
    }

    [MenuItem("Number Cannon/Build Windows Player", false, 20)]
    public static void BuildWindows()
    {
        BuildPlayer("Windows", "NumberCannon.exe", BuildTarget.StandaloneWindows64);
    }

    [MenuItem("Number Cannon/Build Mac Player", false, 21)]
    public static void BuildMac()
    {
        BuildPlayer("Mac", "NumberCannon.app", BuildTarget.StandaloneOSX);
    }

    [MenuItem("Number Cannon/Build Linux Player", false, 22)]
    public static void BuildLinux()
    {
        BuildPlayer("Linux", "NumberCannon.x86_64", BuildTarget.StandaloneLinux64);
    }

    static void BuildPlayer(string folder, string fileName, BuildTarget target)
    {
        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        string outDir = Path.Combine(projectRoot, "Build/" + folder);
        Directory.CreateDirectory(outDir);

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { TitleScene, GameScene },
            locationPathName = outDir + "/" + fileName,
            target = target,
            options = BuildOptions.None
        };

        UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(options);

        Debug.Log("BUILD RESULT: " + report.summary.result
                  + " | size: " + report.summary.totalSize
                  + " | errors: " + report.summary.totalErrors);

        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded && Application.isBatchMode)
            EditorApplication.Exit(1);
    }

    // --- Project settings ---

    static void EnsureFolders()
    {
        string[] folders =
        {
            PrefabDir, MaterialDir, SceneDir, SettingsDir,
            Root + "/Resources", Root + "/Resources/Materials", Root + "/Resources/Audio"
        };

        foreach (string folder in folders)
        {
            if (AssetDatabase.IsValidFolder(folder))
                continue;

            string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }

    static void ConfigurePlayer()
    {
        PlayerSettings.companyName = "Team GraphiX";
        PlayerSettings.productName = "Number Cannon";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
    }

    // --- Import settings ---

    static void ConfigureTextures()
    {
        List<string> folders = new List<string> { TextureDir, BackgroundDir };
        if (AssetDatabase.IsValidFolder(JuiceDir))
            folders.Add(JuiceDir);

        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", folders.ToArray()))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null)
                continue;

            // Backgrounds + UI films: sharp, transparent, no mipmaps
            bool background = path.StartsWith(BackgroundDir) || path.StartsWith(JuiceDir);

            ti.sRGBTexture = true;
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = !background;
            ti.wrapMode = background ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.textureCompression = background ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            ti.anisoLevel = 4;
            ti.alphaIsTransparency = background;   // clean transparent edges
            ti.SaveAndReimport();
        }
    }

    static void ConfigureModels()
    {
        // Frames = Blender timeline
        ConfigureModel("Ball.fbx",
            new Clip("Launch", 1, 8, WrapMode.ClampForever),     // barrel exit stretch
            new Clip("Squash", 15, 42));                         // impact, overshoot, settle
        ConfigureModel("Brick.fbx",
            new Clip("Wrong", 13, 68));                          // wobble + plaque flip
        ConfigureModel("BrickBurst.fbx",
            new Clip("Destroy", 8, 75, WrapMode.ClampForever));  // build-up, 17 fragments, shockwave
        ConfigureModel("Cannon.fbx",
            new Clip("Fire", 0, 24),
            new Clip("Catch", 30, 48));
        ConfigureModel("MenuButton.fbx");
        ConfigureModel("Torch.fbx");

        // Juice from build_juice.py (frame 0 = rest)
        ConfigureModel("Crate.fbx",
            new Clip("Spawn", 10, 24),                            // pops out of brick
            new Clip("Hover", 30, 60, WrapMode.Loop),             // bob, lid rattle
            new Clip("Open", 70, 100, WrapMode.ClampForever));    // lid off, rays, sparks
        ConfigureModel("BrickDrop.fbx",
            new Clip("Drop", 10, 44));                            // fall, squash, bounce
        ConfigureModel("Smoke.fbx",
            new Clip("Puff", 10, 40, WrapMode.ClampForever));     // muzzle smoke
        ConfigureModel("Dust.fbx",
            new Clip("Dust", 10, 50, WrapMode.ClampForever));     // dust + stones
    }

    static void ConfigureModel(string file, params Clip[] clips)
    {
        string path = ModelDir + "/" + file;
        ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null)
        {
            Debug.LogError("Model missing: " + path);
            return;
        }

        mi.globalScale = 1f;
        mi.useFileScale = true;
        mi.importCameras = false;
        mi.importLights = false;
        mi.addCollider = false;                  // colliders on prefab roots
        mi.preserveHierarchy = true;             // keep Blender names
        mi.importNormals = ModelImporterNormals.Import;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;

        if (clips.Length > 0)
        {
            mi.importAnimation = true;
            mi.animationType = ModelImporterAnimationType.Legacy;   // simple Animation component
            mi.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimations;
            mi.animationCompression = ModelImporterAnimationCompression.Off;
        }
        else
        {
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
        }

        mi.SaveAndReimport();

        if (clips.Length == 0)
            return;

        ModelImporterClipAnimation[] takes = mi.defaultClipAnimations;
        if (takes == null || takes.Length == 0)
        {
            Debug.LogError("No animation take found in " + path);
            return;
        }

        Debug.Log("TAKE " + file + ": '" + takes[0].takeName + "' frames " + takes[0].firstFrame + " - " + takes[0].lastFrame);

        ModelImporterClipAnimation[] list = new ModelImporterClipAnimation[clips.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            list[i] = new ModelImporterClipAnimation
            {
                name = clips[i].name,
                takeName = takes[0].takeName,
                firstFrame = clips[i].first,
                lastFrame = clips[i].last,
                wrapMode = clips[i].wrap,
                loopTime = false
            };
        }

        mi.clipAnimations = list;
        mi.SaveAndReimport();
    }

    // --- Materials ---

    // Blender linear -> Unity sRGB
    static Color Lin(float r, float g, float b)
    {
        return new Color(r, g, b, 1f).gamma;
    }

    static Texture2D Tex(string name)
    {
        Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureDir + "/" + name + ".png");
        if (t == null)
            t = AssetDatabase.LoadAssetAtPath<Texture2D>(BackgroundDir + "/" + name + ".png");
        if (t == null)
            Debug.LogError("Texture missing: " + name);
        return t;
    }

    static Material Asset(string name, string shader, string folder = null)
    {
        string path = (folder ?? MaterialDir) + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (mat == null)
        {
            mat = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = Shader.Find(shader);
        }

        M[name] = mat;
        return mat;
    }

    static Material Lit(string name, Color color, Texture2D texture = null, float smoothness = 0.25f, float metallic = 0f)
    {
        Material mat = Asset(name, "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", color);
        mat.SetTexture("_BaseMap", texture);
        mat.SetTextureScale("_BaseMap", Vector2.one);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        mat.DisableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", Color.black);
        mat.SetTexture("_EmissionMap", null);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material Emissive(Material mat, Color emission, Texture2D map = null)
    {
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emission);
        mat.SetTexture("_EmissionMap", map);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material Tiled(Material mat, float x, float y)
    {
        mat.SetTextureScale("_BaseMap", new Vector2(x, y));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material Unlit(string name, Color color, Texture2D texture = null)
    {
        Material mat = Asset(name, "Universal Render Pipeline/Unlit");
        mat.SetColor("_BaseColor", color);
        mat.SetTexture("_BaseMap", texture);
        mat.SetFloat("_Cull", 0f);   // double-sided
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Unlit transparent background layer
    static Material LayerMaterial(string name, Texture2D texture)
    {
        Material mat = Unlit(name, Color.white, texture);
        mat.SetFloat("_Surface", 1f);                       // transparent
        mat.SetFloat("_Blend", 0f);                         // alpha blend
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Transparent glow (shockwave, sparks, trail)
    static Material Glow(string name, string shader, Color color, bool additive)
    {
        Material mat = Asset(name, shader);
        mat.SetFloat("_Surface", 1f);                       // transparent
        mat.SetFloat("_Blend", additive ? 2f : 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
        mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void BuildMaterials()
    {
        M = new Dictionary<string, Material>();

        // --- Brick textures (3 Irsad, 3 Esma) ---
        Texture2D basalt = Tex("Tex_BasaltEmber");
        brickMaterials = new[]
        {
            Lit("M_Brick_Sandstone", Color.white, Tex("Tex_Sandstone"), 0.15f),
            Tiled(Lit("M_Brick_BrickWall", Color.white, Tex("Tex_Steinwand"), 0.15f), 0.5f, 0.25f),
            Lit("M_Brick_DockWood", Color.white, Tex("Tex_DockWood"), 0.2f),
            Tiled(Lit("M_Brick_WoodPlanks", Color.white, Tex("Tex_Holzplanken"), 0.2f), 1f, 0.5f),
            Tiled(Lit("M_Brick_FieldStone", Color.white, Tex("Tex_Stein"), 0.15f), 0.6f, 0.3f),
            Emissive(Lit("M_Brick_BasaltEmber", Color.white, basalt, 0.3f), new Color(1.5f, 0.45f, 0.10f), basalt),
        };

        // --- Brick parts ---
        Emissive(Lit("M_Plaque", Lin(0.896f, 0.791f, 0.578f), null, 0.45f), Lin(0.896f, 0.791f, 0.578f) * 0.22f);
        Emissive(Lit("M_BrickInner", Lin(0.479f, 0.051f, 0.003f), null, 0.1f), Color.black);
        Material shock = Asset("M_Shockwave", "NumberCannon/Shockwave");
        shock.SetColor("_BaseColor", new Color(2.4f, 0.75f, 0.12f, 1f));
        shock.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(shock);
        Unlit("M_AimFrame", new Color(1.5f, 0.52f, 0.06f));
        Unlit("M_AimDot", new Color(1.5f, 0.58f, 0.10f));

        // --- Cannonball ---
        Emissive(Lit("M_BallIron", Lin(0.10f, 0.12f, 0.18f), null, 0.72f, 0.30f), Color.black);
        Glow("M_BallTrail", "Universal Render Pipeline/Particles/Unlit", Color.white, false);
        Glow("M_Spark", "Universal Render Pipeline/Particles/Unlit", Color.white, true);

        // --- Cannon + crate (Blender names) ---
        Lit("M_CannonIron", Lin(0.07f, 0.085f, 0.125f), null, 0.68f, 0.35f);
        Lit("M_CannonWood", Color.white, Tex("Tex_DockWood"), 0.25f);
        Lit("M_CannonBand", Lin(0.02f, 0.022f, 0.03f), null, 0.5f, 0.3f);
        Lit("M_CannonBrass", Lin(0.78f, 0.50f, 0.16f), null, 0.75f, 0.55f);
        Lit("M_CannonBore", Lin(0.004f, 0.004f, 0.006f), null, 0.1f);
        Emissive(Lit("M_EmberRing", Lin(1f, 0.30f, 0.04f), null, 0.5f), new Color(1.6f, 0.53f, 0.08f));
        Emissive(Lit("M_CrateGlow", Lin(1f, 0.55f, 0.12f), null, 0.5f), new Color(3f, 1.35f, 0.25f));
        // Runes (glow by CannonRig) + power-up attachments
        Emissive(Lit("M_CannonRune", Lin(0.10f, 0.045f, 0.02f), null, 0.4f, 0.3f), Color.black);
        Lit("M_CannonRope", Lin(0.42f, 0.30f, 0.17f), null, 0.05f);
        Emissive(Lit("M_FrostIce", Lin(0.55f, 0.85f, 1f), null, 0.85f), new Color(0.35f, 0.9f, 1.6f));
        Emissive(Lit("M_AimLens", Lin(0.35f, 1f, 0.45f), null, 0.9f), new Color(0.5f, 2.2f, 0.7f));

        // --- Juice: smoke, dust, debris (smoke has emission) ---
        Emissive(Lit("M_Smoke", Lin(0.62f, 0.60f, 0.74f), null, 0.05f), Color.black);
        Lit("M_Dust", Lin(0.55f, 0.42f, 0.30f), null, 0.05f);
        Lit("M_Debris", new Color(0.62f, 0.56f, 0.52f), Tex("Tex_Sandstone"), 0.1f);

        // --- Fortress frame ---
        Color stoneTint = new Color(0.34f, 0.35f, 0.56f);
        Tiled(Lit("M_Stone_Tower", stoneTint, Tex("Tex_Sandstone"), 0.1f), 1.1f, 10f);
        Tiled(Lit("M_Stone_Wide", stoneTint, Tex("Tex_Sandstone"), 0.1f), 8.8f, 1.7f);
        Lit("M_TorchWood", Lin(0.024f, 0.01f, 0.005f), null, 0.2f);
        Emissive(Lit("M_TorchFlame", Lin(1f, 0.434f, 0.117f), null, 0.5f), new Color(3.2f, 0.9f, 0.1f));

        // --- Background depth layers (as rendered) ---
        Unlit("M_Layer_Sky", Color.white, Tex("Layer_Sky"));
        LayerMaterial("M_Layer_Far", Tex("Layer_Far"));
        LayerMaterial("M_Layer_Near", Tex("Layer_Near"));
        LayerMaterial("M_Layer_TitleFrame", Tex("Layer_TitleFrame"));
        LayerMaterial("M_Layer_TitleLogo", Tex("Layer_TitleLogo"));

        // --- Title screen ---
        Lit("M_ButtonStone", new Color(1f, 0.96f, 0.9f), Tex("Tex_Sandstone"), 0.15f);

        // --- 3D text (Resources, shader in build) ---
        Material text = Asset("M_Text3D", "NumberCannon/Text3D", Root + "/Resources/Materials");
        EditorUtility.SetDirty(text);

        AssetDatabase.SaveAssets();
    }

    // Swap FBX materials for project materials by name
    static void Remap(GameObject model, params string[] pairs)
    {
        Dictionary<string, Material> map = new Dictionary<string, Material>();
        for (int i = 0; i + 1 < pairs.Length; i += 2)
            map[pairs[i]] = M[pairs[i + 1]];

        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;

            for (int i = 0; i < mats.Length; i++)
            {
                string name = mats[i] != null ? mats[i].name : "";
                Material replacement = null;

                foreach (KeyValuePair<string, Material> pair in map)
                {
                    if (name == pair.Key || name.StartsWith(pair.Key))
                    {
                        // Longest matching name wins
                        if (replacement == null || pair.Key.Length > 0)
                            replacement = pair.Value;
                        if (name == pair.Key)
                            break;
                    }
                }

                if (replacement != null)
                    mats[i] = replacement;
                else if (M.TryGetValue(name, out Material same))
                    mats[i] = same;
                else
                    Debug.LogWarning("No material mapping for '" + name + "' on " + r.name);
            }

            r.sharedMaterials = mats;
        }
    }

    // --- Helpers ---

    static GameObject Model(string file, Transform parent, string name = "Model")
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + "/" + file);
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        go.name = name;
        go.transform.SetParent(parent, false);

        Animation animation = go.GetComponent<Animation>();
        if (animation != null)
            animation.playAutomatically = false;

        Dump(file, go);
        return go;
    }

    static Transform Find(GameObject root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;

        Debug.LogError("Object '" + name + "' not found in " + root.name);
        return root.transform;
    }

    // Log hierarchy (orientation / size check)
    static void Dump(string label, GameObject go)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder("DUMP " + label + "\n");
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("A_Fragment_") && !t.name.EndsWith("_01"))
                continue;

            Renderer r = t.GetComponent<Renderer>();
            sb.Append("  ").Append(t.name)
              .Append(" pos ").Append(t.localPosition.ToString("0.00"))
              .Append(" rot ").Append(t.localEulerAngles.ToString("0"))
              .Append(" scl ").Append(t.localScale.ToString("0.00"));
            if (r != null)
                sb.Append(" bounds ").Append(r.bounds.center.ToString("0.00")).Append(" ").Append(r.bounds.size.ToString("0.00"));
            sb.Append("\n");
        }
        Debug.Log(sb.ToString());
    }

    static GameObject Child(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    static void SetLayer(GameObject go, int layer)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = layer;
    }

    static void NoShadows(GameObject go)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    // 3D text placed in world space, then parented (ignores FBX axes)
    static Label3D Label(Transform parent, string name, string text, float height, Color color,
        Vector3 worldPosition, Quaternion worldRotation, float glow = 1f, float maxWidth = 0f)
    {
        GameObject go = new GameObject(name);
        go.transform.position = worldPosition;
        go.transform.rotation = worldRotation;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        TextMesh tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.fontStyle = FontStyle.Bold;
        tm.text = text;
        tm.fontSize = 80;
        tm.characterSize = height / 5.6f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;     // replaced by Label3D at runtime
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Label3D label = go.AddComponent<Label3D>();
        label.glow = glow;
        label.maxWidth = maxWidth;

        go.transform.SetParent(parent, true);
        return label;
    }

    static GameObject SavePrefab(GameObject root, string name)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + name + ".prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    static readonly Color Ink = new Color(0.10f, 0.09f, 0.13f);
    static readonly Color InfoBlue = new Color(0.10f, 0.25f, 0.62f);
    static readonly Color NumberOrange = new Color(1f, 0.70f, 0.32f);

    // --- Prefabs ---

    static GameObject BuildBallVisual(GameObject root, float radius, bool withNumber, out GameObject model)
    {
        // "Visual" = squash contact point, left side at rest
        GameObject visual = Child("Visual", root.transform);
        visual.transform.localPosition = new Vector3(-radius, 0f, 0f);

        // Blender ball diameter 1
        model = Model("Ball.fbx", visual.transform);
        model.transform.localScale = Vector3.one * (radius * 2f);
        Remap(model, "M_CannonIron", "M_BallIron");

        // Glowing number (game ball only)
        if (withNumber)
        {
            Transform unrotate = Find(model, "Ball_Unrotate");
            Label(unrotate, "Number", "56", radius * 0.95f, NumberOrange,
                root.transform.position + Vector3.back * (radius + 0.3f), Quaternion.identity, 2.4f, radius * 1.65f);
        }

        return visual;
    }

    static GameObject BuildBallPrefab()
    {
        GameObject root = new GameObject("Ball");
        root.transform.position = new Vector3(0f, PlayArea.PaddleY + 1.5f, 0f);

        SphereCollider col = root.AddComponent<SphereCollider>();
        col.radius = PlayArea.BallRadius;
        col.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(SettingsDir + "/PM_Bouncy.asset");

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        BallController ball = root.AddComponent<BallController>();

        TrailRenderer trail = root.AddComponent<TrailRenderer>();
        trail.time = 0.26f;
        trail.startWidth = PlayArea.BallRadius * 1.3f;
        trail.endWidth = 0f;
        trail.minVertexDistance = 0.05f;
        trail.numCapVertices = 2;
        trail.sharedMaterial = M["M_BallTrail"];
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.emitting = false;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.72f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.30f, 0.08f), 1f) },
            new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = gradient;

        GameObject visual = BuildBallVisual(root, PlayArea.BallRadius, true, out GameObject model);

        ball.visual = visual.transform;
        ball.squashNode = Find(model, "Ball_Squash");
        ball.unrotateNode = Find(model, "Ball_Unrotate");
        ball.squashAnimation = model.GetComponent<Animation>();
        ball.numberLabel = root.GetComponentInChildren<Label3D>();
        ball.ballRenderer = Find(model, "Ball").GetComponent<Renderer>();

        SetLayer(root, 2);   // "Ignore Raycast" for aim line
        return SavePrefab(root, "Ball");
    }

    // Title ball: look only, no physics
    static GameObject BuildTitleBallPrefab()
    {
        GameObject root = new GameObject("TitleBall");
        BuildBallVisual(root, 0.36f, false, out GameObject model);
        return SavePrefab(root, "TitleBall");
    }

    // Blender cannon under parent, CannonRig wired on rigOwner
    static GameObject BuildCannonVisual(GameObject rigOwner)
    {
        GameObject visual = Child("Visual", rigOwner.transform);
        visual.transform.localRotation = Facing;

        GameObject model = Model("Cannon.fbx", visual.transform);
        Remap(model);   // same material names

        CannonRig rig = rigOwner.AddComponent<CannonRig>();
        rig.barrelPivot = Find(model, "Barrel_Pivot");
        rig.muzzle = Find(model, "Muzzle");
        rig.wheels = new[]
        {
            Find(model, "Wheel_FL"), Find(model, "Wheel_FR"), Find(model, "Wheel_BL"), Find(model, "Wheel_BR")
        };
        rig.ringRenderer = Find(model, "Barrel_Rings").GetComponent<Renderer>();
        rig.modelAnimation = model.GetComponent<Animation>();

        // Muzzle flash sparks
        GameObject flashGo = Child("Muzzle Flash", rigOwner.transform);
        rig.muzzleFlash = BuildSparks(flashGo, 22, 3f, 8f, 0.1f, 0.24f, 24f);
        rig.smokePrefab = smokePrefab;    // Blender smoke puff

        return model;
    }

    static ParticleSystem BuildSparks(GameObject go, int count, float minSpeed, float maxSpeed, float minSize, float maxSize, float coneAngle)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.4f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.42f, 0.10f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = coneAngle;
        shape.radius = 0.12f;

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = M["M_Spark"];
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return ps;
    }

    static GameObject BuildCannonPrefab()
    {
        GameObject root = new GameObject("Cannon");
        root.transform.position = new Vector3(0f, PlayArea.PaddleY, 0f);

        // Carriage catches like a paddle
        BoxCollider carriage = root.AddComponent<BoxCollider>();
        carriage.center = new Vector3(0f, 0.03f, 0f);
        carriage.size = new Vector3(2.2f, 0.72f, 0.8f);

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

        CannonController controller = root.AddComponent<CannonController>();
        BuildCannonVisual(root);
        CannonRig rig = root.GetComponent<CannonRig>();
        controller.rig = rig;

        // Barrel collider on pivot, tilts along
        Vector3 pivot = rig.barrelPivot.position;
        Vector3 muzzle = rig.muzzle.position;
        float length = Vector3.Distance(pivot, muzzle);

        GameObject barrel = new GameObject("Barrel Collider");
        barrel.transform.position = (pivot + muzzle) * 0.5f;
        barrel.transform.rotation = Quaternion.LookRotation(Vector3.forward, muzzle - pivot);
        BoxCollider box = barrel.AddComponent<BoxCollider>();
        box.size = new Vector3(0.62f, length, 0.62f);
        barrel.transform.SetParent(rig.barrelPivot, true);

        Debug.Log("CANNON pivot " + pivot.ToString("0.00") + " muzzle " + muzzle.ToString("0.00") + " (the barrel must point UP: y of muzzle > y of pivot)");

        SetLayer(root, 1);   // "TransparentFX" for aim line
        return SavePrefab(root, "Cannon");
    }

    // Plaque labels: front task, back fact (upside down)
    static void PlaqueLabels(Transform plaque, out Label3D front, out Label3D back)
    {
        float s = PlayArea.BrickScale;

        front = Label(plaque, "Label Front", "7 × 8", 0.30f * s, Ink,
            plaque.position + Vector3.back * 0.045f * s, Quaternion.identity, 1f, 1.06f * s);

        back = Label(plaque, "Label Back", "7 × 8 = 56", 0.23f * s, InfoBlue,
            plaque.position + Vector3.forward * 0.045f * s, Quaternion.Euler(180f, 0f, 0f), 1f, 1.08f * s);
    }

    static GameObject BuildBrickPrefab(GameObject burstPrefab)
    {
        GameObject root = new GameObject("Brick");

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(PlayArea.BrickWidth, PlayArea.BrickHeight, 0.8f);
        col.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(SettingsDir + "/PM_Bouncy.asset");

        Brick brick = root.AddComponent<Brick>();

        GameObject visual = Child("Visual", root.transform);
        visual.transform.localRotation = Facing;
        visual.transform.localScale = Vector3.one * PlayArea.BrickScale;

        GameObject model = Model("Brick.fbx", visual.transform);
        Remap(model, "M_Brick_Task_Sandstone", "M_Brick_Sandstone", "M_Plaque", "M_Plaque");

        brick.modelAnimation = model.GetComponent<Animation>();
        brick.bodyRenderer = Find(model, "B_Brick").GetComponent<Renderer>();
        brick.burstPrefab = burstPrefab;

        PlaqueLabels(Find(model, "B_Plaque"), out brick.frontLabel, out brick.backLabel);

        // Wall drop: BlenderMotion copies "Drop" empty onto "Visual"
        GameObject dropDriver = Child("Drop Driver", root.transform);
        dropDriver.transform.localRotation = Facing;
        dropDriver.transform.localScale = Vector3.one * PlayArea.BrickScale;
        GameObject dropModel = Model("BrickDrop.fbx", dropDriver.transform);

        BlenderMotion drop = root.AddComponent<BlenderMotion>();
        drop.driverAnimation = dropModel.GetComponent<Animation>();
        drop.driver = Find(dropModel, "Brick_Drop");
        drop.target = visual.transform;
        drop.clipName = "Drop";
        brick.dropIn = drop;
        brick.landDustPrefab = dustPrefab;                      // landing dust

        // Aim outline: four glowing bars (works with tilted camera)
        GameObject frame = Child("Aim Frame", root.transform);
        const float bar = 0.07f;
        const float gap = 0.02f;
        const float depth = 0.84f;
        float w = PlayArea.BrickWidth + 2f * (gap + bar);
        float h = PlayArea.BrickHeight + 2f * gap;
        float x = PlayArea.BrickWidth * 0.5f + gap + bar * 0.5f;
        float y = PlayArea.BrickHeight * 0.5f + gap + bar * 0.5f;
        Block("Top", frame.transform, new Vector3(0f, y, 0f), new Vector3(w, bar, depth), "M_AimFrame");
        Block("Bottom", frame.transform, new Vector3(0f, -y, 0f), new Vector3(w, bar, depth), "M_AimFrame");
        Block("Left", frame.transform, new Vector3(-x, 0f, 0f), new Vector3(bar, h, depth), "M_AimFrame");
        Block("Right", frame.transform, new Vector3(x, 0f, 0f), new Vector3(bar, h, depth), "M_AimFrame");
        NoShadows(frame);
        frame.SetActive(false);
        brick.aimFrame = frame;

        return SavePrefab(root, "Brick");
    }

    static GameObject BuildBurstPrefab()
    {
        GameObject root = new GameObject("BrickBurst");
        BrickBurst burst = root.AddComponent<BrickBurst>();

        GameObject visual = Child("Visual", root.transform);
        visual.transform.localRotation = Facing;
        visual.transform.localScale = Vector3.one * PlayArea.BrickScale;

        GameObject model = Model("BrickBurst.fbx", visual.transform);
        Remap(model,
            "M_Brick_Task_Sandstone", "M_Brick_Sandstone",
            "M_Brick_Inner", "M_BrickInner",
            "M_Plaque", "M_Plaque",
            "M_Shockwave", "M_Shockwave");

        burst.modelAnimation = model.GetComponent<Animation>();

        // Fragments + outer material slots
        List<Renderer> fragments = new List<Renderer>();
        List<int> outer = new List<int>();
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.name.StartsWith("A_Fragment_"))
                continue;

            int slot = System.Array.IndexOf(r.sharedMaterials, M["M_Brick_Sandstone"]);
            fragments.Add(r);
            outer.Add(slot);
        }
        burst.fragmentRenderers = fragments.ToArray();
        burst.outerSlots = outer.ToArray();

        PlaqueLabels(Find(model, "A_Plaque"), out burst.frontLabel, out burst.backLabel);

        // Fact on Blender-animated anchor, local values
        Transform anchor = Find(model, "Fact_Anchor");
        Label3D fact = Label(null, "Fact", "7 × 8 = 56", 0.5f, new Color(1f, 0.50f, 0.12f),
            Vector3.zero, Quaternion.identity, 1.7f, 3.2f);
        fact.transform.SetParent(anchor, false);
        fact.transform.localPosition = Vector3.zero;
        fact.transform.localRotation = Quaternion.Inverse(anchor.rotation);
        fact.transform.localScale = Vector3.one;
        burst.factLabel = fact;

        Transform shock = Find(model, "A_Shockwave");
        burst.shockwaveRenderer = shock.GetComponent<Renderer>();
        NoShadows(shock.gameObject);

        // Orange flash light
        GameObject lightGo = Child("Flash", root.transform);
        lightGo.transform.localPosition = new Vector3(0f, 0f, -1.1f);
        Light flash = lightGo.AddComponent<Light>();
        flash.type = LightType.Point;
        flash.color = new Color(1f, 0.45f, 0.12f);
        flash.range = 7f;
        flash.intensity = 0f;
        flash.shadows = LightShadows.None;
        burst.flash = flash;

        return SavePrefab(root, "BrickBurst");
    }

    static GameObject BuildPowerUpPrefab()
    {
        GameObject root = new GameObject("PowerUp");
        PowerUp powerUp = root.AddComponent<PowerUp>();

        GameObject visual = Child("Visual", root.transform);
        visual.transform.localRotation = Facing;
        visual.transform.localScale = Vector3.one * 1.9f;   // Blender crate 0.5 units, big on purpose

        GameObject model = Model("Crate.fbx", visual.transform);
        Remap(model);
        powerUp.modelAnimation = model.GetComponent<Animation>();

        // Emblems on body (lid flies off)
        Renderer renderer = Find(model, "Crate_Body").GetComponent<Renderer>();
        if (renderer == null)
            renderer = model.GetComponentInChildren<Renderer>();
        powerUp.glowRenderer = renderer;
        powerUp.glowSlot = Mathf.Max(0, System.Array.IndexOf(renderer.sharedMaterials, M["M_CrateGlow"]));

        powerUp.label = Label(root.transform, "Label", "×3", 0.3f, Color.white,
            root.transform.position + Vector3.back * 0.52f, Quaternion.identity, 1.6f, 0.78f);

        NoShadows(root);
        return SavePrefab(root, "PowerUp");
    }

    // One-shot Blender effect (JuiceEffect), optional start glow
    static GameObject BuildEffectPrefab(string name, string file, string clip, float lifetime, float scale,
        Color glow, float glowTime)
    {
        GameObject root = new GameObject(name);
        JuiceEffect effect = root.AddComponent<JuiceEffect>();

        GameObject visual = Child("Visual", root.transform);
        visual.transform.localRotation = Facing;
        visual.transform.localScale = Vector3.one * scale;

        GameObject model = Model(file, visual.transform);
        Remap(model);   // same material names

        effect.modelAnimation = model.GetComponent<Animation>();
        effect.clipName = clip;
        effect.lifetime = lifetime;
        effect.glowColor = glow;
        effect.glowTime = glowTime;
        effect.glowRenderers = glowTime > 0f ? model.GetComponentsInChildren<Renderer>(true) : new Renderer[0];

        NoShadows(root);
        return SavePrefab(root, name);
    }

    // --- Shared scene parts ---

    static VolumeProfile BuildPostFx()
    {
        string path = SettingsDir + "/PostFX_NumberCannon.asset";
        AssetDatabase.DeleteAsset(path);

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        // Bloom for values > 1
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.value = 0.8f;
        bloom.threshold.value = 1.0f;
        bloom.scatter.value = 0.62f;
        AssetDatabase.AddObjectToAsset(bloom, profile);

        Vignette vignette = profile.Add<Vignette>(true);
        vignette.intensity.value = 0.24f;
        vignette.smoothness.value = 0.45f;
        AssetDatabase.AddObjectToAsset(vignette, profile);

        // Neutral tonemapping keeps Blender colours
        Tonemapping tonemapping = profile.Add<Tonemapping>(true);
        tonemapping.mode.value = TonemappingMode.Neutral;
        AssetDatabase.AddObjectToAsset(tonemapping, profile);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    // Tilted perspective camera under CameraRig
    static Camera BuildCamera(bool fitPlayField, float distance, float pitch)
    {
        GameObject rigGO = new GameObject("Camera Rig");
        CameraRig rig = rigGO.AddComponent<CameraRig>();
        rig.target = Vector3.zero;
        rig.distance = distance;
        rig.pitch = pitch;
        rig.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
        rig.transform.position = -(rig.transform.rotation * Vector3.forward) * distance;

        GameObject camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        camGO.transform.SetParent(rigGO.transform, false);

        Camera cam = camGO.AddComponent<Camera>();
        cam.orthographic = false;
        cam.fieldOfView = 2f * Mathf.Atan(5.4f / distance) * Mathf.Rad2Deg;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.07f, 0.20f);
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 150f;
        cam.allowHDR = true;

        camGO.AddComponent<AudioListener>();
        if (fitPlayField)
            camGO.AddComponent<CameraFit>();
        camGO.AddComponent<CameraShake>();

        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;

        return cam;
    }

    static void BuildLights(VolumeProfile postFx)
    {
        // Warm key light, upper left
        GameObject keyGO = new GameObject("Key Light");
        Light key = keyGO.AddComponent<Light>();
        key.type = LightType.Directional;
        key.color = new Color(1f, 0.90f, 0.78f);
        key.intensity = 1.25f;
        key.shadows = LightShadows.Soft;
        key.shadowStrength = 0.7f;
        keyGO.transform.rotation = Quaternion.Euler(38f, -32f, 0f);

        // Cool moonlight fill
        GameObject fillGO = new GameObject("Fill Light");
        Light fill = fillGO.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(0.56f, 0.62f, 1f);
        fill.intensity = 0.55f;
        fill.shadows = LightShadows.None;
        fillGO.transform.rotation = Quaternion.Euler(20f, 42f, 0f);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.27f, 0.42f);

        GameObject fxGO = new GameObject("Post FX");
        Volume volume = fxGO.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = postFx;
    }

    // Background depth layers (render_layers.py): material, distance, overscan
    static void BuildBackdropLayers(params (string material, float distance, float overscan)[] entries)
    {
        GameObject root = new GameObject("Backdrop Layers");
        BackdropLayers layers = root.AddComponent<BackdropLayers>();
        layers.layers = new BackdropLayers.Layer[entries.Length];

        for (int i = 0; i < entries.Length; i++)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = entries[i].material.Replace("M_Layer_", "Layer ");
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(root.transform, false);
            quad.transform.position = new Vector3(0f, 0f, entries[i].distance - 15f);
            quad.transform.localScale = new Vector3(entries[i].distance * 1.2f, entries[i].distance * 0.675f, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = M[entries[i].material];
            NoShadows(quad);

            layers.layers[i] = new BackdropLayers.Layer
            {
                quad = quad.transform,
                distance = entries[i].distance,
                overscan = entries[i].overscan
            };
        }
    }

    static GameObject Block(string name, Transform parent, Vector3 position, Vector3 size, string material)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        Object.DestroyImmediate(cube.GetComponent<Collider>());
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = position;
        cube.transform.localScale = size;
        cube.GetComponent<Renderer>().sharedMaterial = M[material];
        return cube;
    }

    static void Wall(string name, Transform parent, Vector3 position, Vector3 size)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = position;

        BoxCollider col = wall.AddComponent<BoxCollider>();
        col.size = size;
        col.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(SettingsDir + "/PM_Bouncy.asset");
    }

    static void Torch(Transform parent, Vector3 position)
    {
        GameObject torch = Child("Torch", parent);
        torch.transform.position = position;

        GameObject visual = Child("Visual", torch.transform);
        visual.transform.localRotation = Facing;
        GameObject model = Model("Torch.fbx", visual.transform);
        Remap(model);

        // Torch height ~1.1 units
        Bounds bounds = new Bounds(torch.transform.position, Vector3.zero);
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            bounds.Encapsulate(r.bounds);
        float scale = 1.1f / Mathf.Max(0.01f, bounds.size.y);
        visual.transform.localScale = Vector3.one * scale;
        NoShadows(torch);

        GameObject lightGo = Child("Glow", torch.transform);
        lightGo.transform.localPosition = new Vector3(0f, 0.9f, -0.8f);
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.42f, 0.10f);
        light.intensity = 2.2f;
        light.range = 4f;
        light.shadows = LightShadows.None;
    }

    // --- Game scene ---

    static void BuildGameScene(GameObject ballPrefab, GameObject cannonPrefab, GameObject brickPrefab,
        GameObject powerUpPrefab, VolumeProfile postFx)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Slightly above, 8° down
        Camera gameCam = BuildCamera(true, 16f, 8f);
        BuildLights(postFx);

        // Skyline, 3 depth layers
        BuildBackdropLayers(
            ("M_Layer_Sky", 75f, 1.15f),
            ("M_Layer_Far", 50f, 1.15f),
            ("M_Layer_Near", 34f, 1.15f));

        // --- Play field ---
        GameObject play = new GameObject("Play Area");

        float hw = PlayArea.HalfWidth;
        float hh = PlayArea.HalfHeight;
        float t = PlayArea.WallThickness;

        // Invisible walls, no bottom
        Wall("Wall Left", play.transform, new Vector3(-hw - t * 0.5f, 0f, 0f), new Vector3(t, PlayArea.Height + 3f, 2f));
        Wall("Wall Right", play.transform, new Vector3(hw + t * 0.5f, 0f, 0f), new Vector3(t, PlayArea.Height + 3f, 2f));
        Wall("Wall Top", play.transform, new Vector3(0f, hh + t * 0.5f, 0f), new Vector3(PlayArea.Width + 2f, t, 2f));

        // Fortress frame, deeper than the field for 3D look
        Block("Tower Left", play.transform, new Vector3(-hw - 1.3f, 0f, 0.4f), new Vector3(2.6f, 13f, 2.6f), "M_Stone_Tower");
        Block("Tower Right", play.transform, new Vector3(hw + 1.3f, 0f, 0.4f), new Vector3(2.6f, 13f, 2.6f), "M_Stone_Tower");
        Block("Lintel", play.transform, new Vector3(0f, hh + 1f, 0.4f), new Vector3(PlayArea.Width + 5.2f, 2f, 2.6f), "M_Stone_Wide");
        Block("Parapet", play.transform, new Vector3(0f, PlayArea.FloorY - 1f, 0.4f), new Vector3(PlayArea.Width + 5.2f, 2f, 3.0f), "M_Stone_Wide");

        Torch(play.transform, new Vector3(-hw - 0.62f, -2.9f, -1.0f));
        Torch(play.transform, new Vector3(hw + 0.62f, -2.9f, -1.0f));

        // --- Game logic ---
        GameObject game = new GameObject("Game");

        GameObject managerGO = Child("Game Manager", game.transform);
        GameManager manager = managerGO.AddComponent<GameManager>();
        managerGO.AddComponent<AudioManager>();

        GameObject levelGO = Child("Level", game.transform);
        GameObject bricks = Child("Bricks", levelGO.transform);
        LevelBuilder level = levelGO.AddComponent<LevelBuilder>();
        level.brickPrefab = brickPrefab;
        level.brickMaterials = brickMaterials;
        level.brickParent = bricks.transform;

        GameObject cannon = (GameObject)PrefabUtility.InstantiatePrefab(cannonPrefab);
        cannon.transform.SetParent(game.transform, false);
        cannon.transform.position = new Vector3(0f, PlayArea.PaddleY, 0f);

        // Camera follows the cannon
        CameraRig cameraRig = gameCam.GetComponentInParent<CameraRig>();
        cameraRig.follow = cannon.transform;
        cameraRig.followFactor = new Vector2(0.1f, 0f);

        GameObject ball = (GameObject)PrefabUtility.InstantiatePrefab(ballPrefab);
        ball.transform.SetParent(game.transform, false);
        ball.transform.position = new Vector3(0f, PlayArea.PaddleY + 1.5f, 0f);

        GameObject aimGO = Child("Aim Line", game.transform);
        AimLine aim = aimGO.AddComponent<AimLine>();
        aim.dotMaterial = M["M_AimDot"];

        Child("HUD", game.transform).AddComponent<HUD>();
        Child("Results Screen", game.transform).AddComponent<ResultsScreen>();
        Child("Pause Menu", game.transform).AddComponent<PauseMenu>();

        manager.ball = ball.GetComponent<BallController>();
        manager.cannon = cannon.GetComponent<CannonController>();
        manager.level = level;
        manager.aimLine = aim;
        manager.ballPrefab = ballPrefab;
        manager.powerUpPrefab = powerUpPrefab;
        manager.dustPrefab = dustPrefab;

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Scene saved: " + EditorSceneManager.SaveScene(scene, GameScene) + " -> " + GameScene);
    }

    // --- Title scene ---

    static void BuildTitleScene(GameObject titleBallPrefab, GameObject burstPrefab, VolumeProfile postFx)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Tilted camera, moved by TitleMenu
        BuildCamera(false, 15f, 6f);
        BuildLights(postFx);

        // Title picture, 5 depth layers (logo in front)
        BuildBackdropLayers(
            ("M_Layer_Sky", 75f, 1.08f),     // less overscan keeps the moon in view
            ("M_Layer_Far", 50f, 1.08f),
            ("M_Layer_Near", 34f, 1.08f),
            ("M_Layer_TitleFrame", 15.8f, 1.04f),
            ("M_Layer_TitleLogo", 12f, 1.04f));

        GameObject audio = new GameObject("Audio");
        audio.AddComponent<AudioManager>();

        // --- Cannon on battlements ---
        GameObject cannon = new GameObject("Title Cannon");
        cannon.transform.position = new Vector3(-4.7f, -2.72f, -0.4f);
        cannon.transform.localScale = Vector3.one * 1.5f;
        BuildCannonVisual(cannon);
        CannonRig rig = cannon.GetComponent<CannonRig>();

        // --- Stone buttons ---
        string[] names = { "PLAY", "SETTINGS", "QUIT" };
        float[] heights = { 0.95f, -0.45f, -1.85f };
        Transform[] buttons = new Transform[names.Length];

        for (int i = 0; i < names.Length; i++)
        {
            GameObject button = new GameObject("Button " + names[i]);
            button.transform.position = new Vector3(0f, heights[i], 0f);

            GameObject visual = Child("Visual", button.transform);
            visual.transform.localRotation = Facing;
            visual.transform.localScale = Vector3.one * 0.8f;

            GameObject model = Model("MenuButton.fbx", visual.transform);
            Remap(model, "M_ButtonStone", "M_ButtonStone");

            Label(button.transform, "Label", names[i], 0.42f, Ink,
                button.transform.position + Vector3.back * 0.2f, Quaternion.identity, 1f, 3.0f);

            buttons[i] = button.transform;
        }

        // --- Menu logic ---
        GameObject menuGO = new GameObject("Title Menu");
        TitleMenu menu = menuGO.AddComponent<TitleMenu>();
        menu.cannon = rig;
        menu.buttons = buttons;
        menu.ballPrefab = titleBallPrefab;
        menu.dotMaterial = M["M_AimDot"];
        menu.burstPrefab = burstPrefab;            // explodes like a brick
        menu.buttonMaterial = M["M_ButtonStone"];

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Scene saved: " + EditorSceneManager.SaveScene(scene, TitleScene) + " -> " + TitleScene);
    }

    // --- Clean up ---

    // Remove replaced whitelabel assets
    static void RemoveWhitelabelLeftovers()
    {
        string[] old =
        {
            PrefabDir + "/Paddle.prefab",
            PrefabDir + "/Brick_1.prefab", PrefabDir + "/Brick_2.prefab", PrefabDir + "/Brick_3.prefab",
            PrefabDir + "/Brick_4.prefab", PrefabDir + "/Brick_5.prefab",
            MaterialDir + "/M_Paddle.mat", MaterialDir + "/M_Ball.mat", MaterialDir + "/M_Wall.mat",
            MaterialDir + "/M_Backdrop.mat", MaterialDir + "/M_Burst.mat", MaterialDir + "/M_Trail.mat",
            MaterialDir + "/M_Backdrop_Game.mat", MaterialDir + "/M_Backdrop_Title.mat",   // replaced by depth layers
            MaterialDir + "/M_Brick_1.mat", MaterialDir + "/M_Brick_2.mat", MaterialDir + "/M_Brick_3.mat",
            MaterialDir + "/M_Brick_4.mat", MaterialDir + "/M_Brick_5.mat",
            SettingsDir + "/PostFX_Profile.asset",
            Root + "/Audio"
        };

        foreach (string path in old)
            if (AssetDatabase.LoadMainAssetAtPath(path) != null || AssetDatabase.IsValidFolder(path))
                AssetDatabase.DeleteAsset(path);
    }
}
