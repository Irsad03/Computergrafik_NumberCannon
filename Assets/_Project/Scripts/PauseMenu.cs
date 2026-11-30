using UnityEngine;

/// <summary>
/// Esc pauses the game and shows three choices: resume, restart the wall,
/// or go back to the world map. While it is open, time stands still
/// (Time.timeScale = 0), so the ball cannot fall out behind the menu.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    GameObject root;
    MenuList menu;
    bool open;

    void Update()
    {
        GameManager game = GameManager.Instance;
        if (game == null)
            return;

        bool canPause = game.State == GameState.Ready || game.State == GameState.Playing;

        if (InputCompat.CancelPressed() && (canPause || open))
        {
            if (open) Close();
            else Open();
            return;
        }

        if (open)
        {
            menu.Update();
            if (open && menu != null)
                menu.items[1].label.text = SoundText();   // also right after the M key
        }
    }

    void Open()
    {
        GameManager game = GameManager.Instance;
        open = true;
        game.SetPaused(true);

        Canvas canvas = UIKit.CreateCanvas("Pause Canvas", 40, transform);
        root = canvas.gameObject;
        UIKit.Veil(root.transform, new Color(0.02f, 0.01f, 0.06f, 0.72f));

        Vector2 centre = new Vector2(0.5f, 0.5f);
        Transform panel = UIKit.Box(root.transform, "Panel", centre, centre, Vector2.zero, new Vector2(760f, 610f), UIKit.Night).transform;

        UIKit.Label(panel, "Title", "PAUSED", 60, UIKit.Orange, TextAnchor.MiddleCenter, centre, new Vector2(0f, 220f), new Vector2(700f, 80f));

        menu = new MenuList();
        menu.Add(panel, "Resume", new Vector2(0f, 100f), new Vector2(560f, 72f), Close, 38);
        MenuList.Item sound = menu.Add(panel, SoundText(), new Vector2(0f, 10f), new Vector2(560f, 72f), ToggleSound, 38);
        sound.onAdjust = step => ToggleSound();
        menu.Add(panel, "Restart this wall", new Vector2(0f, -80f), new Vector2(560f, 72f), game.RestartGame, 38);
        menu.Add(panel, "World map", new Vector2(0f, -170f), new Vector2(560f, 72f), game.ToWorldMap, 38);
        menu.Open(0);
    }

    static string SoundText()
    {
        return GameSession.Muted ? "Sound:  Off  (M)" : "Sound:  On  (M)";
    }

    void ToggleSound()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.ToggleMute();
        else
            GameSession.Muted = !GameSession.Muted;

        if (menu != null)
            menu.items[1].label.text = SoundText();
    }

    void Close()
    {
        open = false;

        if (root != null)
            Destroy(root);

        if (GameManager.Instance != null)
            GameManager.Instance.SetPaused(false);
    }
}
