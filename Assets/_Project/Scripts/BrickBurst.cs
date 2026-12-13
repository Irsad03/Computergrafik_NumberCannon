using UnityEngine;

// Brick burst (Blender clip "Destroy", 17 chunks) + flash, crack glow, shockwave fade
public class BrickBurst : MonoBehaviour
{
    [Header("Parts of the model")]
    public Animation modelAnimation;
    public Renderer[] fragmentRenderers;
    [Tooltip("For every fragment: which material slot is the outside of the brick.")]
    public int[] outerSlots;
    public Label3D frontLabel;
    public Label3D backLabel;
    public Label3D factLabel;
    public Renderer shockwaveRenderer;
    public Light flash;

    [Header("Timing")]
    [Tooltip("Seconds until the whole effect is removed again.")]
    public float lifetime = 2.3f;

    const float ClipStartFrame = 8f;
    const float Fps = 30f;

    float age;
    float power = 1f;
    MaterialPropertyBlock block;

    // Crack glow (Blender frames 8-50)
    static readonly AnimationCurve CrackGlow = new AnimationCurve(
        new Keyframe(F(8), 0f), new Keyframe(F(16), 3.5f), new Keyframe(F(17), 5f),
        new Keyframe(F(32), 1.2f), new Keyframe(F(50), 0f));

    // Flash light (frames 16-27)
    static readonly AnimationCurve FlashLight = new AnimationCurve(
        new Keyframe(F(16), 0f), new Keyframe(F(17), 1f), new Keyframe(F(20), 0.28f), new Keyframe(F(27), 0f));

    // Shockwave glow (frames 16-25)
    static readonly AnimationCurve ShockGlow = new AnimationCurve(
        new Keyframe(F(16), 0f), new Keyframe(F(17), 1f), new Keyframe(F(21), 0.35f), new Keyframe(F(25), 0f));

    static float F(float blenderFrame)
    {
        return (blenderFrame - ClipStartFrame) / Fps;
    }

    // Start; power grows with streak
    public void Play(MathTask task, Material bodyMaterial, float burstPower)
    {
        Begin(task.text, task.fact, task.fact, bodyMaterial, burstPower, 0f);
    }

    // Same burst for title buttons: no plaque, no build-up
    public void PlayPlain(string bigText, Material bodyMaterial, float burstPower)
    {
        // Start before burst frame 17
        Begin("", "", bigText, bodyMaterial, burstPower, F(16f));

        if (frontLabel != null && frontLabel.transform.parent != null)
            frontLabel.transform.parent.gameObject.SetActive(false);
    }

    void Begin(string front, string back, string fact, Material bodyMaterial, float burstPower, float startTime)
    {
        power = burstPower;
        age = startTime;
        block = new MaterialPropertyBlock();

        if (frontLabel != null) frontLabel.Text = front;
        if (backLabel != null) backLabel.Text = back;
        if (factLabel != null) factLabel.Text = fact;

        // Fragments use brick texture
        if (bodyMaterial != null && fragmentRenderers != null)
        {
            for (int i = 0; i < fragmentRenderers.Length; i++)
            {
                Renderer r = fragmentRenderers[i];
                if (r == null)
                    continue;

                Material[] mats = r.sharedMaterials;
                int slot = (outerSlots != null && i < outerSlots.Length) ? outerSlots[i] : 0;
                if (slot >= 0 && slot < mats.Length)
                {
                    mats[slot] = bodyMaterial;
                    r.sharedMaterials = mats;
                }
            }
        }

        if (modelAnimation != null && modelAnimation.GetClip("Destroy") != null)
        {
            modelAnimation.playAutomatically = false;
            modelAnimation.Play("Destroy");
            modelAnimation["Destroy"].time = startTime;
        }

        Apply(age);
        Destroy(gameObject, lifetime);
    }

    void Update()
    {
        age += Time.deltaTime;
        Apply(age);
    }

    void Apply(float t)
    {
        if (block == null)
            return;

        // Crack glow on inner faces
        Color crack = new Color(1f, 0.20f, 0.02f) * CrackGlow.Evaluate(t);
        if (fragmentRenderers != null)
        {
            for (int i = 0; i < fragmentRenderers.Length; i++)
            {
                Renderer r = fragmentRenderers[i];
                if (r == null)
                    continue;

                int outer = (outerSlots != null && i < outerSlots.Length) ? outerSlots[i] : 0;
                for (int slot = 0; slot < r.sharedMaterials.Length; slot++)
                {
                    if (slot == outer)
                        continue;

                    r.GetPropertyBlock(block, slot);
                    block.SetColor("_EmissionColor", crack);
                    r.SetPropertyBlock(block, slot);
                }
            }
        }

        if (flash != null)
            flash.intensity = FlashLight.Evaluate(t) * 9f * power;

        if (shockwaveRenderer != null)
        {
            float glow = ShockGlow.Evaluate(t);
            shockwaveRenderer.enabled = glow > 0.001f;
            shockwaveRenderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", new Color(2.4f, 0.75f, 0.12f, 1f) * glow * power);
            shockwaveRenderer.SetPropertyBlock(block);
        }
    }
}
