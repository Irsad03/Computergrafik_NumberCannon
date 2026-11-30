using UnityEngine;

/// <summary>
/// Copies the movement of an animated Blender empty onto another object.
///
/// Used for the build-up of a new wall: BrickDrop.fbx only contains an empty
/// ("Brick_Drop") that falls, squashes and settles (Blender clip "Drop",
/// BlenderSource/scripts/build_juice.py). This script plays that clip and puts
/// the same movement on the brick's "Visual", so the real brick - with its
/// texture and task plaque - falls into place.
///
/// It works with the CHANGE of the empty compared to its rest pose (frame 0),
/// measured in the space of this object. That way it does not matter how the
/// FBX import turned the axes of the empty.
///
/// Rules: "target" must be a direct child of this object, and its axes must
/// line up with this object's axes (a 180 degree turn like "Visual" is fine).
/// </summary>
public class BlenderMotion : MonoBehaviour
{
    [Header("Blender")]
    [Tooltip("Animation component of the imported model that contains the clip.")]
    public Animation driverAnimation;

    [Tooltip("The animated empty inside that model.")]
    public Transform driver;

    public string clipName = "Drop";

    [Header("Target")]
    [Tooltip("The object that gets the movement (direct child of this object).")]
    public Transform target;

    Matrix4x4 driverRestInverse;     // rest pose of the empty, in the space of this object
    Vector3 restPosition;
    Quaternion restRotation;
    Vector3 restScale;
    bool captured;
    bool waiting;
    bool playing;
    float startTime;

    void Awake()
    {
        Capture();
    }

    void Capture()
    {
        if (captured || driver == null || target == null)
            return;

        driverRestInverse = DriverMatrix().inverse;
        restPosition = target.localPosition;
        restRotation = target.localRotation;
        restScale = target.localScale;
        captured = true;

        if (driverAnimation != null)
            driverAnimation.playAutomatically = false;
    }

    /// <summary>The empty's transform relative to this object.</summary>
    Matrix4x4 DriverMatrix()
    {
        return transform.worldToLocalMatrix * driver.localToWorldMatrix;
    }

    /// <summary>Hides the target, waits "delay" seconds, then plays the clip on it.</summary>
    public void Play(float delay)
    {
        Capture();
        if (!captured || driverAnimation == null || driverAnimation.GetClip(clipName) == null)
            return;

        startTime = Time.time + Mathf.Max(0f, delay);
        waiting = true;
        playing = false;
        target.gameObject.SetActive(false);
    }

    void Update()
    {
        if (!waiting || Time.time < startTime)
            return;

        waiting = false;
        playing = true;
        target.gameObject.SetActive(true);
        driverAnimation.Stop();
        driverAnimation.Play(clipName);
    }

    // LateUpdate runs after the animation has moved the empty this frame.
    void LateUpdate()
    {
        if (!playing)
            return;

        if (!driverAnimation.isPlaying)
        {
            playing = false;
            ResetTarget();
            return;
        }

        // How the empty moved away from its rest pose (position, rotation, scale).
        Matrix4x4 delta = DriverMatrix() * driverRestInverse;

        Vector3 forward = delta.GetColumn(2);
        Vector3 up = delta.GetColumn(1);
        Quaternion turn = forward.sqrMagnitude > 1e-8f && up.sqrMagnitude > 1e-8f
            ? Quaternion.LookRotation(forward, up)
            : Quaternion.identity;

        // Stretch along each axis of the target (lengths of its axes after the change).
        Vector3 axisX = restRotation * Vector3.right;
        Vector3 axisY = restRotation * Vector3.up;
        Vector3 axisZ = restRotation * Vector3.forward;
        Vector3 stretch = new Vector3(
            delta.MultiplyVector(axisX).magnitude,
            delta.MultiplyVector(axisY).magnitude,
            delta.MultiplyVector(axisZ).magnitude);

        target.localPosition = delta.MultiplyPoint3x4(restPosition);
        target.localRotation = turn * restRotation;
        target.localScale = Vector3.Scale(restScale, stretch);
    }

    void ResetTarget()
    {
        target.localPosition = restPosition;
        target.localRotation = restRotation;
        target.localScale = restScale;
    }

    void OnDisable()
    {
        // Never leave the target hidden or half-squashed.
        if (!captured)
            return;

        if (waiting && target != null)
            target.gameObject.SetActive(true);

        waiting = false;
        playing = false;
        if (target != null)
            ResetTarget();
    }
}
