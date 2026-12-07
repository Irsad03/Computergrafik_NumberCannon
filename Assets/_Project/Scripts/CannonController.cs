using UnityEngine;

/// <summary>
/// The cannon - Number Cannon's replacement for the Breakout paddle.
///
/// It has two jobs, depending on the state of the game:
///
///   READY (aiming)     A / D roll the cannon, the mouse or the Left / Right
///                      arrows tilt the barrel. Nothing else moves, so the
///                      child can read the tasks in peace.
///
///   PLAYING (catching) The cannon follows the mouse (or A / D / arrows) like
///                      a paddle. Touching the ball with any part of the
///                      cannon catches it and reloads the next number.
///
/// The physics body (collider + Rigidbody) is on this object, the visible
/// model is the child "Visual" - the same rule as in the whitelabel project.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class CannonController : MonoBehaviour
{
    [Header("Feel")]
    [Tooltip("How quickly the cannon catches up with the mouse. Higher = snappier.")]
    public float followSpeed = 20f;

    [Tooltip("How fast the cannon rolls when using the keyboard.")]
    public float keyboardSpeed = 14f;

    [Tooltip("How fast the arrow keys tilt the barrel, in degrees per second.")]
    public float aimKeySpeed = 85f;

    [Tooltip("How far the barrel can tilt away from straight up, in degrees.")]
    public float maxAimAngle = 68f;

    [Tooltip("How far the cannon is kicked back by a shot (springs back by itself).")]
    public float recoilDistance = 0.35f;

    [Header("Scene references")]
    [Tooltip("The moving parts of the cannon model (child 'Visual').")]
    public CannonRig rig;

    /// <summary>Switched off by the automatic demo, so it can steer the cannon itself.</summary>
    [HideInInspector] public bool inputEnabled = true;

    Camera cam;
    Rigidbody rb;
    Collider[] colliders;
    float halfWidth;       // half the width of the carriage, used for clamping
    float targetX;         // where the cannon wants to be on the x axis
    float barrelLength;    // pivot -> muzzle
    bool keyboardAim;      // true while the arrow keys are in charge of aiming
    bool pointerMoves;     // true while the mouse is in charge of moving

    void Awake()
    {
        cam = Camera.main;

        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;   // the cannon is moved by code, not by gravity
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

        colliders = GetComponentsInChildren<Collider>();

        BoxCollider carriage = GetComponent<BoxCollider>();
        halfWidth = carriage != null ? carriage.size.x * 0.5f : 1.1f;

        targetX = transform.position.x;

        if (rig != null)
            barrelLength = Vector3.Distance(rig.PivotPosition, rig.MuzzlePosition);
    }

    /// <summary>Every collider of the cannon (carriage and barrel).</summary>
    public Collider[] Colliders
    {
        get { return colliders; }
    }

    /// <summary>Unit vector along the barrel.</summary>
    public Vector3 AimDirection
    {
        get { return rig != null ? rig.AimDirection : Vector3.up; }
    }

    /// <summary>The middle of the muzzle opening - where the loaded ball sits.</summary>
    public Vector3 BallRestPosition
    {
        get
        {
            Vector3 pivot = rig != null ? rig.PivotPosition : transform.position;
            // a little in front of the muzzle, so the number stays readable
            Vector3 p = pivot + AimDirection * (barrelLength + 0.2f);
            p.z = 0f;
            return p;
        }
    }

    /// <summary>How far the cannon may roll to each side (x).</summary>
    public float MoveLimit
    {
        get { return PlayArea.HalfWidth - halfWidth - 0.1f; }
    }

    /// <summary>
    /// Where a ball would start and in which direction it would fly if the
    /// cannon stood at "x" with the barrel tilted by "angle". Used to find
    /// out which bricks can be hit at all.
    /// </summary>
    public void ShotFrom(float x, float angle, out Vector3 origin, out Vector3 direction)
    {
        Quaternion baseRotation = rig != null ? rig.transform.rotation : transform.rotation;
        direction = baseRotation * Quaternion.Euler(0f, 0f, -angle) * Vector3.up;
        direction.z = 0f;
        direction.Normalize();

        Vector3 pivot = rig != null ? rig.PivotPosition : transform.position;
        pivot.x += x - transform.position.x;
        pivot.y += PlayArea.PaddleY - transform.position.y;

        origin = pivot + direction * (barrelLength + 0.2f);
        origin.z = 0f;
    }

    public float AimAngle
    {
        get { return rig != null ? rig.aimAngle : 0f; }
        set
        {
            if (rig != null)
                rig.aimAngle = Mathf.Clamp(value, -maxAimAngle, maxAimAngle);
        }
    }

    void Update()
    {
        GameManager game = GameManager.Instance;
        GameState state = game != null ? game.State : GameState.Ready;

        // The cannon may not leave the play field.
        float limit = MoveLimit;

        if (!inputEnabled || Time.timeScale == 0f)
        {
            targetX = Mathf.Clamp(targetX, -limit, limit);
            return;
        }

        if (state == GameState.Playing)
        {
            // ---- catching: behave like a paddle -------------------------
            float keyboard = InputCompat.HorizontalAxis();

            if (Mathf.Abs(keyboard) > 0.01f)
            {
                targetX += keyboard * keyboardSpeed * Time.deltaTime;
                pointerMoves = false;
            }
            else if (InputCompat.PointerMovement() > 0.5f)
            {
                pointerMoves = true;
            }

            if (pointerMoves && TryPointerWorld(out Vector3 world))
                targetX = world.x;
        }
        else if (state == GameState.Ready)
        {
            // ---- aiming --------------------------------------------------
            targetX += InputCompat.MoveAxis() * keyboardSpeed * Time.deltaTime;

            float aimKeys = InputCompat.AimAxis();
            if (Mathf.Abs(aimKeys) > 0.01f)
            {
                keyboardAim = true;
                AimAngle += aimKeys * aimKeySpeed * Time.deltaTime;
            }
            else if (InputCompat.PointerMovement() > 0.5f)
            {
                keyboardAim = false;
            }

            if (!keyboardAim && rig != null && TryPointerWorld(out Vector3 world))
            {
                // Point the barrel at the mouse.
                Vector3 toPointer = world - rig.PivotPosition;
                if (toPointer.y > 0.1f)
                    AimAngle = Mathf.Atan2(toPointer.x, toPointer.y) * Mathf.Rad2Deg;
                else
                    AimAngle = Mathf.Sign(toPointer.x) * maxAimAngle;
            }
        }

        targetX = Mathf.Clamp(targetX, -limit, limit);
    }

    /// <summary>Converts the mouse position into a point on the play field.</summary>
    bool TryPointerWorld(out Vector3 world)
    {
        world = Vector3.zero;

        if (cam == null || !InputCompat.TryGetPointer(out Vector2 screenPoint))
            return false;

        // The camera is a tilted perspective camera: follow the ray through the
        // mouse pixel until it hits the plane of the play field.
        Plane field = new Plane(Vector3.back, new Vector3(0f, 0f, transform.position.z));
        Ray ray = cam.ScreenPointToRay(new Vector3(screenPoint.x, screenPoint.y, 0f));
        if (!field.Raycast(ray, out float enter))
            return false;

        world = ray.GetPoint(enter);
        return true;
    }

    void FixedUpdate()
    {
        Vector3 goal = new Vector3(targetX, PlayArea.PaddleY, transform.position.z);

        // A smooth, frame-rate independent way of moving towards a target.
        float t = 1f - Mathf.Exp(-followSpeed * Time.fixedDeltaTime);
        rb.MovePosition(Vector3.Lerp(rb.position, goal, t));
    }

    /// <summary>Used by the demo mode: roll to a position.</summary>
    public void MoveTo(float x)
    {
        targetX = x;
    }

    /// <summary>Recoil, muzzle flash and the Blender "Fire" animation.</summary>
    public void PlayFire()
    {
        if (rig == null)
            return;

        rig.PlayFire();
        rig.Recoil(recoilDistance);
    }

    public void PlayCatch()
    {
        if (rig != null)
            rig.PlayCatch();
    }
}
