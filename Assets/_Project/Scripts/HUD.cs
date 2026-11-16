using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps the on-screen text up to date: score, lives and the status message
/// in the middle ("CLICK TO LAUNCH", "GAME OVER", ...).
///
/// It does not store any values itself - it simply reads the GameManager every
/// frame. That way there is only one source of truth for the game state.
/// </summary>
public class HUD : MonoBehaviour
{
    [Header("Text references")]
    public Text scoreText;
    public Text livesText;
    public Text statusText;

    [Header("Status colours")]
    public Color readyColor = new Color(0.65f, 0.71f, 0.99f);   // soft indigo
    public Color gameOverColor = new Color(0.97f, 0.44f, 0.44f); // red
    public Color victoryColor = new Color(0.20f, 0.83f, 0.60f);  // green

    void Update()
    {
        GameManager game = GameManager.Instance;
        if (game == null)
            return;

        if (scoreText != null)
            scoreText.text = "SCORE  " + game.Score.ToString("000");

        if (livesText != null)
            livesText.text = "LIVES  " + game.Lives;

        if (statusText != null)
        {
            statusText.text = StatusMessage(game.State);
            statusText.color = StatusColor(game.State);
        }
    }

    string StatusMessage(GameState state)
    {
        switch (state)
        {
            case GameState.Ready:
                return "CLICK TO LAUNCH";
            case GameState.GameOver:
                return "GAME OVER  -  PRESS R OR CLICK TO PLAY AGAIN";
            case GameState.Victory:
                return "LEVEL CLEARED  -  PRESS R OR CLICK TO PLAY AGAIN";
            default:
                return "";
        }
    }

    Color StatusColor(GameState state)
    {
        switch (state)
        {
            case GameState.GameOver:
                return gameOverColor;
            case GameState.Victory:
                return victoryColor;
            default:
                return readyColor;
        }
    }
}
