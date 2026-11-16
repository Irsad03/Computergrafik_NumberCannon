using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The four situations the game can be in.
/// </summary>
public enum GameState
{
    Ready,     // ball sits on the paddle, waiting for the player to launch
    Playing,   // ball is flying
    GameOver,  // no lives left
    Victory    // all bricks destroyed
}

/// <summary>
/// The "brain" of the game: it keeps score, lives and knows whether the game
/// is running, over, or won.
///
/// Other scripts talk to it through the shared Instance, for example:
///     GameManager.Instance.AddScore(10);
/// </summary>
public class GameManager : MonoBehaviour
{
    /// <summary>
    /// A static field belongs to the class itself, not to one object.
    /// That makes it reachable from anywhere with GameManager.Instance.
    /// </summary>
    public static GameManager Instance;

    [Header("Rules")]
    [Tooltip("How many balls the player may lose before the game ends.")]
    public int startingLives = 3;

    [Header("Scene references")]
    [Tooltip("The ball in the scene. Drag it into this slot.")]
    public BallController ball;

    // These can be read from other scripts, but only this script may change
    // them (that is what "private set" means).
    public GameState State { get; private set; }
    public int Score { get; private set; }
    public int Lives { get; private set; }

    void Awake()
    {
        // Remember this object so the rest of the game can find it.
        Instance = this;

        Score = 0;
        Lives = startingLives;
        State = GameState.Ready;
    }

    void Start()
    {
        // Put the ball on the paddle before the first frame is drawn.
        if (ball != null)
            ball.ResetToPaddle();
    }

    void Update()
    {
        // All input goes through InputCompat, so the game works with either
        // input backend. See InputCompat.cs.
        bool pressed = InputCompat.PointerPressed();

        if (State == GameState.Ready && (pressed || InputCompat.SpacePressed()))
        {
            State = GameState.Playing;
            ball.Launch();
        }
        else if ((State == GameState.GameOver || State == GameState.Victory)
                 && (pressed || InputCompat.RestartPressed()))
        {
            RestartGame();
        }
    }

    /// <summary>Adds points to the player's score.</summary>
    public void AddScore(int amount)
    {
        Score += amount;
    }

    /// <summary>
    /// Called when the ball falls out of the play field.
    /// Costs one life, and either resets the ball or ends the game.
    /// </summary>
    public void LoseLife()
    {
        // Ignore if the ball falls while the game is not actually running.
        if (State != GameState.Playing)
            return;

        Lives--;

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayLifeLost();

        if (Camera.main != null)
        {
            CameraShake shake = Camera.main.GetComponent<CameraShake>();
            if (shake != null)
                shake.Shake(0.18f, 0.3f);
        }

        if (Lives <= 0)
        {
            State = GameState.GameOver;
        }
        else
        {
            State = GameState.Ready;
        }

        ball.ResetToPaddle();
    }

    /// <summary>Called by the level when its last brick is destroyed.</summary>
    public void WinLevel()
    {
        if (State != GameState.Playing)
            return;

        State = GameState.Victory;

        if (ball != null)
            ball.ResetToPaddle();
    }

    /// <summary>Loads the scene again from scratch - the simplest restart.</summary>
    public void RestartGame()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
