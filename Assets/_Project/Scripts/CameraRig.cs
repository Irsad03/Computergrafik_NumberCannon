using UnityEngine;

/// <summary>
/// Gives the scene its slight 3D look.
///
/// The camera is a PERSPECTIVE camera that looks at the play field from a
/// little above (tilt), so you see the tops of the cannon, the parapet and
/// the undersides of the lintel. This object is the parent of the camera:
/// it moves, the camera child keeps its local position for the shake.
///
/// Two calm movements show the depth (parallax of the background layers):
///   follow ... the camera drifts a little after the cannon (game) or the
///              selected button (title). Only when the player moves
///              something - no idle animation ("calm during aiming").
///   kick ..... a short push backwards when the cannon fires.
///
/// The camera always keeps looking at the centre of the play field, so the
/// play field stays where it is and only things in front of or behind it
/// slide a little.
/// </summary>
public class CameraRig : MonoBehaviour
{
    public static CameraRig Instance { get; private set; }

    [Header("Home view")]
    [Tooltip("The point the camera looks at: the centre of the play field.")]
    public Vector3 target = Vector3.zero;
    [Tooltip("Distance from the camera to the target, in units. Closer = stronger perspective.")]
    public float distance = 15f;
    [Tooltip("Tilt in degrees. Positive = the camera is above the target and looks down.")]
    public float pitch = 8f;
    [Tooltip("Turn in degrees. Positive = the camera is to the left and looks to the right.")]
    public float yaw = 0f;

    [Header("Field of view (only without CameraFit)")]
    [Tooltip("Height of the visible area at the target, used when no CameraFit sets the field of view.")]
    public float viewHeightAtTarget = 10.8f;

    [Header("Follow")]
    [Tooltip("Optional: the camera drifts after this object (the cannon).")]
    public Transform follow;
    [Tooltip("How much of the followed object's offset the camera copies (x, y).")]
    public Vector2 followFactor = new Vector2(0.1f, 0f);
    [Tooltip("Set by code (title menu): an extra offset of the camera, in units.")]
    public Vector2 offset;
    [Tooltip("How quickly the camera catches up. Small = lazy and smooth.")]
    public float smoothing = 3f;

    [Header("Kick when firing")]
    public float kickReturn = 6f;

    Vector2 currentOffset;
    float kick;

    public Vector3 HomePosition { get; private set; }
    public Quaternion HomeRotation { get; private set; }

    void Awake()
    {
        Instance = this;
        ComputeHome();
        currentOffset = WantedOffset();
        Apply();

        Camera cam = GetComponentInChildren<Camera>();
        if (cam != null && cam.GetComponent<CameraFit>() == null)
            cam.fieldOfView = 2f * Mathf.Atan(viewHeightAtTarget * 0.5f / distance) * Mathf.Rad2Deg;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void ComputeHome()
    {
        HomeRotation = Quaternion.Euler(pitch, yaw, 0f);
        HomePosition = target - HomeRotation * Vector3.forward * distance;
    }

    Vector2 WantedOffset()
    {
        Vector2 wanted = offset;
        if (follow != null)
        {
            wanted.x += (follow.position.x - target.x) * followFactor.x;
            wanted.y += (follow.position.y - target.y) * followFactor.y;
        }
        return wanted;
    }

    /// <summary>A short push backwards (cannon recoil). 0.3 is a good value.</summary>
    public static void Kick(float amount)
    {
        amount *= Juice.Capped(1.25f);   // Settings > Effects
        if (Instance != null && amount > 0f)
            Instance.kick = Mathf.Max(Instance.kick, amount);
    }

    void LateUpdate()
    {
        float t = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
        currentOffset = Vector2.Lerp(currentOffset, WantedOffset(), t);
        kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-kickReturn * Time.unscaledDeltaTime));
        Apply();
    }

    void Apply()
    {
        // Move sideways / up in the camera's own plane, then look at the target again.
        Vector3 position = HomePosition
                           + HomeRotation * new Vector3(currentOffset.x, currentOffset.y, -kick);
        transform.position = position;
        transform.rotation = Quaternion.LookRotation(target - position, Vector3.up);
    }
}
