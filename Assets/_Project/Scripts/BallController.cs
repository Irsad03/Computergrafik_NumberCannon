using System.Collections;
using UnityEngine;

/// <summary>
/// The cannonball. It carries a NUMBER - the answer is the ammunition.
///
/// It waits in the muzzle of the cannon, is fired in the direction the
/// barrel points, bounces around at a constant speed and has to be caught
/// with the cannon again.
///
/// The bouncing itself is done by Unity's physics engine (bouncy physics
/// material). This script steers the ball and plays the squash and stretch
/// animation from Blender:
///
///     Launch   the ball stretches as it leaves the barrel
///     Squash   on every impact it is squashed against the surface,
///              overshoots and settles (Maintain Volume was baked in Blender)
///
/// The squash always happens along the direction of the impact. For that the
/// child "Visual" is turned so its x axis points along the surface normal;
/// a helper node turns the ball mesh and the number back upright.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BallController : MonoBehaviour
{
    [Header("Feel")]
    [Tooltip("Constant speed of the ball, in units per second.")]
    public float speed = 8.5f;

    [Tooltip("How much of the speed must point up/down. Stops the ball from bouncing forever sideways.")]
    [Range(0.05f, 0.9f)]
    public float minVerticalShare = 0.25f;

    [Tooltip("How fast the Blender squash animation is played.")]
    public float squashSpeed = 1.6f;

    [Tooltip("Seconds the ball may stay up among the bricks before every wall bounce steers it back down.")]
    public float stuckSeconds = 5f;

    [Header("Parts of the model")]
    public Transform visual;            // turned towards the impact
    public Transform squashNode;        // animated scale (Ball_Squash)
    public Transform unrotateNode;      // keeps mesh + number upright (Ball_Unrotate)
    public Animation squashAnimation;
    public Label3D numberLabel;
    public Renderer ballRenderer;

    /// <summary>The number this ball carries.</summary>
    public int Number { get; private set; }

    /// <summary>Extra balls of the Scatter Shot: they do not have to be caught.</summary>
    [HideInInspector] public bool isExtra;

    /// <summary>Hot Shot: flies straight through the bricks it solves.</summary>
    [HideInInspector] public bool isHot;

    /// <summary>1 = normal. Slow Rebound and the adaptive difficulty lower it.</summary>
    [HideInInspector] public float speedFactor = 1f;

    Rigidbody rb;
    Collider col;
    CannonController cannon;
    TrailRenderer trail;
    MaterialPropertyBlock block;
    Quaternion unrotateRest;
    Vector3 squashRestScale = Vector3.one;
    float radius = 0.26f;
    Vector3 velocityBeforeHit;
    float lastVerticalSign = 1f;        // +1 = was flying up, -1 = down
    bool launched;
    float catchAllowedAt;

    // Below this height the ball is clear of every brick (3 rows at most:
    // the lowest brick ends at about y = 1.0).
    const float ClearOfBricksY = 0.5f;
    float upSince;                      // last time the ball was below the bricks

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();

        SphereCollider sphere = col as SphereCollider;
        if (sphere != null)
            radius = sphere.radius;

        // No gravity: this is an arcade game, not a real world.
        rb.useGravity = false;

        // Lock the ball into the 2D plane of the play field, and stop it from
        // spinning (the number must stay readable).
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

        // Fast, small objects can pass THROUGH thin walls in one physics step.
        // Continuous collision detection prevents that.
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.isKinematic = true;

        cannon = Object.FindFirstObjectByType<CannonController>();
        trail = GetComponent<TrailRenderer>();
        block = new MaterialPropertyBlock();

        if (unrotateNode != null)
            unrotateRest = Quaternion.Inverse(transform.rotation) * unrotateNode.rotation;

        if (squashNode != null)
            squashRestScale = squashNode.localScale;

        if (squashAnimation != null)
            squashAnimation.playAutomatically = false;

        // The ball glows (Hot Shot, streak) through its emission. Unity's material
        // check removes the emission switch from a material whose glow is black,
        // so it is switched on here, on this ball's own copy of the material.
        if (ballRenderer != null)
        {
            Material own = ballRenderer.material;
            own.EnableKeyword("_EMISSION");
            own.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
    }

    public bool Launched
    {
        get { return launched; }
    }

    void Update()
    {
        UpdateNumberColour();

        if (!launched)
        {
            // While waiting, the main ball sits in the muzzle of the cannon.
            if (!isExtra && cannon != null)
                transform.position = cannon.BallRestPosition;
            return;
        }

        // Reached the parapet next to the cannon? Tell the game (one cannonball less).
        if (transform.position.y < PlayArea.KillY && GameManager.Instance != null)
            GameManager.Instance.OnBallLost(this);
    }

    /// <summary>
    /// Safety net: should the ball ever slip through a wall (a very long frame,
    /// a hitch), it is put back into the field instead of flying away for good.
    /// Nothing below the parapet is touched - that is a lost ball.
    /// </summary>
    void KeepInsideField()
    {
        Vector3 p = rb.position;
        Vector3 v = rb.linearVelocity;
        float maxX = PlayArea.HalfWidth - radius;
        float maxY = PlayArea.HalfHeight - radius;
        bool outside = false;

        if (p.x > maxX) { p.x = maxX; v.x = -Mathf.Abs(v.x); outside = true; }
        if (p.x < -maxX) { p.x = -maxX; v.x = Mathf.Abs(v.x); outside = true; }
        if (p.y > maxY) { p.y = maxY; v.y = -Mathf.Abs(v.y); outside = true; }

        if (outside)
        {
            rb.position = p;
            rb.linearVelocity = v;
        }
    }

    void FixedUpdate()
    {
        if (!launched)
            return;

        KeepInsideField();

        if (rb.position.y < ClearOfBricksY)
            upSince = Time.time;

        Vector3 v = rb.linearVelocity;
        if (v.sqrMagnitude < 0.0001f)
        {
            // Stopped dead (two contacts cancelled each other out): send it down again.
            v = new Vector3(Random.value < 0.5f ? 0.4f : -0.4f, -1f, 0f);
        }

        float currentSpeed = speed * speedFactor;

        // If the ball is almost perfectly horizontal it can bounce left-right
        // forever and the game gets stuck. Nudge it up or down a little.
        //
        // Careful with the direction: when the up/down part was lost
        // completely (v.y = 0, the ball slid along the ceiling or under a
        // brick), it has to go AWAY from that surface, i.e. the opposite way
        // it was flying before. Pushing it "up" by default pressed it into the
        // ceiling again and it glided from wall to wall forever.
        float minVertical = currentSpeed * minVerticalShare;
        if (Mathf.Abs(v.y) < minVertical)
        {
            float sign = Mathf.Abs(v.y) < 0.01f ? -lastVerticalSign : Mathf.Sign(v.y);
            v.y = sign * minVertical;
        }

        // Force the speed to stay exactly the same after every bounce.
        rb.linearVelocity = v.normalized * currentSpeed;
        lastVerticalSign = rb.linearVelocity.y < 0f ? -1f : 1f;

        // Remembered for the Hot Shot, which keeps flying through a brick.
        velocityBeforeHit = rb.linearVelocity;
    }

    // After the animation: keep the mesh and the number upright, no matter
    // which way "Visual" was turned for the squash.
    void LateUpdate()
    {
        if (unrotateNode != null)
            unrotateNode.rotation = transform.rotation * unrotateRest;
    }

    public void SetNumber(int number)
    {
        Number = number;
        if (numberLabel != null)
            numberLabel.Text = number.ToString();
    }

    // ---- colour of the number -------------------------------------------
    // Normally warm orange. While the cannon glows (streak) or the ball itself
    // glows (Hot Shot), orange on orange cannot be read, so the number turns
    // ice blue: the opposite colour, it stands out against the fire.
    public static readonly Color IceBlue = new Color(0.55f, 0.90f, 1f);

    Color numberWarm;
    bool numberWarmKnown;
    bool numberIce;
    float numberIceShown;

    /// <summary>true = ice-blue number (streak glow or Hot Shot), false = the normal orange.</summary>
    public void SetIceNumber(bool ice)
    {
        numberIce = ice;
    }

    void UpdateNumberColour()
    {
        if (numberLabel == null)
            return;

        if (!numberWarmKnown)
        {
            numberWarm = numberLabel.Color;
            numberWarmKnown = true;
        }

        float target = numberIce ? 1f : 0f;
        if (Mathf.Approximately(numberIceShown, target) && numberLabel.Color == (numberIce ? IceBlue : numberWarm))
            return;

        numberIceShown = Mathf.MoveTowards(numberIceShown, target, Time.deltaTime * 4f);
        numberLabel.Color = Color.Lerp(numberWarm, IceBlue, numberIceShown);
    }

    /// <summary>Hot Shot: a new number while flying, with a little pop so the child notices it.</summary>
    public void SwitchNumber(int number)
    {
        SetNumber(number);

        if (numberLabel != null)
        {
            if (numberPop != null)
                StopCoroutine(numberPop);
            numberPop = StartCoroutine(PopNumber(numberLabel.transform));
        }
    }

    Coroutine numberPop;
    Vector3 numberRestScale;
    bool numberRestKnown;

    IEnumerator PopNumber(Transform label)
    {
        if (!numberRestKnown)
        {
            numberRestScale = label.localScale;
            numberRestKnown = true;
        }

        const float duration = 0.3f;
        float time = 0f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float k = Mathf.Clamp01(time / duration);
            label.localScale = numberRestScale * (1f + 0.7f * (1f - k) * (1f - k));   // big, then settles
            yield return null;
        }

        label.localScale = numberRestScale;
        numberPop = null;
    }

    /// <summary>Fires the ball along "direction".</summary>
    public void Launch(Vector3 direction)
    {
        if (launched)
            return;

        direction.z = 0f;
        direction.Normalize();

        launched = true;
        rb.isKinematic = false;
        rb.linearVelocity = direction * speed * speedFactor;
        velocityBeforeHit = rb.linearVelocity;
        lastVerticalSign = direction.y < 0f ? -1f : 1f;
        upSince = Time.time;

        // The ball starts inside the barrel: do not let it collide with the
        // cannon (or be caught again) in the first moment.
        catchAllowedAt = Time.time + 0.3f;
        if (cannon != null)
            StartCoroutine(IgnoreCannonBriefly());

        // Stretch along the flight direction as it leaves the barrel.
        if (squashNode != null)
            squashNode.localScale = squashRestScale;
        AlignSquash(direction);
        PlayClip("Launch", 1f);

        if (trail != null)
        {
            trail.Clear();
            trail.emitting = true;
        }
    }

    IEnumerator IgnoreCannonBriefly()
    {
        foreach (Collider c in cannon.Colliders)
            if (c != null)
                Physics.IgnoreCollision(col, c, true);

        yield return new WaitForSeconds(0.3f);

        foreach (Collider c in cannon.Colliders)
            if (c != null && col != null)
                Physics.IgnoreCollision(col, c, false);
    }

    /// <summary>Puts the ball back into the muzzle, ready to be fired again.</summary>
    public void ResetToCannon()
    {
        launched = false;
        rb.isKinematic = true;

        if (cannon != null)
            transform.position = cannon.BallRestPosition;

        if (squashAnimation != null)
            squashAnimation.Stop();
        if (squashNode != null)
            squashNode.localScale = squashRestScale;
        AlignSquash(Vector3.right);

        // Without this, the trail would draw a long line across the screen
        // from wherever the ball was to the cannon.
        if (trail != null)
        {
            trail.Clear();
            trail.emitting = false;
        }
    }

    /// <summary>Hot Shot: undo the bounce, so the ball flies on through the brick.</summary>
    public void KeepFlyingStraight()
    {
        if (launched)
            rb.linearVelocity = velocityBeforeHit;
    }

    /// <summary>Switches the glowing "Hot Shot" look on or off.</summary>
    public void SetHot(bool hot)
    {
        isHot = hot;
        ApplyGlow();

        if (numberLabel != null)
            numberLabel.SetGlow(hot ? 4.5f : 2.4f);
    }

    int streakGlow = -1;

    /// <summary>
    /// The ball glows with the streak: from 2 correct first shots in a row it
    /// starts to smoulder, at 5 it is red hot. (The Hot Shot glows brighter still.)
    /// </summary>
    public void SetStreakGlow(int streak)
    {
        streak = Mathf.Clamp(streak, 0, 5);
        if (streak == streakGlow)
            return;

        streakGlow = streak;
        ApplyGlow();
    }

    void ApplyGlow()
    {
        if (ballRenderer == null)
            return;

        Color glow = Color.black;
        if (isHot)
            glow = new Color(3.2f, 0.9f, 0.1f);
        else if (streakGlow >= 2)
            glow = Color.Lerp(new Color(0.7f, 0.16f, 0.02f), new Color(2.4f, 0.7f, 0.1f), (streakGlow - 2) / 3f);

        ballRenderer.GetPropertyBlock(block);
        block.SetColor("_EmissionColor", glow);
        ballRenderer.SetPropertyBlock(block);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!launched)
            return;

        // Squash against whatever was hit.
        AlignSquash(collision.GetContact(0).normal);
        PlayClip("Squash", squashSpeed);

        // The cannon: catching the ball.
        if (collision.collider.GetComponentInParent<CannonController>() != null)
        {
            if (Time.time >= catchAllowedAt && GameManager.Instance != null)
                GameManager.Instance.OnBallCaught(this);
            return;
        }

        // The bounce is calculated here instead of trusting the physics
        // engine: Unity does not bounce at all when the speed towards a surface
        // is below its "Bounce Threshold" (2 units/s). A slowed ball (lost
        // life, Slow Rebound) that hit the ceiling at a flat angle then stuck
        // to it and slid from wall to wall. On the SIDE of a brick it lost its
        // sideways speed and went straight up and down for ever between the
        // ceiling and the top of the brick.
        Vector3 normal = collision.GetContact(0).normal;
        normal.z = 0f;
        if (normal.sqrMagnitude < 0.0001f)
            return;
        normal.Normalize();

        // Bricks report the hit themselves (see Brick.cs). A brick that was
        // just solved has switched its collider off: a Hot Shot flies on
        // through it (GameManager calls KeepFlyingStraight), so no bounce here.
        bool brick = collision.collider.GetComponentInParent<Brick>() != null;
        if (brick && !collision.collider.enabled)
            return;

        Vector3 bounced = rb.linearVelocity;
        if (Vector3.Dot(velocityBeforeHit, normal) < 0f)
            bounced = Vector3.Reflect(velocityBeforeHit, normal);

        // Caught in a loop up among the bricks (ceiling, side wall, brick and
        // back again, or the same wrong brick over and over): the angles of a
        // perfect bounce repeat exactly, so the ball could circle for ever.
        // After a few seconds without coming down, every wall bounce turns it
        // a little further towards the cannon.
        if (!brick && Time.time - upSince > stuckSeconds)
            bounced = SteerDown(bounced, normal);

        rb.linearVelocity = bounced;
        lastVerticalSign = bounced.y < 0f ? -1f : 1f;

        if (brick)
            return;

        // A ball that hits ceiling and side wall in the same step (a corner)
        // must bounce off both, so the second wall starts from this result.
        // (Not after a brick: a Hot Shot needs the speed from before the hit.)
        velocityBeforeHit = bounced;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("wall_bounce", 0.35f);
    }

    /// <summary>
    /// Turns the bounce 20 - 35 degrees towards the bottom of the field, but
    /// never back into the wall that was just hit.
    /// </summary>
    static Vector3 SteerDown(Vector3 velocity, Vector3 normal)
    {
        float angle = Random.Range(20f, 35f);
        Vector3 a = Quaternion.Euler(0f, 0f, angle) * velocity;
        Vector3 b = Quaternion.Euler(0f, 0f, -angle) * velocity;

        float speed = velocity.magnitude;
        bool aOk = Vector3.Dot(a, normal) > 0.2f * speed;
        bool bOk = Vector3.Dot(b, normal) > 0.2f * speed;

        if (aOk && (!bOk || a.y <= b.y))
            return a;
        if (bOk)
            return b;
        return velocity;
    }

    /// <summary>
    /// Prepares the squash for an impact. "direction" points from the surface
    /// towards the middle of the ball (the surface normal).
    ///
    /// In Blender the origin of the ball is the point that touches the wall,
    /// so the ball is squashed AGAINST the wall. Here "Visual" is that point:
    /// it is moved onto the contact point and turned so its x axis points
    /// back to the middle of the ball.
    /// </summary>
    void AlignSquash(Vector3 direction)
    {
        if (visual == null)
            return;

        direction.z = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector3.right;
        direction.Normalize();

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        visual.localRotation = Quaternion.Euler(0f, 0f, angle);
        visual.localPosition = -direction * radius;
    }

    void PlayClip(string clipName, float clipSpeed)
    {
        if (squashAnimation == null || squashAnimation.GetClip(clipName) == null)
            return;

        squashAnimation.Stop();
        squashAnimation[clipName].speed = clipSpeed;
        squashAnimation.Play(clipName);
    }
}
