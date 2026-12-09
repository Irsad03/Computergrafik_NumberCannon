using UnityEngine;

/// <summary>
/// A fortress stone with a task plaque, for example "7 × 8".
///
/// The rule of the whole game lives here and in GameManager.OnBrickHit:
///
///   ball number == result of the task   ->  the brick bursts (Burst)
///   anything else                       ->  the brick only wobbles and the
///                                           plaque flips to show the real
///                                           result (WrongHit). No damage,
///                                           no life lost.
///
/// Both reactions are animations made in Blender:
///   "Wrong"    wobble + plaque flip   (Brick.fbx, scene 04)
///   "Destroy"  17 fragments, shockwave (BrickBurst.fbx, scene 03) - that one
///              is a separate prefab which replaces the brick.
/// When a wall starts, every brick falls into place with the Blender clip
/// "Drop" (BrickDrop.fbx, build_juice.py), see DropIn.
/// </summary>
public class Brick : MonoBehaviour
{
    [Header("Parts of the model")]
    public Animation modelAnimation;
    public Renderer bodyRenderer;
    public Label3D frontLabel;     // the task:  7 × 8
    public Label3D backLabel;      // the fact:  7 × 8 = 56  (back of the plaque)
    public GameObject aimFrame;    // outline that shows which brick is aimed at

    [Header("Juice")]
    [Tooltip("The burst that replaces the brick when it is solved.")]
    public GameObject burstPrefab;

    [Tooltip("Plays the Blender clip \"Drop\" on the Visual when the wall is built.")]
    public BlenderMotion dropIn;

    [Tooltip("Seconds from the start of the drop until the brick hits the ground (Blender frame 22 of 10 - 44).")]
    public float landTime = 12f / 30f;

    [Tooltip("Dust (Dust.prefab) that puffs out under the brick when it lands.")]
    public GameObject landDustPrefab;

    /// <summary>The task written on this brick.</summary>
    public MathTask Task { get; private set; }

    Material bodyMaterial;
    bool broken;

    /// <summary>Called by the LevelBuilder right after the brick was created.</summary>
    public void Setup(MathTask task, Material material)
    {
        Task = task;
        bodyMaterial = material;

        if (bodyRenderer != null && material != null)
            bodyRenderer.sharedMaterial = material;

        if (frontLabel != null) frontLabel.Text = task.text;
        if (backLabel != null) backLabel.Text = task.fact;

        if (modelAnimation != null)
            modelAnimation.playAutomatically = false;

        SetAimed(false);
    }

    /// <summary>The brick falls into its place after "delay" seconds (build-up of a new wall).</summary>
    public void DropIn(float delay)
    {
        if (dropIn == null)
            return;

        dropIn.Play(delay);
        Invoke(nameof(Landed), delay + landTime);
    }

    void Landed()
    {
        if (broken)
            return;

        if (AudioManager.Instance != null)
        {
            AudioManager audio = AudioManager.Instance;
            audio.Play(audio.Has("brick_land") ? "brick_land" : "wall_bounce", 0.4f, 0.15f);
        }

        // Every landing shakes the fortress and kicks up dust.
        Juice.Shake(0.12f, 0.15f);
        Vector3 bottom = transform.position + Vector3.down * (PlayArea.BrickHeight * 0.5f) + Vector3.back * 0.3f;
        JuiceEffect.Spawn(landDustPrefab, bottom, Quaternion.identity, 0.45f);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (broken)
            return;

        // Only a cannonball can do anything to a brick.
        BallController ball = collision.collider.GetComponent<BallController>();
        if (ball == null || GameManager.Instance == null)
            return;

        GameManager.Instance.OnBrickHit(this, ball);
    }

    /// <summary>Correct answer: replace the brick by the Blender destruction.</summary>
    public void Burst(float power)
    {
        if (broken)
            return;

        broken = true;

        // Stop colliding immediately, otherwise the ball could hit the same
        // brick twice.
        Collider col = GetComponent<Collider>();
        if (col != null)
            col.enabled = false;

        if (burstPrefab != null)
        {
            GameObject go = Instantiate(burstPrefab, transform.position, transform.rotation);
            BrickBurst burst = go.GetComponent<BrickBurst>();
            if (burst != null)
                burst.Play(Task, bodyMaterial, power);
        }

        Destroy(gameObject);
    }

    /// <summary>Wrong answer: soft and informative. Wobble, and show the real result.</summary>
    public void WrongHit()
    {
        if (broken || modelAnimation == null || modelAnimation.GetClip("Wrong") == null)
            return;

        modelAnimation.Stop();
        modelAnimation.Play("Wrong");
    }

    /// <summary>Shows or hides the outline while the cannon aims at this brick.</summary>
    public void SetAimed(bool aimed)
    {
        if (aimFrame != null && aimFrame.activeSelf != aimed)
            aimFrame.SetActive(aimed);
    }
}
