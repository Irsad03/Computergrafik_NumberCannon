using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The "game feel" toolbox: screen shake, freeze frames and screen flashes.
/// One place, so every big moment of the game can use the same three tools:
///
///     Juice.Shake(0.4f, 0.35f);                  // camera shakes (units, seconds)
///     Juice.Freeze(0.08f);                       // the game stops for a moment (hit stop)
///     Juice.Flash(new Color(1f, 0.6f, 0.1f, 0.4f), 0.25f);   // the screen lights up
///
/// "Intensity" scales all of it at once (1 = as designed, 0 = off).
/// </summary>
public static class Juice
{
    /// <summary>Global strength of shakes and flashes. 1 = as designed.</summary>
    public static float Intensity = 1f;

    static JuiceRunner runner;

    static JuiceRunner Runner
    {
        get
        {
            if (runner == null)
                runner = new GameObject("Juice").AddComponent<JuiceRunner>();
            return runner;
        }
    }

    public static void Shake(float strength, float duration)
    {
        if (Intensity <= 0f || Camera.main == null)
            return;

        CameraShake shake = Camera.main.GetComponent<CameraShake>();
        if (shake != null)
            shake.Shake(strength * Intensity, duration);
    }

    /// <summary>Hit stop: time almost stands still for "seconds" (real time). Ignored while paused.</summary>
    public static void Freeze(float seconds)
    {
        if (Intensity <= 0f || seconds <= 0f || Time.timeScale <= 0f)
            return;

        Runner.Freeze(seconds);
    }

    /// <summary>The whole screen lights up in "color" (its alpha = how strong) and fades out.</summary>
    public static void Flash(Color color, float seconds)
    {
        if (Intensity <= 0f)
            return;

        color.a = Mathf.Clamp01(color.a * Intensity);
        Runner.Flash(color, seconds);
    }
}

/// <summary>Runs the freeze frames and the flash for Juice. Created automatically, one per scene.</summary>
public class JuiceRunner : MonoBehaviour
{
    const float FrozenScale = 0.03f;

    float freezeUntil;
    bool freezing;

    Image flash;
    Color flashColor;
    float flashAge;
    float flashLength;

    public void Freeze(float seconds)
    {
        if (GameManager.Instance != null && GameManager.Instance.Paused)
            return;

        freezeUntil = Mathf.Max(freezeUntil, Time.unscaledTime + seconds);
        if (!freezing)
        {
            freezing = true;
            Time.timeScale = FrozenScale;
        }
    }

    public void Flash(Color color, float seconds)
    {
        if (flash == null)
        {
            Canvas canvas = UIKit.CreateCanvas("Juice Flash", 50, transform);
            flash = UIKit.Veil(canvas.transform, Color.clear);
        }

        flashColor = color;
        flashLength = Mathf.Max(0.01f, seconds);
        flashAge = 0f;
        flash.enabled = true;
    }

    void Update()
    {
        if (freezing && Time.unscaledTime >= freezeUntil)
            EndFreeze();

        if (flash != null && flash.enabled)
        {
            flashAge += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(flashAge / flashLength);
            Color c = flashColor;
            c.a *= k * k;
            flash.color = c;
            if (k <= 0f)
                flash.enabled = false;
        }
    }

    void EndFreeze()
    {
        freezing = false;

        // Only give time back if nobody else changed it meanwhile (the pause menu sets 0).
        if (Mathf.Approximately(Time.timeScale, FrozenScale))
            Time.timeScale = 1f;
    }

    void OnDestroy()
    {
        if (freezing)
            EndFreeze();
    }
}
