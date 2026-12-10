using UnityEngine;

/// <summary>
/// The settings. Kept short on purpose:
///
///   Volume ............... Left / Right changes it in steps of 10 %
///   Sound ................ On / Off (mute mode, also the M key)
///   Music ................ On / Off (background music only)
///   Effects .............. Off / Light / Normal / Max: how much the screen
///                          shakes, flashes and smokes (the children choose)
///   Aim help ............. Adaptive (fades as the child gets better),
///                          Always on (the teacher locks it on), or Off
///   (Which worlds and walls are open is decided by the teacher in the
///    dashboard, not here - see GameSession.IsWallOpen.)
///   Player ............... who is playing (name + class code), LoginPanel
///   Teacher report ....... what the game logged about the math
///   Reset progress ....... stars, best scores and the log (asks twice)
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    static readonly string[] AimModes = { "Adaptive", "Always on", "Off" };

    GameObject root;
    MenuList menu;
    TitleMenu owner;
    bool confirmReset;

    public bool IsOpen
    {
        get { return root != null; }
    }

    public void Open(TitleMenu title)
    {
        owner = title;
        confirmReset = false;

        Canvas canvas = UIKit.CreateCanvas("Settings Canvas", 20, transform);
        root = canvas.gameObject;
        UIKit.Veil(root.transform, new Color(0.02f, 0.01f, 0.06f, 0.78f));

        Vector2 centre = new Vector2(0.5f, 0.5f);
        Transform panel = UIKit.Box(root.transform, "Panel", centre, centre, Vector2.zero, new Vector2(1000f, 960f), UIKit.Night).transform;

        UIKit.Label(panel, "Title", "SETTINGS", 58, UIKit.Orange, TextAnchor.MiddleCenter, centre, new Vector2(0f, 412f), new Vector2(900f, 70f));

        Vector2 size = new Vector2(820f, 64f);
        const float top = 322f, gap = 72f;
        menu = new MenuList();

        MenuList.Item volume = menu.Add(panel, "", new Vector2(0f, top), size, null, 34);
        volume.onAdjust = step => { GameSession.Volume = Mathf.Round((GameSession.Volume + step * 0.1f) * 10f) / 10f; Refresh(); };

        MenuList.Item sound = menu.Add(panel, "", new Vector2(0f, top - gap), size, ToggleMute, 34);
        sound.onAdjust = step => ToggleMute();

        MenuList.Item music = menu.Add(panel, "", new Vector2(0f, top - 2f * gap), size, ToggleMusic, 34);
        music.onAdjust = step => ToggleMusic();

        MenuList.Item effects = menu.Add(panel, "", new Vector2(0f, top - 3f * gap), size, () => StepEffects(1), 34);
        effects.onAdjust = StepEffects;

        MenuList.Item aim = menu.Add(panel, "", new Vector2(0f, top - 4f * gap), size, null, 34);
        aim.onAdjust = step => { GameSession.AimHelpMode = (GameSession.AimHelpMode + step + 3) % 3; Refresh(); };

        menu.Add(panel, "", new Vector2(0f, top - 5f * gap), size, () => owner.OpenLogin(), 34);

        menu.Add(panel, "Teacher report", new Vector2(0f, top - 6f * gap), size, () => owner.OpenTeacher(), 34);

        menu.Add(panel, "", new Vector2(0f, top - 7f * gap), size, () =>
        {
            if (!confirmReset)
            {
                confirmReset = true;
            }
            else
            {
                GameSession.ResetProgress();
                confirmReset = false;
            }
            Refresh();
        }, 34);

        menu.Add(panel, "Back", new Vector2(0f, top - 8f * gap), size, Close, 34);

        UIKit.Label(panel, "Hint", "UP / DOWN   SELECT          LEFT / RIGHT   CHANGE          ESC   BACK",
            22, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, -426f), new Vector2(900f, 34f));

        Refresh();
        menu.Open(0);
    }

    void Refresh()
    {
        menu.items[0].label.text = "Volume      <  " + Mathf.RoundToInt(GameSession.Volume * 100f) + " %  >";
        menu.items[1].label.text = "Sound      <  " + (GameSession.Muted ? "Off (muted)" : "On") + "  >";
        menu.items[2].label.text = "Music      <  " + (GameSession.MusicOn ? "On" : "Off") + "  >";
        menu.items[3].label.text = "Effects      <  " + Juice.LevelName + "  >";
        menu.items[4].label.text = "Aim help      <  " + AimModes[GameSession.AimHelpMode] + "  >";
        menu.items[5].label.text = "Player      " + (PlayerProfile.HasName ? PlayerProfile.Summary : "nobody yet");
        menu.items[7].label.text = confirmReset ? "Really reset?  Press again" : "Reset progress";
    }

    void ToggleMusic()
    {
        GameSession.MusicOn = !GameSession.MusicOn;
        Refresh();
    }

    void StepEffects(int step)
    {
        Juice.Step(step);
        Refresh();

        // A small taste of the new level, so the child feels the difference.
        Juice.Shake(0.25f, 0.25f);
    }

    void ToggleMute()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.ToggleMute();
        else
            GameSession.Muted = !GameSession.Muted;
        Refresh();
    }

    public void Close()
    {
        if (root != null)
        {
            GameSession.Save();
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
            Close();
            return;
        }

        menu.Update();

        // Keeps the labels right, also when M is pressed while the settings are open.
        if (menu != null)
            Refresh();
    }
}
