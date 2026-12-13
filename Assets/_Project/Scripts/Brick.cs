using UnityEngine;

// Stone with task plaque: right number -> Burst, wrong -> WrongHit (wobble + flip)
public class Brick : MonoBehaviour
{
    [Header("Parts of the model")]
    public Animation modelAnimation;
    public Renderer bodyRenderer;
    public Label3D frontLabel;     // task: 7 × 8
    public Label3D backLabel;      // fact: 7 × 8 = 56 (back side)
    public GameObject aimFrame;    // aim outline

    [Header("Juice")]
    [Tooltip("The burst that replaces the brick when it is solved.")]
    public GameObject burstPrefab;

    [Tooltip("Plays the Blender clip \"Drop\" on the Visual when the wall is built.")]
    public BlenderMotion dropIn;

    [Tooltip("Seconds from the start of the drop until the brick hits the ground (Blender frame 22 of 10 - 44).")]
    public float landTime = 12f / 30f;

    [Tooltip("Dust (Dust.prefab) that puffs out under the brick when it lands.")]
    public GameObject landDustPrefab;

    // Task on this brick
    public MathTask Task { get; private set; }

    Material bodyMaterial;
    bool broken;

    // Called by LevelBuilder after spawn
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

    // Drop into place after delay (Blender clip "Drop")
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

        // Landing: shake + dust
        Juice.Shake(0.12f, 0.15f);
        Vector3 bottom = transform.position + Vector3.down * (PlayArea.BrickHeight * 0.5f) + Vector3.back * 0.3f;
        JuiceEffect.Spawn(landDustPrefab, bottom, Quaternion.identity, 0.45f);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (broken)
            return;

        // Only cannonballs count
        BallController ball = collision.collider.GetComponent<BallController>();
        if (ball == null || GameManager.Instance == null)
            return;

        GameManager.Instance.OnBrickHit(this, ball);
    }

    // Correct: swap for Blender burst prefab
    public void Burst(float power)
    {
        if (broken)
            return;

        broken = true;

        // Disable collider at once, no double hit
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

    // Wrong: wobble + show real result
    public void WrongHit()
    {
        if (broken || modelAnimation == null || modelAnimation.GetClip("Wrong") == null)
            return;

        modelAnimation.Stop();
        modelAnimation.Play("Wrong");
    }

    // Aim outline on/off
    public void SetAimed(bool aimed)
    {
        if (aimFrame != null && aimFrame.activeSelf != aimed)
            aimFrame.SetActive(aimed);
    }
}
