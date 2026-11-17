using UnityEngine;

/// <summary>
/// The reward for correct math: the brick breaks into 17 chunks.
///
/// The movement comes from Blender (clip "Destroy", scene 03 of the .blend):
/// a short build-up with glowing cracks, then the fragments fly apart, the
/// plaque spins away, a shockwave expands and the solved fact pops up big.
///
/// Things an FBX file cannot carry are added here with the same timing as in
/// Blender: the orange flash light, the glow of the cracks and the fading of
/// the shockwave. Frame numbers in the comments are Blender frames; the clip
/// starts at frame 8 and runs at 30 frames per second.
/// </summary>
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

    // glow of the cracks (Blender: M_Brick_Inner emission, frames 8 - 50)
    static readonly AnimationCurve CrackGlow = new AnimationCurve(
        new Keyframe(F(8), 0f), new Keyframe(F(16), 3.5f), new Keyframe(F(17), 5f),
        new Keyframe(F(32), 1.2f), new Keyframe(F(50), 0f));

    // flash light (Blender: A_Burst_Flash energy, frames 16 - 27)
    static readonly AnimationCurve FlashLight = new AnimationCurve(
        new Keyframe(F(16), 0f), new Keyframe(F(17), 1f), new Keyframe(F(20), 0.28f), new Keyframe(F(27), 0f));

    // shockwave brightness (Blender: M_Shockwave emission, frames 16 - 25)
    static readonly AnimationCurve ShockGlow = new AnimationCurve(
        new Keyframe(F(16), 0f), new Keyframe(F(17), 1f), new Keyframe(F(21), 0.35f), new Keyframe(F(25), 0f));

    static float F(float blenderFrame)
    {
        return (blenderFrame - ClipStartFrame) / Fps;
    }

    /// <summary>Starts the effect. "power" grows with the streak: a bigger boom.</summary>
    public void Play(MathTask task, Material bodyMaterial, float burstPower)
    {
        Begin(task.text, task.fact, task.fact, bodyMaterial, burstPower, 0f);
    }

    /// <summary>
    /// The same explosion for something that is not a task brick: the stone
    /// buttons on the title screen. There is no plaque, the build-up is
    /// skipped (the button bursts the moment the cannonball arrives) and
    /// "bigText" pops up where a brick would show its fact.
    /// </summary>
    public void PlayPlain(string bigText, Material bodyMaterial, float burstPower)
    {
        // start right before the burst frame (Blender frame 17)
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

        // Give the fragments the texture of the brick they come from.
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

        // glowing cracks on the inside faces of the fragments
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
