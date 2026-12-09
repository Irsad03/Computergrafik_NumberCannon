using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The big blast of a cannon shot, on top of what CannonRig.PlayFire already
/// does (fire animation, sparks, Blender smoke puff):
///
///   fireball ..... glowing orange balls burst out of the muzzle (bloom)
///   smoke ........ a heavy cloud of smoke balls that swells, curls, rises
///                  and shrinks away
///   ground dust .. smoke rolling sideways along the parapet under the wheels
///   light ........ a flickering point light that lights up the cannon and
///                  the stone buttons for a moment
///   echo puffs ... more Blender puffs right after the first one
///   trail ........ small smoke balls behind the flying cannonball (Trail)
///
/// Everything is built in code, so it needs no extra assets. "power" scales
/// all of it: 1 = a normal shot, 2 = the dramatic title screen shot.
/// </summary>
[RequireComponent(typeof(CannonRig))]
public class MuzzleBlast : MonoBehaviour
{
    [Header("Materials (optional, found automatically)")]
    [Tooltip("Lit material of the smoke balls. Empty = the Blender smoke material, or a grey copy of the cannon material.")]
    public Material smokeMaterial;
    [Tooltip("Glowing material of the fireball (the dotted line). Empty = the smoke material, glowing.")]
    public Material fireMaterial;

    [Header("Smoke cloud")]
    public Color smokeColor = new Color(0.62f, 0.60f, 0.74f);
    public int smokeCount = 26;
    public Vector2 smokeSpeed = new Vector2(1.5f, 5f);
    public Vector2 smokeSize = new Vector2(0.35f, 0.9f);
    public Vector2 smokeLifetime = new Vector2(1.0f, 1.9f);
    [Tooltip("Opening angle of the smoke cone, in degrees.")]
    public float smokeSpread = 26f;
    [Tooltip("How quickly the smoke slows down (air resistance).")]
    public float smokeDrag = 3.2f;
    [Tooltip("Negative = the smoke rises.")]
    public float smokeGravity = -0.06f;
    [Tooltip("Depth of the cloud around the muzzle (positive = behind). Behind keeps a flying ball visible.")]
    public Vector2 smokeDepth = new Vector2(-0.5f, 0.4f);
    public int dustCount = 14;

    [Header("Fireball")]
    public int fireCount = 10;
    [ColorUsage(false, true)]
    public Color fireColor = new Color(5f, 1.9f, 0.4f);

    [Header("Light")]
    public Color lightColor = new Color(1f, 0.62f, 0.28f);
    public float lightIntensity = 14f;
    public float lightRange = 9f;
    [Tooltip("Seconds until the flash light is gone.")]
    public float lightTime = 0.35f;

    [Header("Echo puffs (Blender smoke, needs CannonRig.smokePrefab)")]
    public float[] echoDelays = { 0.06f, 0.15f };
    public float[] echoScales = { 1.35f, 1.0f };

    CannonRig rig;
    ParticleSystem smoke;
    ParticleSystem fire;
    Light flashLight;
    float lightAge = float.MaxValue;
    float lightPeak;
    bool built;

    /// <summary>The blast of this cannon; added on first use.</summary>
    public static MuzzleBlast On(CannonRig rig)
    {
        MuzzleBlast blast = rig.GetComponent<MuzzleBlast>();
        return blast != null ? blast : rig.gameObject.AddComponent<MuzzleBlast>();
    }

    float Scale
    {
        get { return transform.lossyScale.x; }
    }

    void Awake()
    {
        rig = GetComponent<CannonRig>();
    }

    /// <summary>Built on first use, so the materials can still be set after AddComponent.</summary>
    void Build()
    {
        if (built)
            return;
        built = true;

        Mesh ball = BallMesh();
        Material smokeMat = SmokeMaterial();
        smoke = CreateSystem("Blast Smoke", smokeMat, ball, smokeGravity, smokeDrag, true,
            new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.12f, 1f), new Keyframe(0.7f, 0.85f), new Keyframe(1f, 0f)));
        fire = CreateSystem("Blast Fire", FireMaterial(smokeMat), ball, 0f, 6f, false,
            new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));

        GameObject lightGO = new GameObject("Blast Light");
        lightGO.transform.SetParent(transform, false);
        flashLight = lightGO.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = lightColor;
        flashLight.shadows = LightShadows.None;
        flashLight.enabled = false;
    }

    // =====================================================================
    //  THE BLAST
    // =====================================================================

    public void Fire(float power)
    {
        power *= Juice.Capped(1.3f);   // Settings > Effects (Off = no blast at all)
        if (power <= 0f)
            return;
        Build();

        Vector3 muzzle = rig.MuzzlePosition;
        Vector3 aim = rig.AimDirection;
        float s = Scale;

        // Fireball: a little in front of the barrel, so it glows over the mouth.
        int fireBalls = Mathf.RoundToInt(fireCount * power);
        for (int i = 0; i < fireBalls; i++)
        {
            Vector3 dir = Cone(aim, 18f);
            Emit(fire, muzzle + Vector3.back * 0.35f * s + dir * Random.Range(0f, 0.25f) * s,
                dir * Random.Range(3f, 9f) * s, Random.Range(0.25f, 0.55f) * s, Random.Range(0.12f, 0.24f));
        }

        // Smoke cloud, spread in depth (see smokeDepth).
        int smokeBalls = Mathf.RoundToInt(smokeCount * power);
        for (int i = 0; i < smokeBalls; i++)
        {
            Vector3 dir = Cone(aim, smokeSpread);
            Vector3 depth = Vector3.forward * Random.Range(smokeDepth.x, smokeDepth.y) * s;
            Emit(smoke, muzzle + depth + dir * Random.Range(0f, 0.35f) * s,
                dir * Random.Range(smokeSpeed.x, smokeSpeed.y) * s,
                Random.Range(smokeSize.x, smokeSize.y) * s, Random.Range(smokeLifetime.x, smokeLifetime.y));
        }

        // Ground dust: the blast pushes smoke sideways along the parapet.
        Vector3 ground = transform.position + Vector3.up * 0.15f * s;
        int dust = Mathf.RoundToInt(dustCount * power);
        for (int i = 0; i < dust; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            Vector3 velocity = new Vector3(side * Random.Range(1.2f, 3.4f), Random.Range(0.2f, 0.9f), Random.Range(-0.4f, 0.4f)) * s;
            Vector3 offset = new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.3f, 0.3f)) * s;
            Emit(smoke, ground + offset, velocity, Random.Range(0.3f, 0.6f) * s, Random.Range(0.7f, 1.2f));
        }

        // More sparks than a normal shot.
        if (rig.muzzleFlash != null && power > 1f)
            rig.muzzleFlash.Emit(Mathf.RoundToInt(20f * (power - 1f)));

        // Flash light, slightly in front of the muzzle so it lights the cannon and the buttons.
        flashLight.transform.position = muzzle + aim * 0.5f * s + Vector3.back * 1.2f;
        flashLight.range = lightRange * s;
        lightPeak = lightIntensity * power;
        lightAge = 0f;

        StartCoroutine(EchoPuffs());
    }

    /// <summary>A small smoke ball behind a flying cannonball.</summary>
    public void Trail(Vector3 position)
    {
        Build();
        float s = Scale;
        Vector3 drift = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.1f, 0.5f), 0f) * s;
        Emit(smoke, position, drift, Random.Range(0.14f, 0.26f) * s, Random.Range(0.45f, 0.8f));
    }

    IEnumerator EchoPuffs()
    {
        if (rig.smokePrefab == null)
            yield break;

        for (int i = 0; i < echoDelays.Length; i++)
        {
            yield return new WaitForSeconds(echoDelays[i]);

            float s = Scale;
            Vector3 aim = rig.AimDirection;
            float size = i < echoScales.Length ? echoScales[i] : 1f;
            JuiceEffect.Spawn(rig.smokePrefab, rig.MuzzlePosition + aim * (0.5f + 0.45f * i) * s + Vector3.forward * 0.6f * s,
                Quaternion.FromToRotation(Vector3.up, aim), s * size);
        }
    }

    void Update()
    {
        if (!built || lightAge > lightTime)
        {
            if (flashLight != null)
                flashLight.enabled = false;
            return;
        }

        // Scaled time: during a freeze frame the flash stays bright.
        lightAge += Time.deltaTime;
        float k = 1f - Mathf.Clamp01(lightAge / lightTime);
        float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 40f, 0f);
        flashLight.intensity = lightPeak * k * k * flicker;
        flashLight.enabled = k > 0f;
    }

    // =====================================================================
    //  BUILDING BLOCKS
    // =====================================================================

    static void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, float size, float lifetime)
    {
        ParticleSystem.EmitParams p = new ParticleSystem.EmitParams
        {
            position = position,
            velocity = velocity,
            startSize = size,
            startLifetime = lifetime,
            rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f))
        };
        ps.Emit(p, 1);
    }

    /// <summary>A direction around "axis", spread mostly in the picture plane.</summary>
    static Vector3 Cone(Vector3 axis, float angle)
    {
        Vector3 dir = Quaternion.AngleAxis(Random.Range(-angle, angle), Vector3.forward) * axis;
        dir += Random.insideUnitSphere * 0.15f;
        return dir.normalized;
    }

    /// <summary>A particle system that only emits by code and draws 3D balls (the look of the Blender smoke).</summary>
    ParticleSystem CreateSystem(string name, Material material, Mesh mesh, float gravity, float drag, bool curl, AnimationCurve size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;                   // stays alive; it only emits when Emit is called
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;   // sizes are given in world units
        main.startRotation3D = true;
        main.gravityModifier = gravity;
        main.maxParticles = 600;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, size);

        // Air resistance: fast at the muzzle, then the cloud hangs in the air.
        ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 100f;
        limit.dampen = 0f;
        limit.drag = drag;
        limit.multiplyDragByParticleSize = false;
        limit.multiplyDragByParticleVelocity = false;

        if (curl)
        {
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.3f;
            noise.damping = true;
        }

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = mesh;
        renderer.sharedMaterial = material;
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        ps.Play();
        return ps;
    }

    /// <summary>The ball mesh of the Blender smoke, or a sphere.</summary>
    Mesh BallMesh()
    {
        if (rig.smokePrefab != null)
        {
            MeshFilter filter = rig.smokePrefab.GetComponentInChildren<MeshFilter>(true);
            if (filter != null && filter.sharedMesh != null)
                return filter.sharedMesh;
        }

        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Mesh mesh = sphere.GetComponent<MeshFilter>().sharedMesh;
        Destroy(sphere);
        return mesh;
    }

    Material SmokeMaterial()
    {
        if (smokeMaterial != null)
            return smokeMaterial;

        if (rig.smokePrefab != null)
        {
            Renderer r = rig.smokePrefab.GetComponentInChildren<Renderer>(true);
            if (r != null && r.sharedMaterial != null)
                return r.sharedMaterial;
        }

        // A grey copy of the cannon's own (lit) material: always part of the build.
        Renderer cannonRenderer = GetComponentInChildren<MeshRenderer>(true);
        Material source = cannonRenderer != null ? cannonRenderer.sharedMaterial : null;
        Material mat = source != null
            ? new Material(source)
            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.name = "Blast Smoke (runtime)";
        mat.SetTexture("_BaseMap", null);
        mat.SetColor("_BaseColor", smokeColor);
        mat.SetFloat("_Smoothness", 0.05f);
        mat.SetFloat("_Metallic", 0f);
        mat.DisableKeyword("_EMISSION");
        mat.DisableKeyword("_METALLICSPECGLOSSMAP");
        mat.DisableKeyword("_NORMALMAP");
        return mat;
    }

    Material FireMaterial(Material smokeMat)
    {
        if (fireMaterial != null)
        {
            // A brighter copy, so the fireball blooms more than the dotted line.
            Material bright = new Material(fireMaterial) { name = "Blast Fire (runtime)" };
            bright.SetColor("_BaseColor", fireColor);
            return bright;
        }

        // Fallback: the smoke material, glowing.
        Material mat = new Material(smokeMat) { name = "Blast Fire (runtime)" };
        mat.SetColor("_BaseColor", Color.black);
        mat.SetColor("_EmissionColor", fireColor);
        mat.EnableKeyword("_EMISSION");
        return mat;
    }
}
