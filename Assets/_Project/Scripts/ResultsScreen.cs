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
/// Stars reward mastery, not minutes (GameManager.WinLevel):
///     every wall starts with 3 stars, one star less every time
///       - two caught shots in a row solve nothing, or
///       - two cannonballs are lost in a row;
///     a single lost ball costs nothing, a cleared wall keeps at least 1 star
///
/// An earned star pops in as a little film rendered in Blender
/// (Resources/Juice/StarPop.png: 24 frames in a 6 x 4 grid, made by
/// BlenderSource/scripts/build_juice.py): it spins in, overshoots, flashes
/// light rays and twinkles. Without that picture the stars simply pop.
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

    /// <summary>The tricks for the plus / minus worlds (6 to 8).</summary>
    static readonly string[] PlusMinusTricks =
    {
        "Going via the ten  (38 + 7 = 38 + 2 + 5)",
        "Tens first, then ones  (34 + 25 = 54 + 5)",
        "Adding up  (63 - 37:  37 + 26 = 63)",
        "I just knew it"
    };

    // the Blender star film
    const string StarFilm = "Juice/StarPop";
    const int FilmColumns = 6;
    const int FilmRows = 4;
    const int FilmFrames = FilmColumns * FilmRows;
    const float FilmFps = 30f;
    const float FilmSize = 2.23f;    // the Blender star fills less of its frame than the UI star sprite

    GameObject root;
    Transform panel;
    Text questionText;
    Image[] stars;
    RawImage[] starFilms;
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

        UIKit.Label(panel, "World", game.World.name + "    Wall " + (game.LevelIndex + 1) + " of " + GameSession.LevelsPerWorld,
            26, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, 322f), new Vector2(1100f, 36f));

        // ---- stars -----------------------------------------------------------
        stars = new Image[3];
        starFilms = new RawImage[3];
        Texture2D film = Resources.Load<Texture2D>(StarFilm);
        for (int i = 0; i < 3; i++)
        {
            float size = i == 1 ? 140f : 118f;
            stars[i] = UIKit.Icon(panel, "Star " + i, UIKit.StarSprite, centre, new Vector2((i - 1) * 150f, 228f),
                size, new Color(0.22f, 0.19f, 0.32f));
            stars[i].gameObject.SetActive(cleared);

            if (film != null)
            {
                RectTransform rect = UIKit.Rect(stars[i].transform, "Blender Star", centre, centre, Vector2.zero,
                    Vector2.one * size * FilmSize);
                RawImage image = rect.gameObject.AddComponent<RawImage>();
                image.texture = film;
                image.raycastTarget = false;
                image.enabled = false;
                ShowFrame(image, 0);
                starFilms[i] = image;
            }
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
        else if (cleared && game.ShotsMissed == 0)
            badge = "Badge    REVERSE THINKER    every shot solved a brick";
        else if (cleared && game.BestStreak >= 5)
            badge = "Badge    HOT CANNON    five first-shot hits in a row";
        else if (cleared && game.StarPenalty > 0)
            badge = "Find the task by the second shot - and catch every ball - for 3 stars.";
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
        string[] tricks = GameManager.Instance.World.IsPlusMinus ? PlusMinusTricks : Tricks;
        for (int i = 0; i < tricks.Length; i++)
        {
            string answer = tricks[i];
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
            string next = "World map";
            if (GameSession.NextOpenWall(game.WorldIndex, game.LevelIndex, out int nextWorld, out int nextLevel))
            {
                if (nextWorld != game.WorldIndex)
                    next = "Next world:  " + MathWorld.All[nextWorld].name;
                else if (nextLevel == game.LevelIndex + 1)
                    next = "Next wall";
                else
                    next = "Next open wall:  " + (nextLevel + 1);
            }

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
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play("star_pop", 0.7f, 0f);

            // The Blender star takes the place of the grey one. The next star
            // starts while this one is still settling.
            if (starFilms != null && starFilms[i] != null)
            {
                stars[i].color = Color.clear;
                StartCoroutine(PlayStarFilm(starFilms[i]));
                StartCoroutine(PunchPanel(0.06f + 0.04f * i));
                Juice.Flash(new Color(1f, 0.8f, 0.3f, 0.3f + 0.1f * i), 0.3f);
                Juice.Shake(0.15f + 0.1f * i, 0.3f);
                yield return new WaitForSecondsRealtime(0.38f);
                continue;
            }

            stars[i].color = UIKit.Orange;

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

    IEnumerator PlayStarFilm(RawImage image)
    {
        image.enabled = true;
        float t = 0f;
        int shown = 0;
        ShowFrame(image, 0);

        while (shown < FilmFrames - 1)
        {
            yield return null;
            t += Time.unscaledDeltaTime;
            int frame = Mathf.Min(FilmFrames - 1, Mathf.FloorToInt(t * FilmFps));
            if (frame != shown)
            {
                shown = frame;
                ShowFrame(image, frame);
            }
        }
    }

    /// <summary>The whole panel jumps a little when a star lands.</summary>
    IEnumerator PunchPanel(float amount)
    {
        float t = 0f;
        while (t < 1f && panel != null)
        {
            t += Time.unscaledDeltaTime / 0.3f;
            float k = Mathf.Clamp01(t);
            float s = 1f + amount * Mathf.Sin(k * Mathf.PI * 3f) * (1f - k);
            panel.localScale = new Vector3(s, s, 1f);
            yield return null;
        }

        if (panel != null)
            panel.localScale = Vector3.one;
    }

    /// <summary>Shows one picture of the grid (frame 0 = top left, row by row).</summary>
    static void ShowFrame(RawImage image, int frame)
    {
        int column = frame % FilmColumns;
        int row = frame / FilmColumns;
        image.uvRect = new Rect((float)column / FilmColumns, 1f - (float)(row + 1) / FilmRows,
            1f / FilmColumns, 1f / FilmRows);
    }

    void Update()
    {
        if (open && menu != null)
            menu.Update();
    }
}
