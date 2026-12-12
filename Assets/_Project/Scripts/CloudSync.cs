using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Who is playing: the name the child typed and the class code from the
/// teacher. Saved with PlayerPrefs on this computer.
///
/// Every child has an own progress (stars, best scores) and an own teacher
/// log, so several children can share one computer.
///
/// In a class the TEACHER decides which walls are open (dashboard → level
/// access). The game keeps the last list it got, so it also works offline.
/// </summary>
public static class PlayerProfile
{
    /// <summary>The demo mode (-autotest) plays as its own player, never as a child.</summary>
    const string AutoTestName = "AutoTest";

    public static string Name
    {
        get { return AutoTest.IsRunning ? AutoTestName : PlayerPrefs.GetString("nc_playerName", ""); }
    }

    /// <summary>The class code, e.g. "7K2QXP". Empty = playing without a class (always in the demo mode).</summary>
    public static string ClassCode
    {
        get { return AutoTest.IsRunning ? "" : PlayerPrefs.GetString("nc_classCode", ""); }
    }

    /// <summary>The class name the server returned for the code, e.g. "4B".</summary>
    public static string ClassName
    {
        get { return AutoTest.IsRunning ? "" : PlayerPrefs.GetString("nc_className", ""); }
    }

    /// <summary>
    /// True when the server said that the class code does not exist (any
    /// more): the teacher deleted the class, or the code was typed wrong while
    /// the computer was offline. The title screen then asks for the code again.
    /// </summary>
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

    /// <summary>True when the child plays in a class: then the teacher opens and locks the walls.</summary>
    public static bool InClass
    {
        get { return ClassCode.Length > 0; }
    }

    // ---- walls the teacher opened (0..24 = world * 5 + wall) -------------
    const string DefaultOpenWalls = "0,1,2,3,4";   // a new class: world 1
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

    /// <summary>Stores the open walls from the server. Returns true when something changed.</summary>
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

    /// <summary>Saves who is playing. Switches the teacher log to this child.</summary>
    public static void Set(string name, string classCode, string className, int[] openWalls = null)
    {
        // Write the log of the child who played before, then switch.
        TeacherLog.Save();

        string code = classCode.Trim().ToUpperInvariant();
        if (code != ClassCode)
        {
            // another class: forget the walls of the old one until the server answers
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
        // sound, music and effects are stored per child as well
        GameSession.OnPlayerChanged();
    }

    /// <summary>One line for the title screen: "Ali    Class 4B".</summary>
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

/// <summary>
/// Sends the teacher log of the child to Supabase, so the teacher sees the
/// whole class in the dashboard (after logging in).
///
/// The game only uses the PUBLISHABLE key and can only call these database
/// functions (see Tools/supabase_setup.sql):
///   class_info(code) ............... class name + the walls the teacher opened
///   submit_log(code, name, data) ... save the log of this child
/// It can never read anything. Without a class code, or when the computer is
/// offline, everything works as before; the upload is tried again later.
///
/// SETUP: the Supabase project URL and the publishable key are in ONE file,
/// Resources/Teacher/cloud-config.js. The teacher dashboard (next to it)
/// loads the same file, so both always use the same project. Never put the
/// secret / service_role key there.
/// </summary>
public static class CloudSync
{
    // ------------------------------------------------------------------ the project (cloud-config.js)
    static string supabaseUrl;
    static string publishableKey;

    /// <summary>The project URL from cloud-config.js, e.g. "https://abcd.supabase.co".</summary>
    public static string SupabaseUrl
    {
        get { LoadConfig(); return supabaseUrl; }
    }

    /// <summary>The publishable key from cloud-config.js ("sb_publishable_...").</summary>
    public static string PublishableKey
    {
        get { LoadConfig(); return publishableKey; }
    }

    /// <summary>
    /// Reads url and key out of cloud-config.js (imported as a text asset by
    /// Editor/JsTextImporter.cs). The file is JavaScript for the dashboard:
    ///     window.NC_CLOUD = { url: "...", key: "..." };
    /// </summary>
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

        // only the code, not the comments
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
    // ------------------------------------------------------------------

    public enum Result { Ok, UnknownCode, Offline }

    /// <summary>What class_info returns: {"name":"4B","open_walls":[0,1,2,3,4]}</summary>
    [Serializable]
    public class ClassInfo
    {
        public string name;
        public int[] open_walls;
    }

    /// <summary>Short status for the screens, e.g. "Sent online 16:32".</summary>
    public static string Status { get; private set; } = "";

    public static bool IsConfigured
    {
        get { return SupabaseUrl.Length > 0 && PublishableKey.Length > 0; }
    }

    /// <summary>
    /// This computer, as a random id ("3f9c..."). Every computer sends its own
    /// row per child, so a child who plays on two computers does not overwrite
    /// one log with the other; the dashboard adds the rows up.
    /// </summary>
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

    // ---- what still has to be sent ---------------------------------------
    // One entry per child and class ("Lena|7K2QXP"). Several children share
    // one computer: a child who played offline is still sent later, even when
    // another child has logged in since.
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

    // ------------------------------------------------------------------ check a class code

    /// <summary>Asks the server for a class: name and open walls. done(result, info).</summary>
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

    /// <summary>
    /// Fetches the class again (name and open walls), e.g. when the title
    /// screen or the world map opens. done(changed): true when the teacher
    /// opened or locked walls since the last time.
    /// </summary>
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
                // the teacher deleted the class, or the code was typed wrong offline
                changed = !PlayerProfile.ClassGone;
                PlayerProfile.MarkClassGone();
            }
            if (done != null)
                done(changed);
        });
    }

    // ------------------------------------------------------------------ upload

    /// <summary>
    /// Called after every wall (TeacherLog). Waits a moment, so the wall and
    /// the two reflection answers go out in one request.
    /// </summary>
    public static void RequestUpload(bool sendNow = true)
    {
        if (AutoTest.IsRunning || !IsConfigured || !PlayerProfile.InClass || !PlayerProfile.HasName)
            return;
        string entry = Entry(PlayerProfile.Name, PlayerProfile.ClassCode);
        Enqueue(entry);
        if (!sendNow)
            return;   // e.g. while the game closes: sent at the next start
        if (uploading)
            changedWhileSending.Add(entry);   // sent once more after the running upload
        Runner.Instance.UploadSoon(1.5f);
    }

    /// <summary>Called at the start of the game and after a login: sends what could not be sent last time.</summary>
    public static void RetryPending()
    {
        if (AutoTest.IsRunning || !IsConfigured)
            return;

        // older versions only remembered "something is pending" for the current child
        if (PlayerPrefs.GetInt("nc_cloudPending", 0) == 1)
        {
            PlayerPrefs.DeleteKey("nc_cloudPending");
            if (PlayerProfile.InClass && PlayerProfile.HasName)
                Enqueue(Entry(PlayerProfile.Name, PlayerProfile.ClassCode));
        }

        if (LoadQueue().Count > 0)
            Runner.Instance.UploadSoon(0.5f);
    }

    /// <summary>Sends every child in the queue, one after the other. Stops at the first network problem.</summary>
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
                Dequeue(entry);   // no log on this computer any more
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
                Dequeue(entry);   // trying again would not help
                Debug.LogWarning("CloudSync: the class code " + code + " does not exist.");
                if (current)
                {
                    PlayerProfile.MarkClassGone();
                    Status = "Class code not valid any more - ask your teacher";
                }
            }
            else if (status >= 400 && status < 500 && (text.Contains("invalid data") || text.Contains("invalid name")))
            {
                Dequeue(entry);   // the server will never take it: do not try for ever
                Debug.LogWarning("CloudSync: the server refused the log of " + name + ": " + text);
                if (current)
                    Status = "Could not send the log - tell your teacher";
            }
            else
            {
                Debug.LogWarning("CloudSync: upload failed (" + status + ") " + text);
                if (current)
                    Status = "Offline - will be sent later";
                break;   // no connection: the rest is tried again later
            }
        }

        uploading = false;
        if (changedWhileSending.Count > 0)
        {
            changedWhileSending.Clear();
            Runner.Instance.UploadSoon(1.5f);
        }
    }

    // ------------------------------------------------------------------ HTTP

    /// <summary>POST to a database function: {url}/rest/v1/rpc/{function}. done(httpStatus, body); 0 = no connection.</summary>
    static IEnumerator Post(string function, string json, Action<long, string> done)
    {
        string url = SupabaseUrl + "/rest/v1/rpc/" + function;

        using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("apikey", PublishableKey);

            // The old "anon" keys are JWTs and also go into Authorization.
            // The new sb_publishable_ keys must only be sent as apikey.
            if (PublishableKey.StartsWith("eyJ"))
                req.SetRequestHeader("Authorization", "Bearer " + PublishableKey);

            req.timeout = 10;
            yield return req.SendWebRequest();

            long status = req.result == UnityWebRequest.Result.ConnectionError ? 0 : req.responseCode;
            string text = req.downloadHandler != null ? req.downloadHandler.text ?? "" : "";
            done(status, text);
        }
    }

    /// <summary>"Ali \"the\" Great" → a JSON string literal.</summary>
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

    // ------------------------------------------------------------------ coroutine host

    /// <summary>An invisible object that survives scene changes and runs the requests.</summary>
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
