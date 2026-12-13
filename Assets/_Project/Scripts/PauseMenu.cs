using UnityEngine;

// Esc pause menu (timeScale 0): resume, sound, effects, restart, world map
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
            {
                menu.items[1].label.text = SoundText();   // also after M
                menu.items[2].label.text = EffectsText();
            }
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
        Transform panel = UIKit.Box(root.transform, "Panel", centre, centre, Vector2.zero, new Vector2(760f, 700f), UIKit.Night).transform;

        UIKit.Label(panel, "Title", "PAUSED", 60, UIKit.Orange, TextAnchor.MiddleCenter, centre, new Vector2(0f, 262f), new Vector2(700f, 80f));

        Vector2 size = new Vector2(600f, 72f);
        menu = new MenuList();
        menu.Add(panel, "Resume", new Vector2(0f, 142f), size, Close, 38);
        MenuList.Item sound = menu.Add(panel, SoundText(), new Vector2(0f, 52f), size, ToggleSound, 38);
        sound.onAdjust = step => ToggleSound();
        MenuList.Item effects = menu.Add(panel, EffectsText(), new Vector2(0f, -38f), size, () => StepEffects(1), 38);
        effects.onAdjust = StepEffects;
        menu.Add(panel, "Restart this wall", new Vector2(0f, -128f), size, game.RestartGame, 38);
        menu.Add(panel, "World map", new Vector2(0f, -218f), size, game.ToWorldMap, 38);
        menu.Open(0);
    }

    static string EffectsText()
    {
        return "Effects:  <  " + Juice.LevelName + "  >";
    }

    void StepEffects(int step)
    {
        Juice.Step(step);
        GameSession.Save();
        if (menu != null)
            menu.items[2].label.text = EffectsText();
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
