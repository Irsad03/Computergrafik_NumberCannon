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
/// file per child and sent to the online class (CloudSync) for the teacher dashboard.
/// "Open dashboard" writes an HTML page with the data inside and opens it in
/// the browser (template: Resources/Teacher/TeacherDashboard.html).
/// Nothing is sent anywhere - the file stays on this computer.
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
        public string student;    // who played - the Windows user name by default
        public string exported;   // when the dashboard was last written
        public List<TaskStat> tasks = new List<TaskStat>();
        public List<Reflection> reflections = new List<Reflection>();
        public List<LevelRun> runs = new List<LevelRun>();
    }

    /// <summary>One line of the report: a times table and how well it went.</summary>
    public class TableRow
    {
        public string table;
        public int hits;
        public int total;
        public float Percent { get { return total > 0 ? 100f * hits / total : 0f; } }
    }

    static Data data;

    // One log per child: teacher_log_<name>.json (without a name: teacher_log.json)
    static string FilePath
    {
        get
        {
            string file = PlayerProfile.HasName ? "teacher_log_" + SafeFileName(PlayerProfile.Name) + ".json" : "teacher_log.json";
            return Path.Combine(Application.persistentDataPath, file);
        }
    }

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

    /// <summary>
    /// The name the teacher sees in the dashboard. On school computers every
    /// child logs in with an own account, so the Windows user name tells the
    /// children apart. The teacher can rename it in the dashboard.
    /// </summary>
    public static string StudentName
    {
        get { return Current.student; }
    }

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
    }

    /// <summary>Called for every brick a ball touches.</summary>
    public static void RecordHit(MathTask task, int world, bool correct, bool firstOfShot)
    {
        TaskStat stat = StatFor(task, world);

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

    /// <summary>First-shot hits per times table, weakest table first.</summary>
    public static List<TableRow> TableSummary()
    {
        Dictionary<string, TableRow> rows = new Dictionary<string, TableRow>();

        foreach (TaskStat s in Current.tasks)
        {
            int total = s.firstHits + s.firstMisses;
            if (total == 0)
                continue;

            if (!rows.TryGetValue(s.table, out TableRow row))
            {
                row = new TableRow { table = s.table };
                rows.Add(s.table, row);
            }

            row.hits += s.firstHits;
            row.total += total;
        }

        List<TableRow> list = new List<TableRow>(rows.Values);
        list.Sort((a, b) => a.Percent.CompareTo(b.Percent));
        return list;
    }

    /// <summary>The tasks balls bounced off most often.</summary>
    public static List<TaskStat> HardestTasks(int count)
    {
        List<TaskStat> list = new List<TaskStat>();
        foreach (TaskStat s in Current.tasks)
            if (s.bounces > 0)
                list.Add(s);

        list.Sort((a, b) => b.bounces.CompareTo(a.bounces));
        if (list.Count > count)
            list.RemoveRange(count, list.Count - count);
        return list;
    }

    public static float AverageAimTime()
    {
        float time = 0f;
        int count = 0;

        foreach (TaskStat s in Current.tasks)
        {
            time += s.aimTime;
            count += s.aimCount;
        }

        return count > 0 ? time / count : 0f;
    }

    public static int TotalFirstShots(out int hits)
    {
        hits = 0;
        int total = 0;

        foreach (TaskStat s in Current.tasks)
        {
            hits += s.firstHits;
            total += s.firstHits + s.firstMisses;
        }

        return total;
    }

    // ---------------------------------------------------------------- export

    /// <summary>Writes the task table as CSV next to the log and returns the path.</summary>
    public static string ExportCsv()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("world;table;task;first_hits;first_misses;bursts;bounces;aim_count;avg_aim_seconds");

        foreach (TaskStat s in Current.tasks)
        {
            float avg = s.aimCount > 0 ? s.aimTime / s.aimCount : 0f;
            sb.AppendLine((s.world + 1) + ";" + s.table + ";" + s.task + ";" + s.firstHits + ";" + s.firstMisses
                          + ";" + s.bursts + ";" + s.bounces + ";" + s.aimCount + ";"
                          + avg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
        }

        sb.AppendLine();
        sb.AppendLine("date;world;wall;hard_task;trick");
        foreach (Reflection r in Current.reflections)
            sb.AppendLine(r.date + ";" + (r.world + 1) + ";" + (r.level + 1) + ";" + r.hardTask + ";" + r.trick);

        sb.AppendLine();
        sb.AppendLine("date;world;wall;cleared;score;stars;shots;first_shot_hits;wrong_hits;avg_aim_seconds");
        foreach (LevelRun r in Current.runs)
            sb.AppendLine(r.date + ";" + (r.world + 1) + ";" + (r.level + 1) + ";" + r.cleared + ";" + r.score + ";"
                          + r.stars + ";" + r.shots + ";" + r.firstShotHits + ";" + r.wrongHits + ";"
                          + r.averageAimTime.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));

        string path = Path.Combine(Application.persistentDataPath, "teacher_report.csv");

        try
        {
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }
        catch (Exception e)
        {
            Debug.LogWarning("TeacherLog: could not write the CSV. " + e.Message);
        }

        return path;
    }

    // ---------------------------------------------------------------- dashboard

    // The template has the data slot  /*NC_DATA_START*/null/*NC_DATA_END*/
    const string DataStart = "/*NC_DATA_START*/";
    const string DataEnd = "/*NC_DATA_END*/";

    /// <summary>
    /// Writes the teacher dashboard (one HTML file with this student's data
    /// inside) and the raw data as JSON for the class view. Returns the path
    /// of the HTML file, or null when it went wrong.
    ///
    ///   .../TeacherDashboard/NumberCannon_Dashboard.html
    ///   .../TeacherDashboard/NumberCannon_(student).json
    /// </summary>
    public static string ExportDashboard()
    {
        TextAsset template = Resources.Load<TextAsset>("Teacher/TeacherDashboard");
        if (template == null)
        {
            Debug.LogWarning("TeacherLog: Resources/Teacher/TeacherDashboard.html is missing.");
            return null;
        }

        string html = template.text;
        int start = html.IndexOf(DataStart, StringComparison.Ordinal);
        int end = html.IndexOf(DataEnd, StringComparison.Ordinal);
        if (start < 0 || end < start)
        {
            Debug.LogWarning("TeacherLog: the dashboard template has no data slot.");
            return null;
        }

        Current.exported = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        Save();

        // "</" inside a <script> block would end it early.
        string json = JsonUtility.ToJson(Current).Replace("</", "<\\/");
        html = html.Substring(0, start + DataStart.Length) + json + html.Substring(end);

        try
        {
            string folder = Path.Combine(Application.persistentDataPath, "TeacherDashboard");
            Directory.CreateDirectory(folder);

            string page = Path.Combine(folder, "NumberCannon_Dashboard.html");
            File.WriteAllText(page, html, new UTF8Encoding(false));

            // the same data as a file the teacher can collect from every computer
            File.WriteAllText(Path.Combine(folder, "NumberCannon_" + SafeFileName(StudentName) + ".json"),
                JsonUtility.ToJson(Current, true), new UTF8Encoding(false));

            return page;
        }
        catch (Exception e)
        {
            Debug.LogWarning("TeacherLog: could not write the dashboard. " + e.Message);
            return null;
        }
    }

    /// <summary>Writes the dashboard and opens it in the default browser.</summary>
    public static string OpenDashboard()
    {
        string page = ExportDashboard();
        if (page != null)
            Application.OpenURL(new Uri(page).AbsoluteUri);
        return page;
    }

    static string SafeFileName(string name)
    {
        StringBuilder sb = new StringBuilder();
        foreach (char c in name)
            sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
        return sb.Length > 0 ? sb.ToString() : "Student";
    }
}
