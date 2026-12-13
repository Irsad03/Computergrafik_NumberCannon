using System.Collections;
using UnityEngine;

// Cannonball with a number; constant-speed bounce + Blender squash/stretch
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
    public Transform visual;            // turned towards impact
    public Transform squashNode;        // animated scale (Ball_Squash)
    public Transform unrotateNode;      // keeps mesh + number upright
    public Animation squashAnimation;
    public Label3D numberLabel;
    public Renderer ballRenderer;

    // Number on this ball
    public int Number { get; private set; }

    // Scatter Shot extra, no catch needed
    [HideInInspector] public bool isExtra;

    // Hot Shot: flies through solved bricks
    [HideInInspector] public bool isHot;

    // 1 = normal, lowered by Slow Rebound / adaptive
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
    float lastVerticalSign = 1f;        // +1 up, -1 down
    bool launched;
    float catchAllowedAt;

    // Below this y the ball is clear of all bricks
    const float ClearOfBricksY = 0.5f;
    float upSince;                      // last time below the bricks

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();

        SphereCollider sphere = col as SphereCollider;
        if (sphere != null)
            radius = sphere.radius;

        // No gravity (arcade)
        rb.useGravity = false;

        // 2D plane, no spin (number readable)
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

        // Continuous collision, no tunnelling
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

        // Force emission keyword on own material copy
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
            // Waiting: main ball sits in muzzle
            if (!isExtra && cannon != null)
                transform.position = cannon.BallRestPosition;
            return;
        }

        // Below parapet: ball lost
        if (transform.position.y < PlayArea.KillY && GameManager.Instance != null)
            GameManager.Instance.OnBallLost(this);
    }

    // Safety net: put escaped ball back into field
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
            // Stopped dead: send down again
            v = new Vector3(Random.value < 0.5f ? 0.4f : -0.4f, -1f, 0f);
        }

        float currentSpeed = speed * speedFactor;

        // Too flat: nudge away from last surface (no endless ceiling glide)
        float minVertical = currentSpeed * minVerticalShare;
        if (Mathf.Abs(v.y) < minVertical)
        {
            float sign = Mathf.Abs(v.y) < 0.01f ? -lastVerticalSign : Mathf.Sign(v.y);
            v.y = sign * minVertical;
        }

        // Keep speed constant
        rb.linearVelocity = v.normalized * currentSpeed;
        lastVerticalSign = rb.linearVelocity.y < 0f ? -1f : 1f;

        // For Hot Shot fly-through
        velocityBeforeHit = rb.linearVelocity;
    }

    // Keep mesh + number upright after squash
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

    // --- Number colour: orange, ice blue on glow ---
    public static readonly Color IceBlue = new Color(0.55f, 0.90f, 1f);

    Color numberWarm;
    bool numberWarmKnown;
    bool numberIce;
    float numberIceShown;

    // Ice-blue (streak / Hot Shot) or orange number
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

    // Hot Shot: new number in flight with pop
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

    // Fire along direction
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

        // No cannon contact / catch right after launch
        catchAllowedAt = Time.time + 0.3f;
        if (cannon != null)
            StartCoroutine(IgnoreCannonBriefly());

        // Launch stretch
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

    // Back into muzzle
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

        // Clear trail, no line across screen
        if (trail != null)
        {
            trail.Clear();
            trail.emitting = false;
        }
    }

    // Hot Shot: undo bounce, fly through
    public void KeepFlyingStraight()
    {
        if (launched)
            rb.linearVelocity = velocityBeforeHit;
    }

    // Hot Shot look on/off
    public void SetHot(bool hot)
    {
        isHot = hot;
        ApplyGlow();

        if (numberLabel != null)
            numberLabel.SetGlow(hot ? 4.5f : 2.4f);
    }

    int streakGlow = -1;

    // Streak glow: smoulder at 2, red hot at 5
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

        // Squash against hit surface
        AlignSquash(collision.GetContact(0).normal);
        PlayClip("Squash", squashSpeed);

        // Cannon: catch
        if (collision.collider.GetComponentInParent<CannonController>() != null)
        {
            if (Time.time >= catchAllowedAt && GameManager.Instance != null)
                GameManager.Instance.OnBallCaught(this);
            return;
        }

        // Own bounce: Unity skips slow bounces (Bounce Threshold), ball would stick
        Vector3 normal = collision.GetContact(0).normal;
        normal.z = 0f;
        if (normal.sqrMagnitude < 0.0001f)
            return;
        normal.Normalize();

        // Solved brick has no collider: Hot Shot flies on, no bounce
        bool brick = collision.collider.GetComponentInParent<Brick>() != null;
        if (brick && !collision.collider.enabled)
            return;

        Vector3 bounced = rb.linearVelocity;
        if (Vector3.Dot(velocityBeforeHit, normal) < 0f)
            bounced = Vector3.Reflect(velocityBeforeHit, normal);

        // Stuck up top: steer wall bounces towards cannon
        if (!brick && Time.time - upSince > stuckSeconds)
            bounced = SteerDown(bounced, normal);

        rb.linearVelocity = bounced;
        lastVerticalSign = bounced.y < 0f ? -1f : 1f;

        if (brick)
            return;

        // Corner hit: second wall bounces from this result
        velocityBeforeHit = bounced;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("wall_bounce", 0.35f);
    }

    // Turn bounce 20-35° down, never into the wall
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

    // Move "Visual" to contact point, x axis to ball centre (Blender squash origin)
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
