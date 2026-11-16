using System.Collections;
using UnityEngine;

/// <summary>
/// A single brick. It can take a few hits, gives points, and pops with a small
/// particle burst when it breaks.
///
/// Students: this is the easiest place to add your own juice. Replace
/// "PopAndDestroy" with a Blender animation, or spawn your own effect prefab.
/// </summary>
public class Brick : MonoBehaviour
{
    [Header("Rules")]
    [Tooltip("How many hits this brick survives. 1 = breaks on first touch.")]
    public int hitPoints = 1;

    [Tooltip("Points awarded when this brick is destroyed.")]
    public int points = 10;

    [Header("Juice")]
    [Tooltip("Effect that is spawned when the brick breaks. Can be any prefab.")]
    public GameObject burstPrefab;

    [Tooltip("How strongly the camera shakes when this brick breaks.")]
    public float shakeStrength = 0.045f;

    bool breaking; // true once the brick has started to break

    void OnCollisionEnter(Collision collision)
    {
        // Only the ball can damage a brick.
        if (breaking)
            return;
        if (collision.collider.GetComponent<BallController>() == null)
            return;

        TakeHit();
    }

    /// <summary>Removes one hit point, and breaks the brick if none are left.</summary>
    public void TakeHit()
    {
        hitPoints--;

        if (hitPoints > 0)
        {
            StartCoroutine(Flash()); // still alive: show a small "ouch" pulse
            return;
        }

        Break();
    }

    void Break()
    {
        breaking = true;

        GameManager.Instance.AddScore(points);
        LevelBuilder.NotifyBrickDestroyed();

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayBrickBreak();

        if (Camera.main != null)
        {
            CameraShake shake = Camera.main.GetComponent<CameraShake>();
            if (shake != null)
                shake.Shake(shakeStrength, 0.08f);
        }

        SpawnBurst();

        // Stop colliding immediately, otherwise the ball could hit the same
        // brick twice while it is shrinking away.
        Collider col = GetComponent<Collider>();
        if (col != null)
            col.enabled = false;

        StartCoroutine(PopAndDestroy());
    }

    /// <summary>Spawns the particle effect and tints it to the brick's colour.</summary>
    void SpawnBurst()
    {
        if (burstPrefab == null)
            return;

        GameObject burst = Instantiate(burstPrefab, transform.position, Quaternion.identity);

        // Copy the brick colour onto the particles so the burst matches.
        Transform visual = transform.Find("Visual");
        if (visual != null)
        {
            Renderer renderer = visual.GetComponent<Renderer>();
            ParticleSystem particles = burst.GetComponent<ParticleSystem>();

            if (renderer != null && particles != null && renderer.sharedMaterial != null)
            {
                Color brickColor = renderer.sharedMaterial.HasProperty("_BaseColor")
                    ? renderer.sharedMaterial.GetColor("_BaseColor")
                    : renderer.sharedMaterial.color;

                var main = particles.main;
                main.startColor = brickColor;
            }
        }

        // Clean up the effect object after it has finished playing.
        Destroy(burst, 2f);
    }

    /// <summary>A quick scale pulse for bricks that survived the hit.</summary>
    IEnumerator Flash()
    {
        Vector3 original = transform.localScale;
        transform.localScale = original * 1.08f;

        yield return new WaitForSeconds(0.06f);

        transform.localScale = original;
    }

    /// <summary>Pops the brick and removes it.</summary>
    IEnumerator PopAndDestroy()
    {
        Vector3 startScale = transform.localScale;
        const float duration = 0.13f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float k = Mathf.Clamp01(elapsed / duration);

            // First slightly bigger, then shrink to nothing. "k * k" makes it
            // speed up towards the end, which feels punchier.
            transform.localScale = Vector3.Lerp(startScale * 1.15f, Vector3.zero, k * k);

            yield return null;
        }

        Destroy(gameObject);
    }
}
