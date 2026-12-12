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
/// The player chooses how much of it they want (Settings > Effects, also in
/// the pause menu). That one setting is "Level":
///
///     0 Off ...... no shake, no flash, no freeze, no smoke, no cinema effects
///     1 Light .... gentle shakes and short freezes, NO flashes, no slow motion
///     2 Normal ... as designed
///     3 Max ...... everything stronger
///
/// "Intensity" is the matching strength factor that the other scripts use.
/// </summary>
public static class Juice
{
    public const int Off = 0, Light = 1, Normal = 2, Max = 3;

    public static readonly string[] LevelNames = { "Off", "Light", "Normal", "Max" };
    static readonly float[] LevelStrength = { 0f, 0.45f, 1f, 1.5f };

    const string PrefKey = "nc_effects";
    static int level = -1;

    /// <summary>The effects level chosen in the settings (0 .. 3). Saved.</summary>
    public static int Level
    {
        get
        {
            // per child (GameSession.Key); the value of the computer as long as the child has none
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

    /// <summary>Another child logged in: read the level again (GameSession.OnPlayerChanged).</summary>
    public static void Reload()
    {
        level = -1;
    }

    /// <summary>Strength of all effects: 0 = off, 1 = as designed, 1.5 = max.</summary>
    public static float Intensity
    {
        get { return LevelStrength[Level]; }
    }

    /// <summary>Intensity, but never more than "cap" (for effects that must not grow without end).</summary>
    public static float Capped(float cap)
    {
        return Mathf.Min(Intensity, cap);
    }

    /// <summary>Screen flashes are only used from "Normal" up (kinder to sensitive eyes).</summary>
    public static bool FlashesOn
    {
        get { return Level >= Normal; }
    }

    /// <summary>Cinema effects and slow motion are only used from "Normal" up.</summary>
    public static bool CinemaOn
    {
        get { return Level >= Normal; }
    }

    /// <summary>Smoke, dust, flames and other extra particles. Off only at level "Off".</summary>
    public static bool ParticlesOn
    {
        get { return Level > Off; }
    }

    /// <summary>The name of the current level, for the menus.</summary>
    public static string LevelName
    {
        get { return LevelNames[Level]; }
    }

    /// <summary>Next / previous level, wrapping around (for LEFT / RIGHT in the menus).</summary>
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

    /// <summary>Hit stop: time almost stands still for "seconds" (real time). Ignored while paused.</summary>
    public static void Freeze(float seconds)
    {
        if (Intensity <= 0f || seconds <= 0f || Time.timeScale <= 0f)
            return;

        // Light: half as long, Max: a quarter longer.
        Runner.Freeze(seconds * Capped(1.25f));
    }

    /// <summary>The whole screen lights up in "color" (its alpha = how strong) and fades out.</summary>
    public static void Flash(Color color, float seconds)
    {
        if (!FlashesOn)
            return;

        color.a = Mathf.Clamp01(color.a * Capped(1.3f));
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
