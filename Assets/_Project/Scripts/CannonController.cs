using UnityEngine;

// Cannon (paddle replacement): READY = aim, PLAYING = follow mouse + catch ball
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

    // Off in demo mode
    [HideInInspector] public bool inputEnabled = true;

    Camera cam;
    Rigidbody rb;
    Collider[] colliders;
    float halfWidth;       // half carriage width
    float targetX;         // target x
    float barrelLength;    // pivot -> muzzle
    bool keyboardAim;      // arrow keys aiming
    bool pointerMoves;     // mouse moving

    void Awake()
    {
        cam = Camera.main;

        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;   // moved by code
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

        colliders = GetComponentsInChildren<Collider>();

        BoxCollider carriage = GetComponent<BoxCollider>();
        halfWidth = carriage != null ? carriage.size.x * 0.5f : 1.1f;

        targetX = transform.position.x;

        if (rig != null)
            barrelLength = Vector3.Distance(rig.PivotPosition, rig.MuzzlePosition);
    }

    // All cannon colliders
    public Collider[] Colliders
    {
        get { return colliders; }
    }

    // Barrel direction
    public Vector3 AimDirection
    {
        get { return rig != null ? rig.AimDirection : Vector3.up; }
    }

    // Muzzle centre (loaded ball)
    public Vector3 BallRestPosition
    {
        get
        {
            Vector3 pivot = rig != null ? rig.PivotPosition : transform.position;
            // Slightly in front, number readable
            Vector3 p = pivot + AimDirection * (barrelLength + 0.2f);
            p.z = 0f;
            return p;
        }
    }

    // Max roll distance (x)
    public float MoveLimit
    {
        get { return PlayArea.HalfWidth - halfWidth - 0.1f; }
    }

    // Shot origin + direction for x / angle (reachability)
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

        // Stay inside the field
        float limit = MoveLimit;

        if (!inputEnabled || Time.timeScale == 0f)
        {
            targetX = Mathf.Clamp(targetX, -limit, limit);
            return;
        }

        if (state == GameState.Playing)
        {
            // --- Catching: like a paddle ---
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
            // --- Aiming ---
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
                // Barrel to mouse
                Vector3 toPointer = world - rig.PivotPosition;
                if (toPointer.y > 0.1f)
                    AimAngle = Mathf.Atan2(toPointer.x, toPointer.y) * Mathf.Rad2Deg;
                else
                    AimAngle = Mathf.Sign(toPointer.x) * maxAimAngle;
            }
        }

        targetX = Mathf.Clamp(targetX, -limit, limit);
    }

    // Mouse -> point on field
    bool TryPointerWorld(out Vector3 world)
    {
        world = Vector3.zero;

        if (cam == null || !InputCompat.TryGetPointer(out Vector2 screenPoint))
            return false;

        // Tilted camera: ray to field plane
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

        // Smooth, frame-rate independent
        float t = 1f - Mathf.Exp(-followSpeed * Time.fixedDeltaTime);
        rb.MovePosition(Vector3.Lerp(rb.position, goal, t));
    }

    // Demo mode: roll to x
    public void MoveTo(float x)
    {
        targetX = x;
    }

    // Recoil, flash, Blender "Fire"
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
