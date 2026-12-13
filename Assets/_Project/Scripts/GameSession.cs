using UnityEngine;

// Persistent state (PlayerPrefs): current world/wall, stars, best scores, settings
public static class GameSession
{
    // All worlds: 5 times/division, 3 plus/minus
    public static int WorldCount
    {
        get { return MathWorld.All.Length; }
    }

    public const int LevelsPerWorld = 5;
    public const int StarsToUnlock = 10;    // of 15 per world

    // --- Current game ---
    public static int World;
    public static int Level;

    // Title opens world map
    public static bool OpenWorldMap;

    // --- Settings (per child, computer value as fallback) ---

    static int GetSetting(string key, int fallback)
    {
        return PlayerPrefs.GetInt(Key(key), PlayerPrefs.GetInt(key, fallback));
    }

    static float GetSetting(string key, float fallback)
    {
        return PlayerPrefs.GetFloat(Key(key), PlayerPrefs.GetFloat(key, fallback));
    }

    // 0 = adaptive, 1 = always on, 2 = off
    public static int AimHelpMode
    {
        get { return Mathf.Clamp(GetSetting("nc_aimMode", 0), 0, 2); }
        set { PlayerPrefs.SetInt(Key("nc_aimMode"), value); }
    }

    // Adaptive step: 0 full, 1 short, 2 none
    public static int AimHelpLevel
    {
        get { return PlayerPrefs.GetInt(Key("nc_aimLevel"), 0); }
        set { PlayerPrefs.SetInt(Key("nc_aimLevel"), Mathf.Clamp(value, 0, 2)); }
    }

    // Aim help in use (0-2)
    public static int EffectiveAimHelp
    {
        get
        {
            if (AimHelpMode == 1) return 0;
            if (AimHelpMode == 2) return 2;
            return AimHelpLevel;
        }
    }

    // Master volume 0-1, kept when muted
    public static float Volume
    {
        get { return GetSetting("nc_volume", 0.8f); }
        set
        {
            PlayerPrefs.SetFloat(Key("nc_volume"), Mathf.Clamp01(value));
            ApplyAudio();
        }
    }

    // Mute all (key M or Settings)
    public static bool Muted
    {
        get { return GetSetting("nc_muted", 0) == 1; }
        set
        {
            PlayerPrefs.SetInt(Key("nc_muted"), value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyAudio();
        }
    }

    // Music on/off, effects stay
    public static bool MusicOn
    {
        get { return GetSetting("nc_music", 1) == 1; }
        set
        {
            PlayerPrefs.SetInt(Key("nc_music"), value ? 1 : 0);
            if (AudioManager.Instance != null)
                AudioManager.Instance.RefreshMusic();
        }
    }

    // Volume + mute to AudioListener
    public static void ApplyAudio()
    {
        AudioListener.volume = Muted ? 0f : Mathf.Clamp01(Volume);
    }

    // Other child: load their settings
    public static void OnPlayerChanged()
    {
        Juice.Reload();
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.RefreshMute();
            AudioManager.Instance.RefreshMusic();
        }
        else
        {
            ApplyAudio();
        }
    }

    // --- Progress (per child) ---
    public static string Key(string key)
    {
        return PlayerProfile.HasName ? key + "@" + PlayerProfile.Name.ToLowerInvariant() : key;
    }

    public static int GetStars(int world, int level)
    {
        return PlayerPrefs.GetInt(Key("nc_stars_" + world + "_" + level), 0);
    }

    // Stars never decrease
    public static void SetStars(int world, int level, int stars)
    {
        if (stars > GetStars(world, level))
            PlayerPrefs.SetInt(Key("nc_stars_" + world + "_" + level), stars);
    }

    public static int WorldStars(int world)
    {
        int sum = 0;
        for (int l = 0; l < LevelsPerWorld; l++)
            sum += GetStars(world, l);
        return sum;
    }

    // --- Playable walls: class = teacher decides, else 10 of 15 stars ---

    // Teacher controls walls
    public static bool TeacherControlled
    {
        get { return PlayerProfile.InClass; }
    }

    // Wall playable?
    public static bool IsWallOpen(int world, int level)
    {
        if (TeacherControlled)
            return PlayerProfile.IsWallOpen(world * LevelsPerWorld + level);

        return IsUnlocked(world);
    }

    // World open if 1+ wall playable
    public static bool IsUnlocked(int world)
    {
        if (TeacherControlled)
        {
            for (int l = 0; l < LevelsPerWorld; l++)
                if (PlayerProfile.IsWallOpen(world * LevelsPerWorld + l))
                    return true;
            return false;
        }

        if (world <= 0 || MathWorld.All[world].openFromStart)
            return true;

        return WorldStars(world - 1) >= StarsToUnlock;
    }

    // Next playable wall, stays on this world's path
    public static bool NextOpenWall(int world, int level, out int nextWorld, out int nextLevel)
    {
        for (int i = world * LevelsPerWorld + level + 1; i < WorldCount * LevelsPerWorld; i++)
        {
            int w = i / LevelsPerWorld, l = i % LevelsPerWorld;
            if (w != world && MathWorld.All[w].openFromStart)
                break;   // start of another path

            if (IsWallOpen(w, l))
            {
                nextWorld = w;
                nextLevel = l;
                return true;
            }
        }

        nextWorld = world;
        nextLevel = level;
        return false;
    }

    public static int GetBest(int world, int level)
    {
        return PlayerPrefs.GetInt(Key("nc_best_" + world + "_" + level), 0);
    }

    // True on new personal best
    public static bool SubmitScore(int world, int level, int score)
    {
        if (score <= GetBest(world, level))
            return false;

        PlayerPrefs.SetInt(Key("nc_best_" + world + "_" + level), score);
        return true;
    }

    // First open wall without stars (else first open)
    public static int NextOpenLevel(int world)
    {
        for (int l = 0; l < LevelsPerWorld; l++)
            if (IsWallOpen(world, l) && GetStars(world, l) == 0)
                return l;

        for (int l = 0; l < LevelsPerWorld; l++)
            if (IsWallOpen(world, l))
                return l;

        return 0;
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    // Reset stars, scores, teacher log; keep settings
    public static void ResetProgress()
    {
        for (int w = 0; w < WorldCount; w++)
        {
            for (int l = 0; l < LevelsPerWorld; l++)
            {
                PlayerPrefs.DeleteKey(Key("nc_stars_" + w + "_" + l));
                PlayerPrefs.DeleteKey(Key("nc_best_" + w + "_" + l));
            }
        }

        PlayerPrefs.DeleteKey(Key("nc_aimLevel"));
        TeacherLog.Clear();
        PlayerPrefs.Save();
    }
}
