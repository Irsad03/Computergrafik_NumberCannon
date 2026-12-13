using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

// Player name + class code (PlayerPrefs), per-child progress, teacher-opened walls
public static class PlayerProfile
{
    // Demo mode player, never a child
    const string AutoTestName = "AutoTest";

    public static string Name
    {
        get { return AutoTest.IsRunning ? AutoTestName : PlayerPrefs.GetString("nc_playerName", ""); }
    }

    // Class code, e.g. "7K2QXP"; empty = no class
    public static string ClassCode
    {
        get { return AutoTest.IsRunning ? "" : PlayerPrefs.GetString("nc_classCode", ""); }
    }

    // Class name from server, e.g. "4B"
    public static string ClassName
    {
        get { return AutoTest.IsRunning ? "" : PlayerPrefs.GetString("nc_className", ""); }
    }

    // Class code unknown on server: title asks again
    public static bool ClassGone
    {
        get { return InClass && PlayerPrefs.GetInt("nc_classGone", 0) == 1; }
    }

    public static void MarkClassGone()
    {
        if (!InClass)
            return;
        PlayerPrefs.SetInt("nc_classGone", 1);
        PlayerPrefs.Save();
    }

    public static bool HasName
    {
        get { return Name.Length > 0; }
    }

    // In a class: teacher controls walls
    public static bool InClass
    {
        get { return ClassCode.Length > 0; }
    }

    // --- Teacher-opened walls (0..39 = world * 5 + wall) ---
    const string DefaultOpenWalls = "0,1,2,3,4";   // new class: world 1
    static string cachedRaw;
    static HashSet<int> cachedWalls;

    public static bool IsWallOpen(int index)
    {
        string raw = PlayerPrefs.GetString("nc_openWalls", DefaultOpenWalls);
        if (raw != cachedRaw)
        {
            cachedRaw = raw;
            cachedWalls = new HashSet<int>();
            foreach (string part in raw.Split(','))
                if (int.TryParse(part, out int n))
                    cachedWalls.Add(n);
        }
        return cachedWalls.Contains(index);
    }

    // Store open walls, true if changed
    public static bool SetOpenWalls(int[] walls)
    {
        if (walls == null)
            return false;

        int[] sorted = (int[])walls.Clone();
        Array.Sort(sorted);
        string raw = string.Join(",", Array.ConvertAll(sorted, x => x.ToString()));
        if (raw == PlayerPrefs.GetString("nc_openWalls", DefaultOpenWalls))
            return false;

        PlayerPrefs.SetString("nc_openWalls", raw);
        PlayerPrefs.Save();
        return true;
    }

    // Save player, switch teacher log
    public static void Set(string name, string classCode, string className, int[] openWalls = null)
    {
        // Save previous child's log
        TeacherLog.Save();

        string code = classCode.Trim().ToUpperInvariant();
        if (code != ClassCode)
        {
            // New class: reset walls until server answers
            PlayerPrefs.SetString("nc_openWalls", DefaultOpenWalls);
            PlayerPrefs.SetString("nc_className", "");
        }

        PlayerPrefs.SetString("nc_playerName", name.Trim());
        PlayerPrefs.SetString("nc_classCode", code);
        PlayerPrefs.DeleteKey("nc_classGone");
        if (!string.IsNullOrEmpty(className))
            PlayerPrefs.SetString("nc_className", className);
        PlayerPrefs.Save();
        SetOpenWalls(openWalls);
        TeacherLog.SwitchPlayer();
        // Settings are per child too
        GameSession.OnPlayerChanged();
    }

    // Title line: "Ali    Class 4B"
    public static string Summary
    {
        get
        {
            if (!HasName)
                return "";

            if (ClassCode.Length == 0)
                return Name + "    no class";
            if (ClassGone)
                return Name + "    class code " + ClassCode + " not valid";
            return Name + "    Class " + (ClassName.Length > 0 ? ClassName : ClassCode);
        }
    }
}

// Supabase upload of teacher logs (publishable key, RPC only, config in cloud-config.js)
public static class CloudSync
{
    // --- Project (cloud-config.js) ---
    static string supabaseUrl;
    static string publishableKey;

    // Project URL
    public static string SupabaseUrl
    {
        get { LoadConfig(); return supabaseUrl; }
    }

    // Publishable key
    public static string PublishableKey
    {
        get { LoadConfig(); return publishableKey; }
    }

    // Read url + key from cloud-config.js (text asset)
    static void LoadConfig()
    {
        if (supabaseUrl != null)
            return;

        supabaseUrl = "";
        publishableKey = "";

        TextAsset file = Resources.Load<TextAsset>("Teacher/cloud-config");
        if (file == null)
        {
            Debug.LogWarning("CloudSync: Resources/Teacher/cloud-config.js not found - playing without online class.");
            return;
        }

        // Strip comments
        StringBuilder code = new StringBuilder();
        foreach (string line in file.text.Split('\n'))
            if (!line.TrimStart().StartsWith("//"))
                code.AppendLine(line);

        supabaseUrl = ConfigValue(code.ToString(), "url").TrimEnd('/');
        publishableKey = ConfigValue(code.ToString(), "key");
    }

    static string ConfigValue(string code, string name)
    {
        Match m = Regex.Match(code, "\\b" + name + "\\s*:\\s*\"([^\"]*)\"");
        return m.Success ? m.Groups[1].Value.Trim() : "";
    }
    // ---

    public enum Result { Ok, UnknownCode, Offline }

    // class_info result
    [Serializable]
    public class ClassInfo
    {
        public string name;
        public int[] open_walls;
    }

    // Status text, e.g. "Sent online 16:32"
    public static string Status { get; private set; } = "";

    public static bool IsConfigured
    {
        get { return SupabaseUrl.Length > 0 && PublishableKey.Length > 0; }
    }

    // Random device id, one row per child + device
    public static string DeviceId
    {
        get
        {
            string id = PlayerPrefs.GetString("nc_deviceId", "");
            if (id.Length == 0)
            {
                id = Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString("nc_deviceId", id);
                PlayerPrefs.Save();
            }
            return id;
        }
    }

    // --- Upload queue: one entry per child + class ---
    const string QueueKey = "nc_cloudQueue";

    static List<string> LoadQueue()
    {
        List<string> list = new List<string>();
        foreach (string part in PlayerPrefs.GetString(QueueKey, "").Split('\n'))
            if (part.Length > 0 && part.IndexOf('|') > 0 && !list.Contains(part))
                list.Add(part);
        return list;
    }

    static void SaveQueue(List<string> list)
    {
        PlayerPrefs.SetString(QueueKey, string.Join("\n", list));
        PlayerPrefs.Save();
    }

    static void Enqueue(string entry)
    {
        List<string> queue = LoadQueue();
        if (!queue.Contains(entry))
        {
            queue.Add(entry);
            SaveQueue(queue);
        }
    }

    static void Dequeue(string entry)
    {
        List<string> queue = LoadQueue();
        if (queue.Remove(entry))
            SaveQueue(queue);
    }

    static string Entry(string name, string code)
    {
        return name + "|" + code;
    }

    static bool uploading;
    static readonly HashSet<string> changedWhileSending = new HashSet<string>();

    // --- Class code check ---

    // Server lookup: name + open walls
    public static void CheckClass(string code, Action<Result, ClassInfo> done)
    {
        if (!IsConfigured)
        {
            done(Result.Offline, null);
            return;
        }

        string body = "{\"p_code\":" + Quote(code) + "}";
        Runner.Instance.StartCoroutine(Post("class_info", body, (status, text) =>
        {
            if (status != 200)
            {
                done(Result.Offline, null);
                return;
            }

            ClassInfo info = null;
            string trimmed = (text ?? "").Trim();
            if (trimmed.StartsWith("{"))
            {
                try { info = JsonUtility.FromJson<ClassInfo>(trimmed); }
                catch (Exception) { info = null; }
            }

            done(info == null ? Result.UnknownCode : Result.Ok, info);
        }));
    }

    // Refetch class, done(true) if walls changed
    public static void RefreshClass(Action<bool> done = null)
    {
        if (!IsConfigured || !PlayerProfile.InClass)
            return;

        CheckClass(PlayerProfile.ClassCode, (result, info) =>
        {
            bool changed = false;
            if (result == Result.Ok)
            {
                if (!string.IsNullOrEmpty(info.name) && info.name != PlayerProfile.ClassName)
                {
                    PlayerPrefs.SetString("nc_className", info.name);
                    PlayerPrefs.Save();
                }
                changed = PlayerProfile.SetOpenWalls(info.open_walls);
            }
            else if (result == Result.UnknownCode)
            {
                // Class deleted or code wrong
                changed = !PlayerProfile.ClassGone;
                PlayerProfile.MarkClassGone();
            }
            if (done != null)
                done(changed);
        });
    }

    // --- Upload ---

    // After each wall; short delay to bundle reflection answers
    public static void RequestUpload(bool sendNow = true)
    {
        if (AutoTest.IsRunning || !IsConfigured || !PlayerProfile.InClass || !PlayerProfile.HasName)
            return;
        string entry = Entry(PlayerProfile.Name, PlayerProfile.ClassCode);
        Enqueue(entry);
        if (!sendNow)
            return;   // e.g. on quit: sent next start
        if (uploading)
            changedWhileSending.Add(entry);   // resend after current upload
        Runner.Instance.UploadSoon(1.5f);
    }

    // Start / login: send pending logs
    public static void RetryPending()
    {
        if (AutoTest.IsRunning || !IsConfigured)
            return;

        // Legacy pending flag
        if (PlayerPrefs.GetInt("nc_cloudPending", 0) == 1)
        {
            PlayerPrefs.DeleteKey("nc_cloudPending");
            if (PlayerProfile.InClass && PlayerProfile.HasName)
                Enqueue(Entry(PlayerProfile.Name, PlayerProfile.ClassCode));
        }

        if (LoadQueue().Count > 0)
            Runner.Instance.UploadSoon(0.5f);
    }

    // Send queue in order, stop on network error
    internal static IEnumerator Upload()
    {
        if (uploading)
            yield break;
        uploading = true;
        changedWhileSending.Clear();

        foreach (string entry in LoadQueue())
        {
            int bar = entry.LastIndexOf('|');
            string name = entry.Substring(0, bar);
            string code = entry.Substring(bar + 1);
            bool current = name == PlayerProfile.Name && code == PlayerProfile.ClassCode;

            string data = TeacherLog.JsonFor(name);
            if (data == null)
            {
                Dequeue(entry);   // no local log
                continue;
            }

            string body = "{\"p_code\":" + Quote(code)
                          + ",\"p_student\":" + Quote(name)
                          + ",\"p_data\":" + data
                          + ",\"p_device\":" + Quote(DeviceId) + "}";

            if (current)
                Status = "Sending ...";

            long status = 0;
            string text = "";
            yield return Post("submit_log", body, (s, t) => { status = s; text = t ?? ""; });

            if (status >= 200 && status < 300)
            {
                if (!changedWhileSending.Contains(entry))
                    Dequeue(entry);
                if (current)
                    Status = "Sent online  " + DateTime.Now.ToString("HH:mm");
            }
            else if (status >= 400 && status < 500 && text.Contains("unknown class code"))
            {
                Dequeue(entry);   // retry pointless
                Debug.LogWarning("CloudSync: the class code " + code + " does not exist.");
                if (current)
                {
                    PlayerProfile.MarkClassGone();
                    Status = "Class code not valid any more - ask your teacher";
                }
            }
            else if (status >= 400 && status < 500 && (text.Contains("invalid data") || text.Contains("invalid name")))
            {
                Dequeue(entry);   // rejected for good
                Debug.LogWarning("CloudSync: the server refused the log of " + name + ": " + text);
                if (current)
                    Status = "Could not send the log - tell your teacher";
            }
            else
            {
                Debug.LogWarning("CloudSync: upload failed (" + status + ") " + text);
                if (current)
                    Status = "Offline - will be sent later";
                break;   // offline: retry later
            }
        }

        uploading = false;
        if (changedWhileSending.Count > 0)
        {
            changedWhileSending.Clear();
            Runner.Instance.UploadSoon(1.5f);
        }
    }

    // --- HTTP ---

    // POST {url}/rest/v1/rpc/{function}; status 0 = offline
    static IEnumerator Post(string function, string json, Action<long, string> done)
    {
        string url = SupabaseUrl + "/rest/v1/rpc/" + function;

        using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("apikey", PublishableKey);

            // Old JWT anon key also as Authorization
            if (PublishableKey.StartsWith("eyJ"))
                req.SetRequestHeader("Authorization", "Bearer " + PublishableKey);

            req.timeout = 10;
            yield return req.SendWebRequest();

            long status = req.result == UnityWebRequest.Result.ConnectionError ? 0 : req.responseCode;
            string text = req.downloadHandler != null ? req.downloadHandler.text ?? "" : "";
            done(status, text);
        }
    }

    // JSON string literal
    static string Quote(string s)
    {
        StringBuilder sb = new StringBuilder("\"");
        foreach (char c in s ?? "")
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    // --- Coroutine host ---

    // Hidden persistent request runner
    internal class Runner : MonoBehaviour
    {
        static Runner instance;
        Coroutine waiting;

        public static Runner Instance
        {
            get
            {
                if (instance == null)
                {
                    GameObject go = new GameObject("Cloud Sync");
                    go.hideFlags = HideFlags.HideInHierarchy;
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<Runner>();
                }
                return instance;
            }
        }

        public void UploadSoon(float delay)
        {
            if (waiting != null)
                StopCoroutine(waiting);
            waiting = StartCoroutine(UploadAfter(delay));
        }

        IEnumerator UploadAfter(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            waiting = null;
            yield return Upload();
        }
    }
}
