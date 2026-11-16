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
