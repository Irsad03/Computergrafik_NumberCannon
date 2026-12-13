using UnityEngine;

// Screen shake in real time (runs during freeze), returns to start; usually via Juice.Shake
public class CameraShake : MonoBehaviour
{
    [Tooltip("Degrees the camera tilts per unit of shake strength.")]
    public float rollPerUnit = 14f;

    Vector3 homePosition;       // rest position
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

        // Keep the stronger shake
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
            // End exactly at home, no drift
            shaking = false;
            transform.localPosition = homePosition;
            transform.localRotation = homeRotation;
            return;
        }

        // Fade out 1 -> 0
        float falloff = 1f - elapsed / duration;
        float s = strength * falloff * falloff;

        Vector2 offset = Random.insideUnitCircle * s;
        transform.localPosition = homePosition + new Vector3(offset.x, offset.y, 0f);
        transform.localRotation = homeRotation * Quaternion.Euler(0f, 0f, Random.Range(-1f, 1f) * s * rollPerUnit);
    }
}
