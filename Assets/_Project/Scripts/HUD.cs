using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The on-screen display during a wall: score, cannonballs left, streak,
/// the NEXT number, the active power-up and a short status line.
///
/// It does not store any values itself - it simply reads the GameManager
/// every frame. That way there is only one source of truth.
///
/// The HUD is built from code (UIKit) when the scene starts, so there is
/// nothing to wire up in the Inspector. To change a text, a size or a
/// position, edit Build() below.
/// </summary>
public class HUD : MonoBehaviour
{
    [Header("Colours")]
    public Color textColor = UIKit.Cream;
    public Color accentColor = UIKit.Orange;

    Text scoreText;
    Text worldText;
    Text wallText;
    Text statusText;
    Text hintText;
    Text streakText;
    Text nextText;
    Text bannerText;
    Text powerText;
    Image powerBox;
    Image[] lifeIcons;
    Image[] heatBars;

    int shownScore = -1;
    float scorePulse;

    void Awake()
    {
        Build();
    }

    void Build()
    {
        Canvas canvas = UIKit.CreateCanvas("HUD Canvas", 10, transform);
        Transform root = canvas.transform;

        Vector2 topLeft = new Vector2(0f, 1f);
        Vector2 topCentre = new Vector2(0.5f, 1f);
        Vector2 topRight = new Vector2(1f, 1f);
        Vector2 bottomLeft = new Vector2(0f, 0f);
        Vector2 bottomCentre = new Vector2(0.5f, 0f);
        Vector2 bottomRight = new Vector2(1f, 0f);

        // ---- top row -------------------------------------------------------
        UIKit.Label(root, "Score Caption", "SCORE", 22, UIKit.Dim, TextAnchor.UpperLeft, topLeft, new Vector2(48f, -14f), new Vector2(300f, 30f));
        scoreText = UIKit.Label(root, "Score", "0", 44, textColor, TextAnchor.UpperLeft, topLeft, new Vector2(48f, -36f), new Vector2(400f, 56f));

        worldText = UIKit.Label(root, "World", "", 30, textColor, TextAnchor.UpperCenter, topCentre, new Vector2(0f, -12f), new Vector2(900f, 40f));
        wallText = UIKit.Label(root, "Wall", "", 22, UIKit.Dim, TextAnchor.UpperCenter, topCentre, new Vector2(0f, -50f), new Vector2(900f, 30f));

        UIKit.Label(root, "Lives Caption", "CANNONBALLS", 22, UIKit.Dim, TextAnchor.UpperRight, topRight, new Vector2(-48f, -14f), new Vector2(300f, 30f));
        lifeIcons = new Image[5];
        for (int i = 0; i < lifeIcons.Length; i++)
            lifeIcons[i] = UIKit.Icon(root, "Life " + i, UIKit.CircleSprite, topRight, new Vector2(-66f - i * 46f, -64f), 36f, Color.white);

        // ---- message in the upper part of the field -------------------------
        bannerText = UIKit.Label(root, "Banner", "", 44, accentColor, TextAnchor.MiddleCenter, topCentre, new Vector2(0f, -130f), new Vector2(1400f, 60f));

        // ---- bottom row (on the parapet) -------------------------------------
        UIKit.Label(root, "Streak Caption", "STREAK", 22, UIKit.Dim, TextAnchor.LowerLeft, bottomLeft, new Vector2(48f, 66f), new Vector2(200f, 30f));
        streakText = UIKit.Label(root, "Streak", "×1", 44, textColor, TextAnchor.LowerLeft, bottomLeft, new Vector2(48f, 14f), new Vector2(160f, 56f));

        heatBars = new Image[5];
        for (int i = 0; i < heatBars.Length; i++)
            heatBars[i] = UIKit.Box(root, "Heat " + i, bottomLeft, new Vector2(0f, 0f), new Vector2(150f + i * 34f, 24f), new Vector2(26f, 34f), Color.white);

        powerBox = UIKit.Box(root, "Power-up", bottomLeft, new Vector2(0f, 0f), new Vector2(350f, 18f), new Vector2(330f, 54f), UIKit.Violet);
        powerText = UIKit.Label(powerBox.transform, "Text", "", 26, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 50f), false);

        statusText = UIKit.Label(root, "Status", "", 36, textColor, TextAnchor.LowerCenter, bottomCentre, new Vector2(60f, 46f), new Vector2(900f, 50f));
        hintText = UIKit.Label(root, "Hint", "", 20, UIKit.Dim, TextAnchor.LowerCenter, bottomCentre, new Vector2(60f, 14f), new Vector2(1100f, 30f));

        UIKit.Label(root, "Next Caption", "NEXT", 22, UIKit.Dim, TextAnchor.LowerRight, bottomRight, new Vector2(-150f, 40f), new Vector2(160f, 30f));
        Image nextBall = UIKit.Icon(root, "Next Ball", UIKit.CircleSprite, bottomRight, new Vector2(-88f, 54f), 84f, new Color(0.10f, 0.11f, 0.16f));
        nextText = UIKit.Label(nextBall.transform, "Number", "", 36, accentColor, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 60f), false);
    }

    void Update()
    {
        GameManager game = GameManager.Instance;
        if (game == null)
            return;

        // ---- score, with a little pulse when it changes ----------------------
        if (game.Score != shownScore)
        {
            if (shownScore >= 0)
                scorePulse = 1f;
            shownScore = game.Score;
            scoreText.text = game.Score.ToString();
        }

        scorePulse = Mathf.MoveTowards(scorePulse, 0f, Time.unscaledDeltaTime * 4f);
        scoreText.rectTransform.localScale = Vector3.one * (1f + 0.25f * scorePulse);
        scoreText.color = Color.Lerp(textColor, accentColor, scorePulse);

        worldText.text = game.World.name.ToUpper();
        wallText.text = "WALL " + (game.LevelIndex + 1) + " / " + GameSession.LevelsPerWorld + "     " + game.World.subtitle;

        // ---- cannonballs left ------------------------------------------------
        for (int i = 0; i < lifeIcons.Length; i++)
        {
            lifeIcons[i].enabled = i < game.startingLives;
            lifeIcons[i].color = i < game.Lives ? accentColor : new Color(0.25f, 0.22f, 0.34f, 0.9f);
        }

        // ---- streak ------------------------------------------------------------
        int multiplier = Mathf.Clamp(game.Streak, 1, 5);
        streakText.text = "×" + multiplier;
        streakText.color = game.Streak >= 2 ? accentColor : textColor;

        for (int i = 0; i < heatBars.Length; i++)
            heatBars[i].color = i < game.Streak
                ? Color.Lerp(UIKit.Orange, UIKit.Ember, i / 4f)
                : new Color(0.25f, 0.22f, 0.34f, 0.9f);

        // ---- power-up -----------------------------------------------------------
        powerBox.gameObject.SetActive(game.HasPowerUp);
        if (game.HasPowerUp)
        {
            powerBox.color = PowerUp.Tint(game.ActivePowerUp) * 0.75f + Color.black * 0.25f;
            powerText.text = PowerUp.Title(game.ActivePowerUp) + "  ·  " + game.PowerUpShots
                             + (game.PowerUpShots == 1 ? " shot" : " shots");
        }

        nextText.text = game.NextNumber.ToString();

        // ---- status line ----------------------------------------------------------
        statusText.text = StatusMessage(game);
        statusText.color = game.State == GameState.Ready ? accentColor : textColor;
        hintText.text = game.State == GameState.Ready && game.Shots < 3
            ? "A / D  MOVE        MOUSE  or  ARROW KEYS  AIM        SPACE  or  CLICK  FIRE        ESC  PAUSE"
            : "";

        // ---- banner (fades out) ------------------------------------------------------
        float left = game.BannerUntil - Time.time;
        if (left > 0f && !string.IsNullOrEmpty(game.Banner))
        {
            bannerText.text = game.Banner;
            Color c = game.BannerColor;
            c.a = Mathf.Clamp01(left / 0.5f);
            bannerText.color = c;
        }
        else
        {
            bannerText.text = "";
        }
    }

    string StatusMessage(GameManager game)
    {
        if (game.Paused)
            return "";

        switch (game.State)
        {
            case GameState.Ready:
                return "Which task makes " + game.CurrentNumber + "?";
            case GameState.Playing:
                return "Catch the cannonball!";
            default:
                return "";
        }
    }
}
