using UnityEngine;

// Copies a Blender empty's motion (delta to rest pose) onto a direct child, e.g. brick drop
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

    Matrix4x4 driverRestInverse;     // empty rest pose, local space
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

    // Empty transform, local space
    Matrix4x4 DriverMatrix()
    {
        return transform.worldToLocalMatrix * driver.localToWorldMatrix;
    }

    // Hide target, wait, play clip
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

    // After animation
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

        // Delta from rest pose
        Matrix4x4 delta = DriverMatrix() * driverRestInverse;

        Vector3 forward = delta.GetColumn(2);
        Vector3 up = delta.GetColumn(1);
        Quaternion turn = forward.sqrMagnitude > 1e-8f && up.sqrMagnitude > 1e-8f
            ? Quaternion.LookRotation(forward, up)
            : Quaternion.identity;

        // Scale along target axes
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
        // Never leave target hidden / squashed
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
