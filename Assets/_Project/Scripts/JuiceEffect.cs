using UnityEngine;

/// <summary>
/// A short effect made in Blender that plays once and removes itself:
///
///     Smoke.prefab   clip "Puff"   smoke at the muzzle when the cannon fires
///     Dust.prefab    clip "Dust"   dust and debris when a cannonball is lost
///
/// The movement of every smoke ball and stone comes from Blender
/// (BlenderSource/scripts/build_juice.py). An FBX file cannot fade a colour,
/// so the short hot glow of fresh smoke is added here.
/// </summary>
public class JuiceEffect : MonoBehaviour
{
    [Header("Blender")]
    public Animation modelAnimation;
    public string clipName;

    [Tooltip("Seconds until the effect is removed.")]
    public float lifetime = 1.5f;

    [Header("Hot glow at the start (optional)")]
    public Renderer[] glowRenderers;
    [ColorUsage(false, true)] public Color glowColor = Color.black;
    [Tooltip("Seconds the glow takes to fade out. 0 = no glow.")]
    public float glowTime;

    float age;
    bool glowDone;
    MaterialPropertyBlock block;

    /// <summary>Creates the effect at a position, turned and scaled.</summary>
    public static JuiceEffect Spawn(GameObject prefab, Vector3 position, Quaternion rotation, float scale)
    {
        if (prefab == null || !Juice.ParticlesOn)   // Settings > Effects: Off
            return null;

        GameObject go = Instantiate(prefab, position, rotation);
        go.transform.localScale = prefab.transform.localScale * scale;
        return go.GetComponent<JuiceEffect>();
    }

    void Start()
    {
        block = new MaterialPropertyBlock();

        if (modelAnimation != null && modelAnimation.GetClip(clipName) != null)
        {
            modelAnimation.playAutomatically = false;
            modelAnimation.Play(clipName);
        }

        ApplyGlow();
        Destroy(gameObject, lifetime);
    }

    void Update()
    {
        age += Time.deltaTime;
        ApplyGlow();
    }

    void ApplyGlow()
    {
        if (glowDone || glowRenderers == null || glowTime <= 0f)
            return;

        float k = 1f - Mathf.Clamp01(age / glowTime);
        Color c = glowColor * (k * k);

        foreach (Renderer r in glowRenderers)
        {
            if (r == null)
                continue;

            r.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", c);
            r.SetPropertyBlock(block);
        }

        glowDone = k <= 0f;
    }
}
