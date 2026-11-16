using UnityEngine;

/// <summary>
/// The ball: it waits on the paddle, launches when the player clicks, bounces
/// around, and keeps a constant speed so the game stays fair.
///
/// The bouncing itself is done by Unity's physics engine - the ball has a
/// "bouncy" physics material, so it reflects off walls, bricks and the paddle
/// automatically. This script only steers it.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BallController : MonoBehaviour
{
    [Header("Feel")]
    [Tooltip("Constant speed of the ball, in units per second.")]
    public float speed = 8f;

    [Tooltip("How much of the speed must point up/down. Stops the ball from bouncing forever sideways.")]
    [Range(0.05f, 0.9f)]
    public float minVerticalShare = 0.3f;

    [Tooltip("Maximum angle (in degrees) the ball can leave the paddle at.")]
    public float maxBounceAngle = 60f;

    Rigidbody rb;
    PaddleController paddle;
    TrailRenderer trail;
    bool launched;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        // No gravity: this is a top-down-ish arcade game, not a real world.
        rb.useGravity = false;

        // Lock the ball into the 2D plane of the play field, and stop it from
        // spinning (a spinning ball looks wrong in this game).
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

        // Fast, small objects can pass THROUGH thin walls in one physics step.
        // Continuous collision detection prevents that.
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        paddle = Object.FindFirstObjectByType<PaddleController>();
        trail = GetComponent<TrailRenderer>();
    }

    void Update()
    {
        if (!launched)
        {
            // While waiting, the ball slides along with the paddle.
            if (paddle != null)
                rb.position = new Vector3(paddle.transform.position.x, PlayArea.BallRestY, rb.position.z);
            return;
        }

        // Fell off the bottom of the field? That costs a life.
        if (transform.position.y < PlayArea.KillY && GameManager.Instance != null)
            GameManager.Instance.LoseLife();
    }

    void FixedUpdate()
    {
        if (!launched)
            return;

        Vector3 v = rb.linearVelocity;
        if (v.sqrMagnitude < 0.0001f)
            return;

        // If the ball is almost perfectly horizontal it can bounce left-right
        // forever and the game gets stuck. Nudge it up or down a little.
        float minVertical = speed * minVerticalShare;
        if (Mathf.Abs(v.y) < minVertical)
            v.y = (v.y < 0f ? -1f : 1f) * minVertical;

        // Force the speed to stay exactly the same after every bounce.
        rb.linearVelocity = v.normalized * speed;
    }

    /// <summary>Sends the ball off the paddle at a random upward angle.</summary>
    public void Launch()
    {
        if (launched)
            return;

        launched = true;
        rb.isKinematic = false;

        float angle = Random.Range(-28f, 28f); // degrees away from straight up
        float radians = angle * Mathf.Deg2Rad;

        Vector3 direction = new Vector3(Mathf.Sin(radians), Mathf.Cos(radians), 0f);
        rb.linearVelocity = direction * speed;
    }

    /// <summary>
    /// Called by the paddle. "offset" is where the ball hit:
    /// -1 = left edge, 0 = middle, +1 = right edge.
    /// Hitting the edge sends the ball off at a steep angle, the middle sends
    /// it almost straight up. This gives the player control.
    /// </summary>
    public void BounceFromPaddle(float offset)
    {
        float angle = Mathf.Clamp(offset, -1f, 1f) * maxBounceAngle;
        float radians = angle * Mathf.Deg2Rad;

        Vector3 direction = new Vector3(Mathf.Sin(radians), Mathf.Cos(radians), 0f);
        rb.linearVelocity = direction * speed;
    }

    /// <summary>Puts the ball back on the paddle, ready to launch again.</summary>
    public void ResetToPaddle()
    {
        launched = false;
        rb.isKinematic = true;

        if (paddle != null)
            rb.position = new Vector3(paddle.transform.position.x, PlayArea.BallRestY, rb.position.z);

        // Without this, the trail would draw a long line across the screen
        // from wherever the ball died to the paddle.
        if (trail != null)
            trail.Clear();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!launched)
            return;

        // The paddle and the bricks play their own sounds, so only walls tick.
        if (collision.collider.GetComponent<Brick>() != null)
            return;
        if (collision.collider.GetComponent<PaddleController>() != null)
            return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayWallHit();
    }
}
