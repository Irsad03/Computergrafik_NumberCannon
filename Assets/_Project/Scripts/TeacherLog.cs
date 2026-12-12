using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// The "click / tap stream" for the teacher.
///
/// While a child plays, the game quietly writes down:
///   - which brick was aimed at first and how long the child aimed,
///   - whether the first brick a ball touched was the right one,
///   - how often a ball bounced off each task,
///   - the two reflection answers after every wall.
///
/// That shows calculating versus guessing. Everything is stored in one JSON
/// file per child (teacher_log_<name>.json). In a class it is also sent to
/// Supabase (CloudSync), where the teacher sees it in the dashboard.
/// </summary>
public static class TeacherLog
{
    [Serializable]
    public class TaskStat
    {
        public string task;
        public string table;
        public int world;
        public int firstHits;     // first brick of a shot, and it was right
        public int firstMisses;   // first brick of a shot, and it was wrong
        public int bursts;        // every time the task was solved
        public int bounces;       // every time a ball bounced off it
        public int aimCount;      // how often it was the first aim target
        public float aimTime;     // seconds spent aiming at it, summed up
    }

    [Serializable]
    public class Reflection
    {
        public string date;
        public int world;
        public int level;
        public string hardTask;
        public string trick;
    }

    [Serializable]
    public class LevelRun
    {
        public string date;
        public int world;
        public int level;
        public int score;
        public int stars;
        public int shots;
        public int firstShotHits;
        public int wrongHits;
        public float averageAimTime;
        public bool cleared;
    }

    [Serializable]
    public class Data
    {
        public string student;    // who played (PlayerProfile.Name)
        public List<TaskStat> tasks = new List<TaskStat>();
        public List<Reflection> reflections = new List<Reflection>();
        public List<LevelRun> runs = new List<LevelRun>();
    }


    static Data data;

    // One log per child: teacher_log_<name>.json (without a name: teacher_log.json)
    static string FilePath
    {
        get { return FilePathFor(PlayerProfile.HasName ? PlayerProfile.Name : ""); }
    }

    static string FilePathFor(string name)
    {
        string file = name.Length > 0 ? "teacher_log_" + SafeFileName(name) + ".json" : "teacher_log.json";
        return Path.Combine(Application.persistentDataPath, file);
    }

    // The upload is limited (see Tools/supabase_setup.sql), so the lists that
    // grow with every wall keep only the newest entries.
    const int MaxRuns = 500;
    const int MaxReflections = 300;

    /// <summary>True when hits were recorded since the last upload request (e.g. a wall that was left in the middle).</summary>
    public static bool HasUnsent { get; private set; }

    /// <summary>Called when another child logs in: the next access loads that child's log.</summary>
    public static void SwitchPlayer()
    {
        data = null;
    }

    /// <summary>The whole log as JSON (for the upload).</summary>
    public static string ToJson()
    {
        return JsonUtility.ToJson(Current);
    }

    /// <summary>
    /// The log of any child on this computer as JSON, or null if there is none.
    /// Used by the upload queue, which may send a child who is not logged in now.
    /// </summary>
    public static string JsonFor(string name)
    {
        if (PlayerProfile.HasName && name == PlayerProfile.Name)
        {
            HasUnsent = false;
            return ToJson();
        }

        try
        {
            string path = FilePathFor(name);
            if (!File.Exists(path))
                return null;
            Data other = JsonUtility.FromJson<Data>(File.ReadAllText(path));
            if (other == null)
                return null;
            other.student = name;
            return JsonUtility.ToJson(other);
        }
        catch (Exception e)
        {
            Debug.LogWarning("TeacherLog: could not read the log of " + name + ". " + e.Message);
            return null;
        }
    }

    public static Data Current
    {
        get
        {
            if (data == null)
                Load();
            return data;
        }
    }

    // ---------------------------------------------------------------- load / save

    static void Load()
    {
        data = new Data();

        try
        {
            if (File.Exists(FilePath))
                data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath)) ?? new Data();
        }
        catch (Exception e)
        {
            Debug.LogWarning("TeacherLog: could not read the log, starting a new one. " + e.Message);
            data = new Data();
        }

        if (PlayerProfile.HasName)
            data.student = PlayerProfile.Name;
        else if (string.IsNullOrEmpty(data.student))
            data.student = DefaultStudentName();
    }

    /// <summary>Without a player name: the Windows user name (every child has an own account at school).</summary>
    static string DefaultStudentName()
    {
        try
        {
            if (!string.IsNullOrEmpty(Environment.UserName))
                return Environment.UserName;
        }
        catch (Exception)
        {
            // some platforms do not tell the user name
        }

        return "Student";
    }

    public static void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(Current, true));
        }
        catch (Exception e)
        {
            Debug.LogWarning("TeacherLog: could not save the log. " + e.Message);
        }
    }

    public static void Clear()
    {
        data = new Data { student = PlayerProfile.HasName ? PlayerProfile.Name : DefaultStudentName() };
        Save();
    }

    // ---------------------------------------------------------------- recording

    static TaskStat StatFor(MathTask task, int world)
    {
        foreach (TaskStat s in Current.tasks)
            if (s.task == task.text && s.world == world)
                return s;

        TaskStat stat = new TaskStat { task = task.text, table = task.table, world = world };
        Current.tasks.Add(stat);
        return stat;
    }

    /// <summary>Called when the cannon fires: which brick was aimed at, and for how long.</summary>
    public static void RecordAim(MathTask aimed, int world, float seconds)
    {
        if (aimed == null)
            return;

        TaskStat stat = StatFor(aimed, world);
        stat.aimCount++;
        stat.aimTime += seconds;
        HasUnsent = true;
    }

    /// <summary>Called for every brick a ball touches.</summary>
    public static void RecordHit(MathTask task, int world, bool correct, bool firstOfShot)
    {
        TaskStat stat = StatFor(task, world);
        HasUnsent = true;

        if (correct)
        {
            stat.bursts++;
            if (firstOfShot) stat.firstHits++;
        }
        else
        {
            stat.bounces++;
            if (firstOfShot) stat.firstMisses++;
        }
    }

    public static void RecordRun(LevelRun run)
    {
        run.date = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        Current.runs.Add(run);
        if (Current.runs.Count > MaxRuns)
            Current.runs.RemoveRange(0, Current.runs.Count - MaxRuns);
        Save();
        CloudSync.RequestUpload();
    }

    public static void RecordReflection(int world, int level, string hardTask, string trick)
    {
        Current.reflections.Add(new Reflection
        {
            date = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            world = world,
            level = level,
            hardTask = hardTask,
            trick = trick
        });
        if (Current.reflections.Count > MaxReflections)
            Current.reflections.RemoveRange(0, Current.reflections.Count - MaxReflections);
        Save();
        CloudSync.RequestUpload();
    }

    // ---------------------------------------------------------------- reading

    /// <summary>How often a task went wrong. Used to bring it back more often.</summary>
    public static int MissCount(string taskText)
    {
        int misses = 0;
        foreach (TaskStat s in Current.tasks)
            if (s.task == taskText)
                misses += s.firstMisses;
        return misses;
    }

    static string SafeFileName(string name)
    {
        StringBuilder sb = new StringBuilder();
        foreach (char c in name)
            sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
        return sb.Length > 0 ? sb.ToString() : "Student";
    }
}
