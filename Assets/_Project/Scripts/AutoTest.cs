using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Demo / test mode. It plays the game by itself and saves screenshots.
///
/// It only runs when the game is started with a command line argument:
///
///     NumberCannon.exe -autotest C:\some\folder
///
/// In normal play this script does nothing at all. It is useful to check
/// that everything still works after a change, and to get pictures for the
/// presentation without having to play and press "print screen".
///
/// How it aims: it sweeps the barrel through all angles, asks the AimLine
/// which brick would be hit first, and picks an angle that hits a brick with
/// the right (or, for the "wrong shot" picture, the wrong) result.
/// </summary>
public class AutoTest : MonoBehaviour
{
    static string folder;
    int counter;

    static int argState = -1;   // -1 = not checked yet, 0 = no, 1 = yes

    /// <summary>
    /// True when the game was started with -autotest (no login screen then).
    /// Read straight from the command line, so it is already true before the
    /// first scene runs: the demo then plays as its own player "AutoTest"
    /// without a class (see PlayerProfile) and never touches a child's data.
    /// </summary>
    public static bool IsRunning
    {
        get
        {
            if (folder != null)
                return true;
            if (argState < 0)
            {
                argState = 0;
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "-autotest")
                        argState = 1;
            }
            return argState == 1;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] != "-autotest")
                continue;

            folder = args[i + 1];
            Directory.CreateDirectory(folder);

            GameObject go = new GameObject("AutoTest");
            DontDestroyOnLoad(go);
            go.AddComponent<AutoTest>();
            return;
        }
    }

    void Start()
    {
        StartCoroutine(Run());
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        counter++;
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, counter.ToString("00") + "_" + name + ".png"));
        yield return null;
        yield return null;
    }

    IEnumerator Run()
    {
        // A clean start, so the pictures are always comparable.
        GameSession.ResetProgress();
        GameSession.AimHelpMode = 0;

        // ---------------- title screen ----------------
        yield return new WaitForSeconds(1.5f);
        TitleMenu title = FindFirstObjectByType<TitleMenu>();
        yield return Shot("title_play");

        title.Select(1);
        yield return new WaitForSeconds(0.7f);
        yield return Shot("title_settings");

        title.Select(2);
        yield return new WaitForSeconds(0.7f);
        yield return Shot("title_quit");

        // fire at SETTINGS: the button explodes, then the settings open
        title.Select(1);
        yield return new WaitForSeconds(0.6f);
        title.FireSelected();
        yield return new WaitForSeconds(0.40f);
        yield return Shot("title_button_hit");
        yield return new WaitForSeconds(0.22f);
        yield return Shot("title_button_explodes");
        yield return new WaitForSeconds(0.7f);
        yield return Shot("settings");

        // closing the panel brings the button back
        title.CloseAll();
        yield return new WaitForSeconds(0.6f);
        yield return Shot("title_button_restored");

        title.OpenWorldMap();
        yield return new WaitForSeconds(0.3f);
        yield return Shot("worldmap");

        // ---------------- world 1, wall 1: a full round ----------------
        title.StartLevel(0, 0);
        yield return new WaitForSeconds(1.2f);
        yield return PlayWall("w1", true);

        // ---------------- one picture of every other world ----------------
        for (int w = 1; w < GameSession.WorldCount; w++)
        {
            GameSession.World = w;
            GameSession.Level = w == 4 ? 4 : 2;
            SceneManager.LoadScene("Breakout");
            yield return new WaitForSeconds(1.2f);

            Disable();
            yield return Aim(true);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("w" + (w + 1) + "_ready");

            GameManager.Instance.Fire();
            yield return WaitForContact(2.5f);
            yield return new WaitForSeconds(0.45f);
            yield return Shot("w" + (w + 1) + "_burst");
        }

        // ---------------- back on the title: the world map ----------------
        GameSession.OpenWorldMap = true;
        SceneManager.LoadScene("Title");
        yield return new WaitForSeconds(1.0f);
        yield return Shot("worldmap_after");

        Debug.Log("AUTOTEST DONE");
        Application.Quit();
    }

    void Disable()
    {
        GameManager game = GameManager.Instance;
        game.inputEnabled = false;
        game.cannon.inputEnabled = false;
    }

    /// <summary>Plays one wall to the end and takes pictures on the way.</summary>
    IEnumerator PlayWall(string tag, bool pictures)
    {
        GameManager game = GameManager.Instance;
        Disable();

        yield return Aim(true);
        yield return new WaitForSeconds(0.5f);
        if (pictures) yield return Shot(tag + "_aim");

        // a correct shot
        game.Fire();
        yield return new WaitForSeconds(0.08f);
        if (pictures) yield return Shot(tag + "_fire");
        yield return WaitForContact(2.5f);
        yield return new WaitForSeconds(0.33f);
        if (pictures) yield return Shot(tag + "_burst");
        yield return new WaitForSeconds(0.35f);
        if (pictures) yield return Shot(tag + "_fact");
        yield return Catch();

        // a wrong shot
        yield return Aim(false);
        yield return new WaitForSeconds(0.3f);
        game.Fire();
        yield return WaitForContact(2.5f);
        yield return new WaitForSeconds(0.2f);
        if (pictures) yield return Shot(tag + "_wrong_wobble");
        yield return new WaitForSeconds(0.45f);
        if (pictures) yield return Shot(tag + "_wrong_result");
        yield return Catch();

        // a missed ball: the cannon rolls away, the ball must be lost on the parapet
        if (pictures)
        {
            yield return Aim(false);
            yield return new WaitForSeconds(0.3f);
            int livesBefore = game.Lives;
            game.Fire();

            float t = 0f;
            bool closeShot = false;
            while (game.State == GameState.Playing && t < 12f)
            {
                t += Time.deltaTime;
                Vector3 b = game.ball.transform.position;
                game.cannon.MoveTo(b.x > 0f ? -6f : 6f);

                if (!closeShot && game.ball.GetComponent<Rigidbody>().linearVelocity.y < 0f && b.y < PlayArea.FloorY + 1.0f)
                {
                    closeShot = true;
                    yield return Shot(tag + "_miss_falling");
                }
                yield return null;
            }

            yield return Shot(tag + "_miss_lost");
            File.AppendAllText(Path.Combine(folder, "autotest_log.txt"),
                tag + " missed ball: lives " + livesBefore + " -> " + game.Lives + ", state " + game.State + "\n");

            // a Hot Shot: the number on the ball must change after every solved brick
            GameObject crateGO = Instantiate(game.powerUpPrefab, new Vector3(0f, 20f, 0f), Quaternion.identity);
            PowerUp crate = crateGO.GetComponent<PowerUp>();
            crate.type = PowerUpType.HotShot;
            game.CollectPowerUp(crate);
            Destroy(crateGO);

            yield return Aim(true);
            yield return new WaitForSeconds(0.3f);
            string numbers = game.ball.Number.ToString();
            int last = game.ball.Number;
            bool hotShot = false;
            game.Fire();

            t = 0f;
            while (game.State == GameState.Playing && t < 12f)
            {
                t += Time.deltaTime;
                Follow();
                if (game.ball.Number != last)
                {
                    last = game.ball.Number;
                    numbers += " -> " + last;
                    if (!hotShot)
                    {
                        hotShot = true;
                        yield return new WaitForSeconds(0.12f);
                        yield return Shot(tag + "_hotshot_new_number");
                    }
                }
                yield return null;
            }

            File.AppendAllText(Path.Combine(folder, "autotest_log.txt"),
                tag + " hot shot numbers on the ball: " + numbers + "\n");
        }

        // the rest of the wall
        int safety = 0;
        bool crateShot = false;
        bool streakShot = false;
        while (game.State != GameState.LevelComplete && game.State != GameState.GameOver && safety++ < 60)
        {
            yield return Aim(true);
            yield return new WaitForSeconds(0.25f);

            if (pictures && !streakShot && game.Streak >= 2)
            {
                streakShot = true;
                yield return new WaitForSeconds(0.4f);   // the number fades to ice blue
                yield return Shot(tag + "_streak_number");
            }
            game.Fire();

            float t = 0f;
            while (game.State == GameState.Playing && t < 12f)
            {
                t += Time.deltaTime;
                Follow();

                if (pictures && !crateShot && FindFirstObjectByType<PowerUp>() != null)
                {
                    crateShot = true;
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot(tag + "_powerup_crate");
                }

                yield return null;
            }

            if (pictures && crateShot && game.HasPowerUp && game.State == GameState.Ready)
            {
                crateShot = false;
                pictures = true;
                yield return Aim(true);
                yield return new WaitForSeconds(0.4f);
                yield return Shot(tag + "_powerup_active");
            }
        }

        // results: stars, two questions, buttons
        float wait = 0f;
        while ((ResultsScreen.Instance == null || !ResultsScreen.Instance.IsOpen) && wait < 6f)
        {
            wait += Time.deltaTime;
            yield return null;
        }

        yield return new WaitForSecondsRealtime(1.6f);
        yield return Shot(tag + "_results_question1");
        ResultsScreen.Instance.Menu.SubmitCurrent();
        yield return new WaitForSecondsRealtime(0.3f);
        yield return Shot(tag + "_results_question2");
        ResultsScreen.Instance.Menu.SubmitCurrent();
        yield return new WaitForSecondsRealtime(0.3f);
        yield return Shot(tag + "_results_next");
    }

    /// <summary>Rolls the cannon under the ball until it is caught (or lost).</summary>
    IEnumerator Catch()
    {
        GameManager game = GameManager.Instance;
        float t = 0f;

        while (game.State == GameState.Playing && t < 12f)
        {
            t += Time.deltaTime;
            Follow();
            yield return null;
        }

        yield return new WaitForSeconds(0.2f);
    }

    void Follow()
    {
        GameManager game = GameManager.Instance;
        if (game != null && game.ball != null)
            game.cannon.MoveTo(game.ball.transform.position.x);
    }

    IEnumerator WaitForContact(float timeout)
    {
        GameManager game = GameManager.Instance;
        int before = game.ShotsWithContact;
        float t = 0f;

        while (game.ShotsWithContact == before && game.State == GameState.Playing && t < timeout)
        {
            t += Time.deltaTime;
            yield return null;
        }
    }

    /// <summary>Finds a barrel angle whose first brick is right (or wrong, if asked for).</summary>
    IEnumerator Aim(bool correct)
    {
        GameManager game = GameManager.Instance;
        if (game.State != GameState.Ready)
            yield break;

        CannonController cannon = game.cannon;
        float best = 0f;
        bool found = false;

        // Try from several positions, starting where the cannon is.
        float[] offsets = { 0f, -2f, 2f, -4f, 4f, -6f, 6f };
        foreach (float offset in offsets)
        {
            if (offset != 0f)
            {
                cannon.MoveTo(Mathf.Clamp(offset, -6.5f, 6.5f));
                yield return new WaitForSeconds(0.5f);
            }

            float bestAbs = 999f;
            for (float a = -cannon.maxAimAngle; a <= cannon.maxAimAngle; a += 0.5f)
            {
                cannon.AimAngle = a;
                game.aimLine.Show(cannon.BallRestPosition, cannon.AimDirection, 2);
                Brick target = game.aimLine.Target;
                if (target == null)
                    continue;

                bool match = target.Task.result == game.CurrentNumber;
                if (match == correct && Mathf.Abs(a) < bestAbs)
                {
                    bestAbs = Mathf.Abs(a);
                    best = a;
                    found = true;
                }
            }

            if (found)
                break;
        }

        cannon.AimAngle = best;
        yield return null;
    }
}
