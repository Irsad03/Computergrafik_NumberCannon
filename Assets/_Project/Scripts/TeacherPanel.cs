using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The teacher report: reflection for the student, evidence for the teacher.
///
/// It turns the TeacherLog into something a teacher can read in ten seconds:
///   - first-shot hits per times table, weakest first (where does the class
///     need practice?)
///   - the tasks balls bounced off most often
///   - how long children aim on average (calculating versus guessing)
///   - the last reflection answers
///
/// "Export CSV" writes the full table to a file for Excel.
/// "Open dashboard" opens the same data as a web page for the teacher
/// (TeacherLog.OpenDashboard).
/// </summary>
public class TeacherPanel : MonoBehaviour
{
    GameObject root;
    MenuList menu;
    TitleMenu owner;
    Text exportText;

    public bool IsOpen
    {
        get { return root != null; }
    }

    public void Open(TitleMenu title)
    {
        owner = title;

        Canvas canvas = UIKit.CreateCanvas("Teacher Canvas", 20, transform);
        root = canvas.gameObject;
        UIKit.Veil(root.transform, new Color(0.02f, 0.01f, 0.06f, 0.82f));

        Vector2 centre = new Vector2(0.5f, 0.5f);
        Transform panel = UIKit.Box(root.transform, "Panel", centre, centre, Vector2.zero, new Vector2(1640f, 960f), UIKit.Night).transform;

        UIKit.Label(panel, "Title", "TEACHER REPORT", 54, UIKit.Orange, TextAnchor.MiddleCenter, centre, new Vector2(0f, 420f), new Vector2(1500f, 66f));

        // ---- summary line ------------------------------------------------------
        int total = TeacherLog.TotalFirstShots(out int hits);
        int percent = total > 0 ? Mathf.RoundToInt(100f * hits / total) : 0;
        int cleared = 0;
        foreach (TeacherLog.LevelRun run in TeacherLog.Current.runs)
            if (run.cleared) cleared++;

        string summary = total == 0
            ? "No data yet - play a wall first."
            : "First-shot hits  " + hits + " of " + total + "  (" + percent + " %)        Average aiming time  "
              + TeacherLog.AverageAimTime().ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
              + " s        Walls cleared  " + cleared;

        UIKit.Label(panel, "Summary", summary, 28, UIKit.Cream, TextAnchor.MiddleCenter, centre, new Vector2(0f, 356f), new Vector2(1500f, 40f));

        // ---- left: bars per times table -------------------------------------------
        Vector2 topLeft = new Vector2(0f, 1f);
        UIKit.Label(panel, "Tables Caption", "FIRST-SHOT HITS PER TABLE  (weakest first)", 24, UIKit.Dim, TextAnchor.UpperLeft,
            topLeft, new Vector2(70f, -170f), new Vector2(800f, 32f));

        List<TeacherLog.TableRow> rows = TeacherLog.TableSummary();
        for (int i = 0; i < rows.Count && i < 10; i++)
        {
            TeacherLog.TableRow row = rows[i];
            float y = -214f - i * 54f;

            UIKit.Label(panel, "Table " + i, row.table, 28, UIKit.Cream, TextAnchor.UpperLeft, topLeft, new Vector2(70f, y), new Vector2(200f, 40f), false);

            // grey track with a coloured bar on top
            UIKit.Box(panel, "Track " + i, topLeft, topLeft, new Vector2(270f, y - 4f), new Vector2(420f, 32f), new Color(0.20f, 0.17f, 0.30f));
            Color color = row.Percent >= 80f ? UIKit.Green : (row.Percent >= 60f ? UIKit.Orange : UIKit.Ember);
            UIKit.Box(panel, "Bar " + i, topLeft, topLeft, new Vector2(270f, y - 4f), new Vector2(Mathf.Max(40f, 420f * row.Percent / 100f), 32f), color);

            UIKit.Label(panel, "Value " + i, Mathf.RoundToInt(row.Percent) + " %   (" + row.hits + " / " + row.total + ")", 26, UIKit.Cream,
                TextAnchor.UpperLeft, topLeft, new Vector2(710f, y), new Vector2(260f, 40f), false);
        }

        // ---- right: hardest tasks and reflections -----------------------------------
        float x = 1000f;
        UIKit.Label(panel, "Hard Caption", "BALLS BOUNCED OFF MOST", 24, UIKit.Dim, TextAnchor.UpperLeft, topLeft, new Vector2(x, -170f), new Vector2(600f, 32f));

        List<TeacherLog.TaskStat> hardest = TeacherLog.HardestTasks(5);
        for (int i = 0; i < hardest.Count; i++)
        {
            TeacherLog.TaskStat s = hardest[i];
            float aim = s.aimCount > 0 ? s.aimTime / s.aimCount : 0f;
            string line = s.task + "        " + s.bounces + "×" + (s.aimCount > 0 ? "        aimed " + aim.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s" : "");
            UIKit.Label(panel, "Hard " + i, line, 28, UIKit.Cream, TextAnchor.UpperLeft, topLeft, new Vector2(x, -214f - i * 46f), new Vector2(600f, 40f), false);
        }

        UIKit.Label(panel, "Reflection Caption", "LAST REFLECTIONS", 24, UIKit.Dim, TextAnchor.UpperLeft, topLeft, new Vector2(x, -470f), new Vector2(600f, 32f));

        List<TeacherLog.Reflection> reflections = TeacherLog.Current.reflections;
        int shown = 0;
        for (int i = reflections.Count - 1; i >= 0 && shown < 4; i--, shown++)
        {
            TeacherLog.Reflection r = reflections[i];
            string trick = r.trick;
            int cut = trick.IndexOf("  (");
            if (cut > 0)
                trick = trick.Substring(0, cut);

            UIKit.Label(panel, "Reflection " + shown, "Hard: " + r.hardTask + "        Trick: " + trick, 24, UIKit.Cream,
                TextAnchor.UpperLeft, topLeft, new Vector2(x, -512f - shown * 42f), new Vector2(600f, 36f), false);
        }

        // ---- buttons ---------------------------------------------------------------------
        exportText = UIKit.Label(panel, "Export Path", "Student:  " + TeacherLog.StudentName, 20, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, -338f), new Vector2(1500f, 30f));

        menu = new MenuList();
        menu.Add(panel, "Export CSV", new Vector2(-510f, -404f), new Vector2(440f, 70f), () =>
        {
            exportText.text = "Saved:  " + TeacherLog.ExportCsv();
        }, 32);
        menu.Add(panel, "Open dashboard", new Vector2(0f, -404f), new Vector2(440f, 70f), () =>
        {
            string page = TeacherLog.OpenDashboard();
            exportText.text = page != null
                ? "Opened in the browser:  " + page
                : "The dashboard template is missing (Resources/Teacher/TeacherDashboard.html).";
        }, 32);
        menu.Add(panel, "Back", new Vector2(510f, -404f), new Vector2(440f, 70f), Back, 32);
        menu.Open(2);
    }

    void Back()
    {
        Close();
        if (owner != null)
            owner.OpenSettings();
    }

    public void Close()
    {
        if (root != null)
        {
            Destroy(root);

            if (owner != null)
                owner.BlockInput();
        }

        root = null;
        menu = null;
    }

    void Update()
    {
        if (!IsOpen)
            return;

        if (InputCompat.CancelPressed())
        {
            Back();
            return;
        }

        // The three buttons sit side by side, so Left / Right also move.
        if (InputCompat.LeftPressed()) menu.index = Mathf.Max(0, menu.index - 1);
        if (InputCompat.RightPressed()) menu.index = Mathf.Min(menu.items.Count - 1, menu.index + 1);

        menu.Update();
    }
}
