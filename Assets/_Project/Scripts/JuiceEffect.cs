using UnityEngine;

// One-shot Blender effect (Smoke "Puff", Dust "Dust"), self-destroys; hot glow added here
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

    // Spawn at position, rotated + scaled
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
