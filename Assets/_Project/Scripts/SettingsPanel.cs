using UnityEngine;

/// <summary>
/// The settings. Kept short on purpose:
///
///   Volume ............... Left / Right changes it in steps of 10 %
///   Sound ................ On / Off (mute mode, also the M key)
///   Aim help ............. Adaptive (fades as the child gets better),
///                          Always on (the teacher locks it on), or Off
///   All worlds open ...... teacher option, ignores the star requirement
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
        Transform panel = UIKit.Box(root.transform, "Panel", centre, centre, Vector2.zero, new Vector2(1000f, 860f), UIKit.Night).transform;

        UIKit.Label(panel, "Title", "SETTINGS", 58, UIKit.Orange, TextAnchor.MiddleCenter, centre, new Vector2(0f, 360f), new Vector2(900f, 70f));

        Vector2 size = new Vector2(820f, 70f);
        menu = new MenuList();

        MenuList.Item volume = menu.Add(panel, "", new Vector2(0f, 262f), size, null, 34);
        volume.onAdjust = step => { GameSession.Volume = Mathf.Round((GameSession.Volume + step * 0.1f) * 10f) / 10f; Refresh(); };

        MenuList.Item sound = menu.Add(panel, "", new Vector2(0f, 180f), size, ToggleMute, 34);
        sound.onAdjust = step => ToggleMute();

        MenuList.Item aim = menu.Add(panel, "", new Vector2(0f, 98f), size, null, 34);
        aim.onAdjust = step => { GameSession.AimHelpMode = (GameSession.AimHelpMode + step + 3) % 3; Refresh(); };

        MenuList.Item unlock = menu.Add(panel, "", new Vector2(0f, 16f), size, null, 34);
        unlock.onAdjust = step => { GameSession.UnlockAll = !GameSession.UnlockAll; Refresh(); };

        menu.Add(panel, "Teacher report", new Vector2(0f, -66f), size, () => owner.OpenTeacher(), 34);

        menu.Add(panel, "", new Vector2(0f, -148f), size, () =>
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

        menu.Add(panel, "Back", new Vector2(0f, -230f), size, Close, 34);

        UIKit.Label(panel, "Hint", "UP / DOWN   SELECT          LEFT / RIGHT   CHANGE          ESC   BACK",
            22, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, -380f), new Vector2(900f, 34f));

        Refresh();
        menu.Open(0);
    }

    void Refresh()
    {
        menu.items[0].label.text = "Volume      <  " + Mathf.RoundToInt(GameSession.Volume * 100f) + " %  >";
        menu.items[1].label.text = "Sound      <  " + (GameSession.Muted ? "Off (muted)" : "On") + "  >";
        menu.items[2].label.text = "Aim help      <  " + AimModes[GameSession.AimHelpMode] + "  >";
        menu.items[3].label.text = "All worlds open      <  " + (GameSession.UnlockAll ? "Yes" : "No") + "  >";
        menu.items[5].label.text = confirmReset ? "Really reset?  Press again" : "Reset progress";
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
