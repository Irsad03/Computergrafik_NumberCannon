using System.Collections;
using UnityEngine;

/// <summary>
/// Small "screen shake" effect: the camera wiggles for a moment, then returns
/// to exactly where it started.
///
/// Any script can trigger it, for example when a brick breaks:
///     Camera.main.GetComponent&lt;CameraShake&gt;().Shake(0.05f, 0.1f);
///
/// "strength" is how far the camera moves (in units), "duration" is how long
/// the shake lasts (in seconds).
/// </summary>
public class CameraShake : MonoBehaviour
{
    Vector3 homePosition;   // the position the camera always returns to
    Coroutine runningShake; // keeps track of a shake that is already playing

    void Awake()
    {
        homePosition = transform.localPosition;
    }

    public void Shake(float strength, float duration)
    {
        // If a shake is already running, stop it so the new one can take over.
        if (runningShake != null)
            StopCoroutine(runningShake);

        runningShake = StartCoroutine(ShakeRoutine(strength, duration));
    }

    IEnumerator ShakeRoutine(float strength, float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            // The shake gets weaker the longer it runs (1 -> 0).
            float falloff = 1f - (elapsed / duration);

            // A random point inside a circle of radius "strength".
            Vector2 offset = Random.insideUnitCircle * strength * falloff;
            transform.localPosition = homePosition + new Vector3(offset.x, offset.y, 0f);

            yield return null; // wait for the next frame
        }

        // Always end exactly where we started, otherwise the camera would
        // slowly drift away from the play field.
        transform.localPosition = homePosition;
        runningShake = null;
    }
}
