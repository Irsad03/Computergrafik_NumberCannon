using UnityEngine;

/// <summary>
/// Everything that must survive a scene change or a restart of the game:
/// which world and wall is being played, the stars, the best scores and
/// the settings. It is saved with PlayerPrefs (a small key/value store that
/// Unity keeps on the computer).
///
/// "static" means there is exactly one of it and every script can reach it:
///     GameSession.World, GameSession.GetStars(0, 2), ...
/// </summary>
public static class GameSession
{
    /// <summary>All worlds (MathWorld.All): 5 for multiplying and dividing, 3 for plus and minus.</summary>
    public static int WorldCount
    {
        get { return MathWorld.All.Length; }
    }

    public const int LevelsPerWorld = 5;
    public const int StarsToUnlock = 10;    // of 15 per world

    // ---- what is being played right now ---------------------------------
    public static int World;
    public static int Level;

    /// <summary>Set before going back to the title so it opens the world map.</summary>
    public static bool OpenWorldMap;

    // ---- settings --------------------------------------------------------
    // Every setting belongs to the child who plays (PlayerProfile), like the
    // stars. A child without an own value yet gets the value of the computer
    // (what was set before settings were stored per child).

    static int GetSetting(string key, int fallback)
    {
        return PlayerPrefs.GetInt(Key(key), PlayerPrefs.GetInt(key, fallback));
    }

    static float GetSetting(string key, float fallback)
    {
        return PlayerPrefs.GetFloat(Key(key), PlayerPrefs.GetFloat(key, fallback));
    }

    /// <summary>0 = adaptive (fades as the child gets better), 1 = always on, 2 = off.</summary>
    public static int AimHelpMode
    {
        get { return Mathf.Clamp(GetSetting("nc_aimMode", 0), 0, 2); }
        set { PlayerPrefs.SetInt(Key("nc_aimMode"), value); }
    }

    /// <summary>The adaptive step: 0 = full trajectory, 1 = short line, 2 = none.</summary>
    public static int AimHelpLevel
    {
        get { return PlayerPrefs.GetInt(Key("nc_aimLevel"), 0); }
        set { PlayerPrefs.SetInt(Key("nc_aimLevel"), Mathf.Clamp(value, 0, 2)); }
    }

    /// <summary>The aim help that is actually used right now (0, 1 or 2).</summary>
    public static int EffectiveAimHelp
    {
        get
        {
            if (AimHelpMode == 1) return 0;
            if (AimHelpMode == 2) return 2;
            return AimHelpLevel;
        }
    }

    /// <summary>Master volume, 0 .. 1. Muting keeps this value.</summary>
    public static float Volume
    {
        get { return GetSetting("nc_volume", 0.8f); }
        set
        {
            PlayerPrefs.SetFloat(Key("nc_volume"), Mathf.Clamp01(value));
            ApplyAudio();
        }
    }

    /// <summary>Mute mode: no sound at all (effects, voice, music). Key M or Settings.</summary>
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

    /// <summary>Background music on or off (the sound effects stay). Settings > Music.</summary>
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

    /// <summary>Hands volume and mute to Unity's single listener.</summary>
    public static void ApplyAudio()
    {
        AudioListener.volume = Muted ? 0f : Mathf.Clamp01(Volume);
    }

    /// <summary>Another child logged in: use that child's sound, music and effects.</summary>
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

    // ---- progress --------------------------------------------------------
    // Stars, best scores, the adaptive aim help and all settings belong to the
    // child who plays (PlayerProfile), so several children can share one computer.
    public static string Key(string key)
    {
        return PlayerProfile.HasName ? key + "@" + PlayerProfile.Name.ToLowerInvariant() : key;
    }

    public static int GetStars(int world, int level)
    {
        return PlayerPrefs.GetInt(Key("nc_stars_" + world + "_" + level), 0);
    }

    /// <summary>Stores the stars of a wall. Stars never go down again.</summary>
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

    // ---- which walls may be played --------------------------------------
    //
    // In a class (PlayerProfile.InClass) the TEACHER decides: every wall is
    // opened or locked in the dashboard, stars do not unlock anything.
    // Without a class the old rule holds: 10 of 15 stars open the next world.
    // The first world of a path (Sandstone Gate, Plus Palisade) is always open.

    /// <summary>True when the teacher opens and locks the walls.</summary>
    public static bool TeacherControlled
    {
        get { return PlayerProfile.InClass; }
    }

    /// <summary>May this wall be played?</summary>
    public static bool IsWallOpen(int world, int level)
    {
        if (TeacherControlled)
            return PlayerProfile.IsWallOpen(world * LevelsPerWorld + level);

        return IsUnlocked(world);
    }

    /// <summary>A world is open when at least one of its walls may be played.</summary>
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

    /// <summary>
    /// The next wall after this one that may be played (also in the next
    /// worlds). It stays on the path of this world: after Term Tower the
    /// game does not jump to Plus Palisade.
    /// </summary>
    public static bool NextOpenWall(int world, int level, out int nextWorld, out int nextLevel)
    {
        for (int i = world * LevelsPerWorld + level + 1; i < WorldCount * LevelsPerWorld; i++)
        {
            int w = i / LevelsPerWorld, l = i % LevelsPerWorld;
            if (w != world && MathWorld.All[w].openFromStart)
                break;   // the start of another path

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

    /// <summary>Returns true when this is a new personal best.</summary>
    public static bool SubmitScore(int world, int level, int score)
    {
        if (score <= GetBest(world, level))
            return false;

        PlayerPrefs.SetInt(Key("nc_best_" + world + "_" + level), score);
        return true;
    }

    /// <summary>The first open wall of a world that has no star yet (else the first open wall).</summary>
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

    /// <summary>Deletes stars, best scores and the teacher log. Settings are kept.</summary>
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
