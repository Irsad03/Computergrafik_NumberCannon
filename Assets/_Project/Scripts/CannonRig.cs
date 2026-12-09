using UnityEngine;

/// <summary>
/// The moving parts of the Blender cannon model. It knows how to
///   - tilt the barrel (aiming),
///   - turn the wheels when the cannon rolls,
///   - play the "Fire" and "Catch" animations that were made in Blender,
///   - let the ember rings glow hotter during a streak; from a streak of 2
///     the math runes light up, the fuse sparks and the barrel glows red,
///     from 3 flames lick out of the heat vents (all made in Blender, see
///     BlenderSource/scripts/build_cannon.py),
///   - show the attachment of the active power-up (Attach_Scatter, _Slow,
///     _Aim, _Hot) with a little pop,
///   - kick the cannon body back on a shot (recoil on a spring, the
///     wheels roll along) and stretch it for a moment.
///
/// It is used twice: by the cannon in the game (CannonController) and by the
/// cannon on the title screen (TitleMenu), so both behave the same way.
///
/// The references are filled in automatically by the setup script. They point
/// at objects inside the imported model: Barrel_Pivot, Muzzle, Wheel_*,
/// Barrel_Rings.
/// </summary>
public class CannonRig : MonoBehaviour
{
    [Header("Parts of the model")]
    public Transform barrelPivot;
    public Transform muzzle;
    public Transform[] wheels;
    public Renderer ringRenderer;
    public Animation modelAnimation;

    [Tooltip("Sparks and smoke at the muzzle when the cannon fires.")]
    public ParticleSystem muzzleFlash;

    [Tooltip("Blender smoke puff (Smoke.prefab, clip \"Puff\") that shoots out of the muzzle.")]
    public GameObject smokePrefab;

    [Header("Look")]
    [Tooltip("Colour of the rings when the cannon is cold.")]
    [ColorUsage(false, true)]
    public Color coldGlow = new Color(1f, 0.33f, 0.05f) * 1.6f;

    [Tooltip("Colour of the rings at the hottest streak.")]
    [ColorUsage(false, true)]
    public Color hotGlow = new Color(1f, 0.55f, 0.12f) * 7f;

    [Tooltip("Glow of the math runes, the vent slits and the fuse ember at the hottest streak.")]
    [ColorUsage(false, true)]
    public Color runeGlow = new Color(1f, 0.5f, 0.1f) * 6f;

    [Tooltip("Red-hot glow of the iron barrel at the hottest streak.")]
    [ColorUsage(false, true)]
    public Color barrelGlow = new Color(1.1f, 0.16f, 0.03f);

    [Tooltip("Radius of a wheel in units, used to turn it by the right amount.")]
    public float wheelRadius = 0.3f;

    [Header("Recoil")]
    [Tooltip("The part that is pushed back and stretched. Empty = the child \"Visual\".")]
    public Transform body;
    [Tooltip("Spring that pulls the cannon back to its place. Bigger = snappier.")]
    public float recoilStiffness = 140f;
    [Tooltip("Brakes the spring. Smaller = it wobbles longer.")]
    public float recoilDamping = 12f;
    [Tooltip("How much the body is stretched the moment it fires.")]
    public float fireStretch = 0.14f;
    [Tooltip("How quickly the stretch settles.")]
    public float squashSpeed = 14f;

    /// <summary>Tilt of the barrel in degrees. 0 = straight up, positive = to the right.</summary>
    [HideInInspector] public float aimAngle;

    Quaternion pivotRest;        // rotation of the pivot relative to this object, barrel straight up
    Quaternion[] wheelRest;
    float rolled;                // how far the cannon has rolled, in units
    float lastX;
    float heat;
    float heatShown = -1f;
    MaterialPropertyBlock block;

    Vector3 bodyRestPosition;
    Vector3 bodyRestScale;
    Vector3 recoilDirection;     // world space, unit length
    float recoil;                // world units the body is pushed back
    float recoilVelocity;
    float squash;                // < 0 stretched, settles back to 0
    float recoilRolledX;         // part of "rolled" that comes from the recoil
    bool bodyMoving;

    // ---- streak juice and power-up attachments (found by name in the model) ----
    Renderer runeRenderer;
    int runeSlot = -1;
    Renderer barrelRenderer;
    int barrelIronSlot = -1;
    Transform heatVent;
    Transform fuseTip;
    ParticleSystem flames;
    ParticleSystem fuseSparks;
    readonly Transform[] attachments = new Transform[4];
    readonly Vector3[] attachmentScale = new Vector3[4];
    int attachment = -1;
    float attachmentPop = 1f;     // 0 -> 1 while the new attachment pops in

    static readonly string[] AttachmentNames = { "Attach_Scatter", "Attach_Slow", "Attach_Aim", "Attach_Hot" };

    void Awake()
    {
        if (barrelPivot != null)
            pivotRest = Quaternion.Inverse(transform.rotation) * barrelPivot.rotation;

        wheelRest = new Quaternion[wheels != null ? wheels.Length : 0];
        for (int i = 0; i < wheelRest.Length; i++)
            wheelRest[i] = Quaternion.Inverse(transform.rotation) * wheels[i].rotation;

        lastX = transform.position.x;
        block = new MaterialPropertyBlock();

        if (body == null)
            body = transform.Find("Visual");
        if (body != null)
        {
            bodyRestPosition = body.localPosition;
            bodyRestScale = body.localScale;
        }

        if (modelAnimation != null)
            modelAnimation.playAutomatically = false;

        SetUpStreakJuice();
    }

    /// <summary>Finds the new Blender parts and builds the flames and sparks. Every part is optional.</summary>
    void SetUpStreakJuice()
    {
        Transform runes = FindDeep(transform, "Barrel_Runes");
        if (runes != null)
            runeRenderer = runes.GetComponent<Renderer>();
        if (runeRenderer != null)
            runeSlot = OwnGlowSlot(runeRenderer, "M_CannonRune");

        Transform barrel = FindDeep(transform, "Barrel");
        if (barrel != null)
            barrelRenderer = barrel.GetComponent<Renderer>();
        if (barrelRenderer != null)
            barrelIronSlot = OwnGlowSlot(barrelRenderer, "M_CannonIron");

        heatVent = FindDeep(transform, "Heat_Vent");
        fuseTip = FindDeep(transform, "Fuse_Tip");

        Material spark = null;
        if (muzzleFlash != null)
        {
            ParticleSystemRenderer r = muzzleFlash.GetComponent<ParticleSystemRenderer>();
            if (r != null)
                spark = r.sharedMaterial;
        }

        if (heatVent != null && spark != null)
            flames = CreateFlames(heatVent, spark);
        if (fuseTip != null && spark != null)
            fuseSparks = CreateFuseSparks(fuseTip, spark);

        for (int i = 0; i < AttachmentNames.Length; i++)
        {
            attachments[i] = FindDeep(transform, AttachmentNames[i]);
            if (attachments[i] != null)
            {
                attachmentScale[i] = attachments[i].localScale;
                attachments[i].gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// Gives the renderer its own material copies (so other cannons stay cold),
    /// switches emission on for the slot whose material starts with "prefix"
    /// and returns that slot, or -1 if there is none.
    /// </summary>
    static int OwnGlowSlot(Renderer r, string prefix)
    {
        bool found = false;
        foreach (Material m in r.sharedMaterials)
            if (m != null && m.name.StartsWith(prefix))
                found = true;
        if (!found)
            return -1;

        Material[] own = r.materials;
        int slot = -1;
        for (int i = 0; i < own.Length; i++)
        {
            if (own[i] != null && own[i].name.StartsWith(prefix))
            {
                if (slot < 0)
                    slot = i;
                EnableGlow(own[i]);
            }
        }
        return slot;
    }

    static void EnableGlow(Material mat)
    {
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        mat.SetColor("_EmissionColor", Color.black);
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;
        return null;
    }

    /// <summary>
    /// Shows the attachment of a power-up: 0 Scatter Shot, 1 Slow Rebound,
    /// 2 Aim Line, 3 Hot Shot (the order of PowerUpType), -1 = none.
    /// </summary>
    public void SetAttachment(int index)
    {
        if (index < -1 || index >= attachments.Length)
            index = -1;
        if (index == attachment)
            return;

        if (attachment >= 0 && attachments[attachment] != null)
        {
            attachments[attachment].localScale = attachmentScale[attachment];
            attachments[attachment].gameObject.SetActive(false);
        }

        attachment = index;
        attachmentPop = 0f;

        if (attachment >= 0 && attachments[attachment] != null)
        {
            attachments[attachment].gameObject.SetActive(true);
            attachments[attachment].localScale = Vector3.zero;
        }
    }

    /// <summary>Direction the barrel points in, in world space.</summary>
    public Vector3 AimDirection
    {
        get { return transform.rotation * Quaternion.Euler(0f, 0f, -aimAngle) * Vector3.up; }
    }

    /// <summary>The middle of the muzzle opening.</summary>
    public Vector3 MuzzlePosition
    {
        get { return muzzle != null ? muzzle.position : transform.position; }
    }

    /// <summary>Where the barrel is hinged.</summary>
    public Vector3 PivotPosition
    {
        get { return barrelPivot != null ? barrelPivot.position : transform.position; }
    }

    /// <summary>0 = cold, 1 = as hot as it gets.</summary>
    public void SetHeat(float value)
    {
        heat = Mathf.Clamp01(value);
    }

    public void PlayFire()
    {
        PlayClip("Fire");

        // The fuse spits a few sparks: it "lit" the shot.
        if (fuseSparks != null && Juice.ParticlesOn)
            fuseSparks.Emit(Mathf.RoundToInt(10 * Juice.Capped(1.5f)));

        if (muzzleFlash != null && Juice.ParticlesOn)
        {
            // The flash sits at the muzzle and points along the barrel.
            muzzleFlash.transform.position = MuzzlePosition + Vector3.back * 0.3f;
            muzzleFlash.transform.rotation = Quaternion.LookRotation(AimDirection, Vector3.back);
            muzzleFlash.Play();
        }

        // The puff points along the barrel and grows with the cannon (the title cannon is bigger).
        // It sits a little behind the ball, so the ball stays visible in front of the smoke.
        float scale = transform.lossyScale.x;
        JuiceEffect.Spawn(smokePrefab, MuzzlePosition + Vector3.forward * (0.6f * scale),
            Quaternion.FromToRotation(Vector3.up, AimDirection), scale);
    }

    /// <summary>Kicks the body back against the barrel direction; a spring pulls it home.</summary>
    public void Recoil(float distance)
    {
        Vector3 back = -AimDirection;
        recoilDirection = new Vector3(back.x, back.y * 0.3f, 0f).normalized;   // mostly along the ground
        recoil = distance * transform.lossyScale.x * Juice.Capped(1.25f);   // Settings > Effects
        recoilVelocity = 0f;

        squash = -fireStretch;   // stretched for a moment, then it settles
        bodyMoving = true;
    }

    public void PlayCatch()
    {
        PlayClip("Catch");
    }

    void PlayClip(string clipName)
    {
        if (modelAnimation == null || modelAnimation.GetClip(clipName) == null)
            return;

        modelAnimation.Stop();
        modelAnimation.Play(clipName);
    }

    // LateUpdate runs AFTER the animation, so the aim and the wheels always
    // win over whatever the animation clip wrote into these transforms.
    void LateUpdate()
    {
        UpdateBody();

        if (barrelPivot != null)
            barrelPivot.rotation = transform.rotation * Quaternion.Euler(0f, 0f, -aimAngle) * pivotRest;

        // Wheels: rolling distance / radius = angle (in radians).
        float x = transform.position.x;
        rolled += x - lastX;
        lastX = x;

        float degrees = -rolled / Mathf.Max(0.01f, wheelRadius * transform.lossyScale.x) * Mathf.Rad2Deg;
        for (int i = 0; i < wheelRest.Length; i++)
            wheels[i].rotation = transform.rotation * Quaternion.Euler(0f, 0f, degrees) * wheelRest[i];

        // Ember rings, runes and the red-hot barrel.
        if (!Mathf.Approximately(heat, heatShown))
        {
            heatShown = Mathf.MoveTowards(heatShown < 0f ? heat : heatShown, heat, Time.deltaTime * 1.5f);
            ApplyHeat();
        }

        UpdateHeatParticles();
        UpdateAttachmentPop();
    }

    void ApplyHeat()
    {
        if (ringRenderer != null)
        {
            ringRenderer.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", Color.Lerp(coldGlow, hotGlow, heatShown));
            ringRenderer.SetPropertyBlock(block);
        }

        // Runes: dark while cold, they light up from a streak of 2 (heat 0.4).
        if (runeRenderer != null && runeSlot >= 0)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 1f, heatShown));
            runeRenderer.GetPropertyBlock(block, runeSlot);
            block.SetColor("_EmissionColor", runeGlow * k);
            runeRenderer.SetPropertyBlock(block, runeSlot);
        }

        // Barrel: the iron starts to glow red from a streak of 2 and is red hot at 5.
        if (barrelRenderer != null && barrelIronSlot >= 0)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, heatShown));
            barrelRenderer.GetPropertyBlock(block, barrelIronSlot);
            block.SetColor("_EmissionColor", barrelGlow * (k * k * 1.1f));   // gentle at 2-3, red hot at 5
            barrelRenderer.SetPropertyBlock(block, barrelIronSlot);
        }
    }

    /// <summary>Flames from the vents from a streak of 3, fuse sparks from 2. Respects Settings > Effects.</summary>
    void UpdateHeatParticles()
    {
        float strength = Juice.ParticlesOn ? Juice.Capped(1.5f) : 0f;

        if (flames != null)
        {
            ParticleSystem.EmissionModule e = flames.emission;
            e.rateOverTime = heat >= 0.59f ? (14f + 26f * Mathf.InverseLerp(0.6f, 1f, heat)) * strength : 0f;
        }

        if (fuseSparks != null)
        {
            ParticleSystem.EmissionModule e = fuseSparks.emission;
            e.rateOverTime = heat >= 0.39f ? (6f + 18f * Mathf.InverseLerp(0.4f, 1f, heat)) * strength : 0f;
        }
    }

    void UpdateAttachmentPop()
    {
        if (attachment < 0 || attachmentPop >= 1f || attachments[attachment] == null)
            return;

        attachmentPop = Mathf.Min(1f, attachmentPop + Time.deltaTime / 0.35f);

        // overshoot and settle (easeOutBack)
        float t = attachmentPop - 1f;
        float s = 1f + 2.7f * t * t * t + 1.7f * t * t;
        attachments[attachment].localScale = attachmentScale[attachment] * s;
    }

    // ---- particle systems, built in code ------------------------------------

    ParticleSystem CreateFlames(Transform parent, Material material)
    {
        ParticleSystem ps = NewEmitter("Vent Flames", parent, material, 160);

        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.08f));
        main.gravityModifier = -0.35f;   // flames rise

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.06f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.9f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.4f, 0.05f), 0.5f), new GradientColorKey(new Color(0.6f, 0.1f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.15f)));

        ps.Play();
        return ps;
    }

    ParticleSystem CreateFuseSparks(Transform parent, Material material)
    {
        ParticleSystem ps = NewEmitter("Fuse Sparks", parent, material, 80);

        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(1f, 0.55f, 0.15f));
        main.gravityModifier = 0.6f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.02f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        ps.Play();
        return ps;
    }

    /// <summary>An emitter that sits on "parent" and leaves its particles in the world.</summary>
    static ParticleSystem NewEmitter(string name, Transform parent, Material material, int max)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = max;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingFudge = -10f;   // in front of the smoke

        return ps;
    }

    /// <summary>Recoil spring and stretch. Scaled time: a freeze frame holds the pose.</summary>
    void UpdateBody()
    {
        if (body == null || !bodyMoving)
            return;

        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);   // keeps the spring stable on a slow frame

        // damped spring towards 0 (semi-implicit Euler)
        recoilVelocity += (-recoilStiffness * recoil - recoilDamping * recoilVelocity) * dt;
        recoil += recoilVelocity * dt;
        squash = Mathf.Lerp(squash, 0f, 1f - Mathf.Exp(-squashSpeed * dt));

        bool settled = Mathf.Abs(recoil) < 0.0005f && Mathf.Abs(recoilVelocity) < 0.005f
                       && Mathf.Abs(squash) < 0.0005f;
        if (settled)
        {
            recoil = recoilVelocity = squash = 0f;
            bodyMoving = false;
        }

        Vector3 kick = recoilDirection * recoil;
        body.localPosition = bodyRestPosition + transform.InverseTransformVector(kick);
        body.localScale = Vector3.Scale(bodyRestScale, new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f));

        // The wheels roll with the recoil.
        rolled += kick.x - recoilRolledX;
        recoilRolledX = kick.x;
    }
}
