using UnityEngine;
using UnityEngine.UI;

// Game feel: shake, freeze, flash; level 0 Off, 1 Light, 2 Normal, 3 Max
public static class Juice
{
    public const int Off = 0, Light = 1, Normal = 2, Max = 3;

    public static readonly string[] LevelNames = { "Off", "Light", "Normal", "Max" };
    static readonly float[] LevelStrength = { 0f, 0.45f, 1f, 1.5f };

    const string PrefKey = "nc_effects";
    static int level = -1;

    // Effects level 0-3 (saved)
    public static int Level
    {
        get
        {
            // Per child, computer value as fallback
            if (level < 0)
                level = Mathf.Clamp(PlayerPrefs.GetInt(GameSession.Key(PrefKey), PlayerPrefs.GetInt(PrefKey, Normal)), Off, Max);
            return level;
        }
        set
        {
            level = Mathf.Clamp(value, Off, Max);
            PlayerPrefs.SetInt(GameSession.Key(PrefKey), level);
        }
    }

    // Other child: reload level
    public static void Reload()
    {
        level = -1;
    }

    // 0 off, 1 normal, 1.5 max
    public static float Intensity
    {
        get { return LevelStrength[Level]; }
    }

    // Intensity, capped
    public static float Capped(float cap)
    {
        return Mathf.Min(Intensity, cap);
    }

    // Flashes from Normal up
    public static bool FlashesOn
    {
        get { return Level >= Normal; }
    }

    // Cinema + slow motion from Normal up
    public static bool CinemaOn
    {
        get { return Level >= Normal; }
    }

    // Extra particles, off only at Off
    public static bool ParticlesOn
    {
        get { return Level > Off; }
    }

    // Level name for menus
    public static string LevelName
    {
        get { return LevelNames[Level]; }
    }

    // Next / previous level, wraps
    public static void Step(int step)
    {
        Level = (Level + step + LevelNames.Length) % LevelNames.Length;
    }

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

    // Hit stop (real time), ignored while paused
    public static void Freeze(float seconds)
    {
        if (Intensity <= 0f || seconds <= 0f || Time.timeScale <= 0f)
            return;

        // Light: half, Max: +25 %
        Runner.Freeze(seconds * Capped(1.25f));
    }

    // Screen flash (alpha = strength)
    public static void Flash(Color color, float seconds)
    {
        if (!FlashesOn)
            return;

        color.a = Mathf.Clamp01(color.a * Capped(1.3f));
        Runner.Flash(color, seconds);
    }
}

// Runs freeze + flash, one per scene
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

        // Restore only if unchanged (pause sets 0)
        if (Mathf.Approximately(Time.timeScale, FrozenScale))
            Time.timeScale = 1f;
    }

    void OnDestroy()
    {
        if (freezing)
            EndFreeze();
    }
}
