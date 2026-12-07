using UnityEngine;

/// <summary>
/// The moving parts of the Blender cannon model. It knows how to
///   - tilt the barrel (aiming),
///   - turn the wheels when the cannon rolls,
///   - play the "Fire" and "Catch" animations that were made in Blender,
///   - let the ember rings glow hotter during a streak,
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

        if (muzzleFlash != null)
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
        recoil = distance * transform.lossyScale.x;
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

        // Ember rings.
        if (ringRenderer != null && !Mathf.Approximately(heat, heatShown))
        {
            heatShown = Mathf.MoveTowards(heatShown < 0f ? heat : heatShown, heat, Time.deltaTime * 1.5f);
            ringRenderer.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", Color.Lerp(coldGlow, hotGlow, heatShown));
            ringRenderer.SetPropertyBlock(block);
        }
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
