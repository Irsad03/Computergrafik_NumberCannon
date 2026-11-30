using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The screen after a wall: stars, score, and two quick reflection
/// questions ("Which task was hard?", "Which trick helped you?").
///
/// The questions take a few seconds, never happen during play, and their
/// answers go into the teacher log. After that the child chooses how to go
/// on: next wall, play again, or back to the world map.
///
/// Stars reward mastery, not minutes:
///     1  the wall is cleared
///     2  at least 80 % first-shot hits
///     3  no ball bounced off a wrong brick
/// </summary>
public class ResultsScreen : MonoBehaviour
{
    public static ResultsScreen Instance;

    static readonly string[] Tricks =
    {
        "Swapping the factors  (7 × 8 = 8 × 7)",
        "Splitting the task  (7 × 8 = 7 × 7 + 7)",
        "Counting in steps  (8, 16, 24 ...)",
        "I just knew it"
    };

    GameObject root;
    Transform panel;
    Text questionText;
    Image[] stars;
    MenuList menu;
    string hardTask = "";
    bool open;

    void Awake()
    {
        Instance = this;
    }

    public bool IsOpen
    {
        get { return open; }
    }

    /// <summary>The menu that is currently on screen (used by the demo mode).</summary>
    public MenuList Menu
    {
        get { return menu; }
    }

    public void Show(bool cleared)
    {
        GameManager game = GameManager.Instance;
        if (game == null || open)
            return;

        open = true;

        Canvas canvas = UIKit.CreateCanvas("Results Canvas", 30, transform);
        root = canvas.gameObject;
        UIKit.Veil(root.transform, new Color(0.02f, 0.01f, 0.06f, 0.72f));

        Vector2 centre = new Vector2(0.5f, 0.5f);
        panel = UIKit.Box(root.transform, "Panel", centre, centre, Vector2.zero, new Vector2(1180f, 900f), UIKit.Night).transform;

        UIKit.Label(panel, "Title", cleared ? "WALL CLEARED!" : "OUT OF CANNONBALLS", 64,
            cleared ? UIKit.Orange : UIKit.Blue, TextAnchor.MiddleCenter, centre, new Vector2(0f, 380f), new Vector2(1100f, 80f));

        UIKit.Label(panel, "World", game.World.name + "  ·  Wall " + (game.LevelIndex + 1) + " of " + GameSession.LevelsPerWorld,
            26, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, 322f), new Vector2(1100f, 36f));

        // ---- stars -----------------------------------------------------------
        stars = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            stars[i] = UIKit.Icon(panel, "Star " + i, UIKit.StarSprite, centre, new Vector2((i - 1) * 150f, 228f),
                i == 1 ? 140f : 118f, new Color(0.22f, 0.19f, 0.32f));
            stars[i].gameObject.SetActive(cleared);
        }

        // ---- numbers ----------------------------------------------------------
        int best = GameSession.GetBest(game.WorldIndex, game.LevelIndex);
        string scoreLine = "SCORE  " + game.Score;
        if (cleared)
            scoreLine += game.NewBest ? "      NEW PERSONAL BEST!" : "      BEST  " + best;

        UIKit.Label(panel, "Score", scoreLine, 40, UIKit.Cream, TextAnchor.MiddleCenter, centre,
            new Vector2(0f, cleared ? 122f : 220f), new Vector2(1100f, 50f));

        int flights = game.ShotsOnTarget + game.ShotsMissed;
        string detail = "Shots that solved a brick  " + game.ShotsOnTarget + " of " + flights
                        + "  (" + Mathf.RoundToInt(game.ShotAccuracy * 100f) + " %)"
                        + "        Longest streak  ×" + Mathf.Max(1, game.BestStreak);

        UIKit.Label(panel, "Detail", detail, 26, UIKit.Dim, TextAnchor.MiddleCenter, centre,
            new Vector2(0f, cleared ? 72f : 165f), new Vector2(1100f, 36f));

        // ---- badges: they name the math strategy --------------------------------
        string badge = "";
        if (cleared && game.UnlockedNextWorld)
            badge = "NEW WORLD UNLOCKED:  " + MathWorld.All[game.WorldIndex + 1].name.ToUpper();
        else if (cleared && game.Stars == 3)
            badge = "Badge  ·  REVERSE THINKER  ·  every shot solved a brick";
        else if (cleared && game.BestStreak >= 5)
            badge = "Badge  ·  HOT CANNON  ·  five first-shot hits in a row";
        else if (!cleared)
            badge = "A wrong brick never costs a cannonball - only a missed catch does.";

        UIKit.Label(panel, "Badge", badge, 28, cleared ? UIKit.Green : UIKit.Dim, TextAnchor.MiddleCenter, centre,
            new Vector2(0f, cleared ? 22f : 100f), new Vector2(1100f, 40f));

        questionText = UIKit.Label(panel, "Question", "", 36, UIKit.Cream, TextAnchor.MiddleCenter, centre,
            new Vector2(0f, -48f), new Vector2(1100f, 50f));

        menu = new MenuList();

        if (cleared)
        {
            StartCoroutine(PopStars(game.Stars));
            AskHardTask();

            if (game.UnlockedNextWorld && AudioManager.Instance != null)
                AudioManager.Instance.PlayVoice("voice_world_unlocked");
        }
        else
        {
            ShowButtons(false);
        }
    }

    // ---------------------------------------------------------------- question 1

    void AskHardTask()
    {
        questionText.text = "Which task was hard?";

        List<string> candidates = GameManager.Instance.HardTaskCandidates();
        candidates.Add("None of them");

        menu.Clear();
        for (int i = 0; i < candidates.Count; i++)
        {
            string answer = candidates[i];
            menu.Add(panel, answer, new Vector2(0f, -128f - i * 74f), new Vector2(620f, 64f), () =>
            {
                hardTask = answer;
                AskTrick();
            }, 34);
        }

        menu.Open(0);
    }

    // ---------------------------------------------------------------- question 2

    void AskTrick()
    {
        questionText.text = "Which trick helped you?";

        menu.Clear();
        for (int i = 0; i < Tricks.Length; i++)
        {
            string answer = Tricks[i];
            menu.Add(panel, answer, new Vector2(0f, -128f - i * 74f), new Vector2(820f, 64f), () =>
            {
                GameManager game = GameManager.Instance;
                TeacherLog.RecordReflection(game.WorldIndex, game.LevelIndex, hardTask, answer);
                ShowButtons(true);
            }, 30);
        }

        menu.Open(0);
    }

    // ---------------------------------------------------------------- what next?

    void ShowButtons(bool cleared)
    {
        GameManager game = GameManager.Instance;
        questionText.text = cleared ? "Thank you! What next?" : "Try the same wall again?";

        menu.Clear();
        float y = -128f;

        if (cleared)
        {
            bool lastWall = game.LevelIndex + 1 >= GameSession.LevelsPerWorld;
            bool nextWorldOpen = game.WorldIndex + 1 < GameSession.WorldCount && GameSession.IsUnlocked(game.WorldIndex + 1);

            string next = !lastWall ? "Next wall"
                : (nextWorldOpen ? "Next world:  " + MathWorld.All[game.WorldIndex + 1].name : "World map");

            menu.Add(panel, next, new Vector2(0f, y), new Vector2(620f, 68f), game.NextLevel, 36);
            y -= 80f;
        }

        menu.Add(panel, cleared ? "Play this wall again" : "Try again", new Vector2(0f, y), new Vector2(620f, 68f), game.RestartGame, 36);
        y -= 80f;
        menu.Add(panel, "World map", new Vector2(0f, y), new Vector2(620f, 68f), game.ToWorldMap, 36);

        menu.Open(0);
    }

    // ---------------------------------------------------------------- stars

    IEnumerator PopStars(int earned)
    {
        yield return new WaitForSecondsRealtime(0.35f);

        for (int i = 0; i < earned && i < stars.Length; i++)
        {
            stars[i].color = UIKit.Orange;

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play("star_pop", 0.7f, 0f);

            // a quick "pop": bigger, then back to normal
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.28f;
                float s = 1f + 0.45f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                stars[i].rectTransform.localScale = Vector3.one * s;
                yield return null;
            }

            stars[i].rectTransform.localScale = Vector3.one;
            yield return new WaitForSecondsRealtime(0.12f);
        }
    }

    void Update()
    {
        if (open && menu != null)
            menu.Update();
    }
}
