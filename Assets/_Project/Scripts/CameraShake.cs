using UnityEngine;

/// <summary>
/// "Screen shake": the camera jumps around and tilts for a moment, then
/// returns to exactly where it started.
///
/// Any script can trigger it, for example when a brick breaks:
///     Camera.main.GetComponent&lt;CameraShake&gt;().Shake(0.05f, 0.1f);
/// or simply through Juice.Shake(...).
///
/// "strength" is how far the camera moves (in units), "duration" is how long
/// the shake lasts (in seconds). A weak shake never cuts off a strong one
/// that is still running. The shake runs in real time, so it keeps going
/// during a freeze frame (Juice.Freeze) - that is what makes a hit feel heavy.
/// </summary>
public class CameraShake : MonoBehaviour
{
    [Tooltip("Degrees the camera tilts per unit of shake strength.")]
    public float rollPerUnit = 14f;

    Vector3 homePosition;       // the position the camera always returns to
    Quaternion homeRotation;
    float strength;
    float duration;
    float elapsed;
    bool shaking;

    void Awake()
    {
        homePosition = transform.localPosition;
        homeRotation = transform.localRotation;
    }

    public void Shake(float newStrength, float newDuration)
    {
        if (newDuration <= 0f)
            return;

        // Keep the stronger of the running and the new shake.
        if (newStrength < Remaining)
            return;

        strength = newStrength;
        duration = newDuration;
        elapsed = 0f;
        shaking = true;
    }

    float Remaining
    {
        get { return shaking ? strength * (1f - Mathf.Clamp01(elapsed / duration)) : 0f; }
    }

    void LateUpdate()
    {
        if (!shaking)
            return;

        elapsed += Time.unscaledDeltaTime;
        if (elapsed >= duration)
        {
            // Always end exactly where we started, otherwise the camera would
            // slowly drift away from the play field.
            shaking = false;
            transform.localPosition = homePosition;
            transform.localRotation = homeRotation;
            return;
        }

        // The shake gets weaker the longer it runs (1 -> 0), and ends softly.
        float falloff = 1f - elapsed / duration;
        float s = strength * falloff * falloff;

        Vector2 offset = Random.insideUnitCircle * s;
        transform.localPosition = homePosition + new Vector3(offset.x, offset.y, 0f);
        transform.localRotation = homeRotation * Quaternion.Euler(0f, 0f, Random.Range(-1f, 1f) * s * rollPerUnit);
    }
}
