using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Makes a shot feel like a movie moment. Two dials drive everything:
///
///   Tension (0 -> 1, smooth) ... the wind-up before the shot:
///       black cinema bars slide in, the camera zooms in a little,
///       the picture gets darker, more contrast, stronger vignette
///   Punch (jumps to 1, decays) . the blast and the impact:
///       chromatic aberration, lens warp, an exposure flash and the
///       camera zooms out for a moment
///
/// The post effects live in two extra Volumes (built in code) whose WEIGHT is
/// the dial. Unity blends them over the normal post FX of the scene, so the
/// rest values (bloom, vignette, tonemapping) stay untouched.
///
/// SlowMotion: time stops for a moment, then runs slowly and speeds up
/// again - the "bullet time" after the impact.
///
/// Everything respects the effects level (Juice): punches get weaker at
/// "Light", cinema bars and slow motion only run from "Normal" up.
/// </summary>
public class ShotCinematics : MonoBehaviour
{
    [Header("Tension (wind-up)")]
    [Tooltip("Height of each cinema bar, as part of the screen height.")]
    public float letterbox = 0.09f;
    [Tooltip("How much the camera zooms in (part of the field of view).")]
    public float zoomIn = 0.07f;
    [Tooltip("Seconds the tension needs to build up or fade away.")]
    public float tensionTime = 0.22f;
    public float tensionExposure = -0.45f;
    public float tensionContrast = 18f;
    public float tensionSaturation = 15f;
    public float tensionVignette = 0.48f;

    [Header("Punch (blast, impact)")]
    [Tooltip("How much the camera zooms out at a punch (part of the field of view).")]
    public float zoomOut = 0.09f;
    [Tooltip("How quickly a punch fades. Bigger = shorter.")]
    public float punchDecay = 6f;
    [Range(0f, 1f)] public float punchChromatic = 1f;
    [Tooltip("Strength of the lens warp (the sign flips its direction).")]
    [Range(-1f, 1f)] public float punchLensWarp = -0.32f;
    public float punchExposure = 1.3f;
    public float punchSaturation = 25f;

    float tensionTarget;
    float tension;
    float punch;
    Coroutine slowMotion;

    Volume tensionVolume;
    Volume punchVolume;
    RectTransform barTop;
    RectTransform barBottom;
    Camera cam;
    float restFieldOfView;
    bool controlsFieldOfView;

    void Awake()
    {
        tensionVolume = CreateVolume("Shot Tension", 20, profile =>
        {
            ColorAdjustments color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(tensionExposure);
            color.contrast.Override(tensionContrast);
            color.saturation.Override(tensionSaturation);
            profile.Add<Vignette>().intensity.Override(tensionVignette);
            profile.Add<ChromaticAberration>().intensity.Override(0.12f);
        });

        punchVolume = CreateVolume("Shot Punch", 21, profile =>
        {
            profile.Add<ChromaticAberration>().intensity.Override(punchChromatic);
            profile.Add<LensDistortion>().intensity.Override(punchLensWarp);
            ColorAdjustments color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(punchExposure);
            color.saturation.Override(punchSaturation);
        });

        BuildLetterbox();
    }

    void Start()
    {
        // The title camera has no CameraFit; where one exists it owns the field of view.
        cam = Camera.main;
        controlsFieldOfView = cam != null && cam.GetComponent<CameraFit>() == null;
        if (controlsFieldOfView)
            restFieldOfView = cam.fieldOfView;
    }

    // =====================================================================
    //  THE DIALS
    // =====================================================================

    /// <summary>Wind-up on (cinema bars, zoom in, darker) or off.</summary>
    public void Tension(bool on)
    {
        tensionTarget = on ? 1f : 0f;
    }

    /// <summary>A hit: 1 = a cannon blast. Strong punches are never cut off by weak ones.</summary>
    public void Punch(float strength)
    {
        punch = Mathf.Max(punch, strength * Juice.Capped(1.25f));
    }

    /// <summary>
    /// Bullet time: time stands (almost) still for "hold" seconds, then runs
    /// at "scale" and speeds up to normal within "recover" seconds (real time).
    /// </summary>
    public void SlowMotion(float hold, float scale, float recover)
    {
        if (!Juice.CinemaOn)
            return;

        if (slowMotion != null)
            StopCoroutine(slowMotion);
        slowMotion = StartCoroutine(SlowMotionRoutine(hold, scale, recover));
    }

    IEnumerator SlowMotionRoutine(float hold, float scale, float recover)
    {
        Time.timeScale = 0.02f;
        yield return new WaitForSecondsRealtime(hold);

        for (float t = 0f; t < recover; t += Time.unscaledDeltaTime)
        {
            float k = t / recover;
            Time.timeScale = Mathf.Lerp(scale, 1f, k * k);   // slow at first, then catching up
            yield return null;
        }

        Time.timeScale = 1f;
        slowMotion = null;
    }

    void OnDisable()
    {
        // Never leave the game in slow motion.
        if (slowMotion != null)
        {
            Time.timeScale = 1f;
            slowMotion = null;
        }
    }

    // =====================================================================
    //  EVERY FRAME (real time: keeps running during freeze and slow motion)
    // =====================================================================

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;

        float tensionGoal = Juice.CinemaOn ? tensionTarget * Juice.Capped(1f) : 0f;   // never above 1 (smoothstep)
        tension = Mathf.MoveTowards(tension, tensionGoal, dt / Mathf.Max(0.01f, tensionTime));
        punch = punch < 0.001f ? 0f : punch * Mathf.Exp(-punchDecay * dt);

        float t = tension * tension * (3f - 2f * tension);   // smoothstep: soft start and end
        float p = Mathf.Min(1f, punch);

        SetWeight(tensionVolume, t);
        SetWeight(punchVolume, p);

        barTop.anchorMin = new Vector2(0f, 1f - letterbox * t);
        barBottom.anchorMax = new Vector2(1f, letterbox * t);

        if (controlsFieldOfView && cam != null)
            cam.fieldOfView = restFieldOfView * (1f - zoomIn * t + zoomOut * punch);
    }

    static void SetWeight(Volume volume, float weight)
    {
        volume.weight = weight;
        volume.enabled = weight > 0f;
    }

    // =====================================================================
    //  BUILDING BLOCKS
    // =====================================================================

    Volume CreateVolume(string name, int priority, System.Action<VolumeProfile> fill)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);

        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = priority;   // above the normal post FX of the scene (priority 0)

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        fill(profile);
        volume.sharedProfile = profile;

        SetWeight(volume, 0f);
        return volume;
    }

    void BuildLetterbox()
    {
        Canvas canvas = UIKit.CreateCanvas("Cinema Bars", 6, transform);
        barTop = Bar(canvas.transform, "Bar Top", new Vector2(0f, 1f), new Vector2(1f, 1f));
        barBottom = Bar(canvas.transform, "Bar Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f));
    }

    static RectTransform Bar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    void OnDestroy()
    {
        DestroyProfile(tensionVolume);
        DestroyProfile(punchVolume);
    }

    static void DestroyProfile(Volume volume)
    {
        if (volume == null || volume.sharedProfile == null)
            return;

        foreach (VolumeComponent component in volume.sharedProfile.components)
            Destroy(component);
        Destroy(volume.sharedProfile);
    }
}
