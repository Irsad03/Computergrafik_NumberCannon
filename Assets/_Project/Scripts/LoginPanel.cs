using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// "Who is playing?" - the child types a name and the class code from the
/// teacher. Opens on the title screen when nobody is set yet, and from
/// Settings → Player to change the child.
///
///   typing ............ goes into the selected field
///   Up / Down / Tab ... next / previous field
///   Enter ............. next field, or start
///   Mouse ............. click a field or a button
///
/// Without a class code the child can still play; the data then stays on
/// this computer (teacher report / dashboard as before).
/// </summary>
public class LoginPanel : MonoBehaviour
{
    const int MaxName = 20;
    const int MaxCode = 8;

    GameObject root;
    TitleMenu owner;
    Action onDone;

    // 0 = name, 1 = class code, 2 = start, 3 = play without class
    int index;
    readonly string[] values = { "", "" };
    Image[] frames;
    Image[] boxes;
    Text[] texts;
    Text status;
    bool checking;
    float caretTime;

    public bool IsOpen
    {
        get { return root != null; }
    }

    public void Open(TitleMenu title, Action done = null)
    {
        owner = title;
        onDone = done;
        values[0] = PlayerProfile.Name;
        values[1] = PlayerProfile.ClassCode;
        checking = false;

        Canvas canvas = UIKit.CreateCanvas("Login Canvas", 25, transform);
        root = canvas.gameObject;
        UIKit.Veil(root.transform, new Color(0.02f, 0.01f, 0.06f, 0.82f));

        Vector2 centre = new Vector2(0.5f, 0.5f);
        Transform panel = UIKit.Box(root.transform, "Panel", centre, centre, Vector2.zero, new Vector2(1100f, 780f), UIKit.Night).transform;

        UIKit.Label(panel, "Title", "WHO IS PLAYING?", 58, UIKit.Orange, TextAnchor.MiddleCenter, centre, new Vector2(0f, 318f), new Vector2(1000f, 70f));
        UIKit.Label(panel, "Sub", "Type your name. Your teacher gives you the class code.", 28, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, 258f), new Vector2(1000f, 40f));

        frames = new Image[4];
        boxes = new Image[4];
        texts = new Text[4];

        AddField(panel, 0, "Your name", 150f);
        AddField(panel, 1, "Class code", 10f);

        status = UIKit.Label(panel, "Status", "", 26, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, -72f), new Vector2(1000f, 36f));

        AddButton(panel, 2, "Let's go!", new Vector2(0f, -160f), new Vector2(560f, 76f), 38);
        AddButton(panel, 3, "Play without a class", new Vector2(0f, -258f), new Vector2(560f, 60f), 28);

        UIKit.Label(panel, "Hint", "TYPE          UP / DOWN   FIELD          ENTER   NEXT", 22, UIKit.Dim, TextAnchor.MiddleCenter,
            centre, new Vector2(0f, -346f), new Vector2(1000f, 34f));

        index = values[0].Length == 0 ? 0 : (values[1].Length == 0 ? 1 : 2);
        ShowStatus(CloudSync.IsConfigured ? "" : "Online class not set up yet - you can still play.", UIKit.Dim);

        InputCompat.TextInputActive = true;
        if (Keyboard.current != null)
            Keyboard.current.onTextInput += OnTextInput;

        Refresh();
    }

    void AddField(Transform panel, int i, string caption, float y)
    {
        Vector2 centre = new Vector2(0.5f, 0.5f);
        UIKit.Label(panel, "Caption " + i, caption, 30, UIKit.Cream, TextAnchor.MiddleRight, centre, new Vector2(-330f, y), new Vector2(260f, 44f));

        frames[i] = UIKit.Box(panel, "Frame " + i, centre, centre, new Vector2(110f, y), new Vector2(620f, 82f), UIKit.Orange);
        boxes[i] = UIKit.Box(panel, "Field " + i, centre, centre, new Vector2(110f, y), new Vector2(608f, 70f), new Color(0.12f, 0.09f, 0.22f, 1f));
        texts[i] = UIKit.Label(boxes[i].transform, "Value", "", 40, UIKit.Cream, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(560f, 60f), false);
    }

    void AddButton(Transform panel, int i, string label, Vector2 position, Vector2 size, int fontSize)
    {
        Vector2 centre = new Vector2(0.5f, 0.5f);
        frames[i] = null;
        boxes[i] = UIKit.Box(panel, "Button " + i, centre, centre, position, size, UIKit.Violet);
        texts[i] = UIKit.Label(boxes[i].transform, "Label", label, fontSize, UIKit.Cream, TextAnchor.MiddleCenter, centre, Vector2.zero, size, false);
    }

    // ---------------------------------------------------------------- typing

    void OnTextInput(char c)
    {
        if (!IsOpen || checking || index > 1 || char.IsControl(c))
            return;

        if (index == 0)
        {
            if (values[0].Length < MaxName && (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '.' || c == '\''))
                values[0] += c;
        }
        else
        {
            c = char.ToUpperInvariant(c);
            if (values[1].Length < MaxCode && ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')))
                values[1] += c;
        }

        caretTime = 0f;
        Refresh();
    }

    void Update()
    {
        if (!IsOpen)
            return;

        caretTime += Time.unscaledDeltaTime;
        Keyboard k = Keyboard.current;

        if (!checking && k != null)
        {
            if (k.backspaceKey.wasPressedThisFrame && index <= 1 && values[index].Length > 0)
                values[index] = values[index].Substring(0, values[index].Length - 1);

            // Only the arrow keys here: W / S are letters of a name.
            if (k.upArrowKey.wasPressedThisFrame) Move(-1);
            if (k.downArrowKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame) Move(1);

            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)
                Submit();

            // Esc closes only when somebody was set before (changing the player).
            if (k.escapeKey.wasPressedThisFrame && PlayerProfile.HasName)
            {
                Close();
                return;
            }
        }

        // Mouse: hover selects, click chooses.
        if (!checking && (InputCompat.PointerPressed() || InputCompat.PointerMovement() > 0.5f))
        {
            for (int i = 0; i < boxes.Length; i++)
            {
                RectTransform r = (frames[i] != null ? frames[i] : boxes[i]).rectTransform;
                if (!UIKit.PointerOver(r))
                    continue;

                if (InputCompat.PointerPressed())
                {
                    index = i;
                    if (i >= 2) Submit();
                }
                else if (i >= 2)
                {
                    index = i;
                }
            }
        }

        if (IsOpen)
            Refresh();
    }

    void Move(int step)
    {
        index = (index + step + 4) % 4;
        caretTime = 0f;
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("menu_move", 0.5f);
    }

    // ---------------------------------------------------------------- done

    void Submit()
    {
        if (index == 0)
        {
            index = 1;
            return;
        }

        string name = values[0].Trim();
        if (name.Length == 0)
        {
            index = 0;
            ShowStatus("Please type your name first.", UIKit.Ember);
            return;
        }

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("menu_select", 0.7f);

        string code = index == 3 ? "" : values[1].Trim();

        if (code.Length == 0 || !CloudSync.IsConfigured)
        {
            Finish(name, code, "");
            return;
        }

        // Ask the server whether the class exists.
        checking = true;
        ShowStatus("Checking the class code ...", UIKit.Dim);

        CloudSync.CheckClass(code, (result, info) =>
        {
            if (!IsOpen)
                return;

            checking = false;

            if (result == CloudSync.Result.Ok)
            {
                Finish(name, code, info.name, info.open_walls);
            }
            else if (result == CloudSync.Result.UnknownCode)
            {
                index = 1;
                ShowStatus("This class code does not exist. Check it with your teacher.", UIKit.Ember);
            }
            else
            {
                // No internet right now: keep the code, the games are sent later.
                Finish(name, code, "");
            }
        });
    }

    void Finish(string name, string code, string className, int[] openWalls = null)
    {
        PlayerProfile.Set(name, code, className, openWalls);
        CloudSync.RetryPending();

        Action done = onDone;
        Close();
        if (done != null)
            done();
    }

    void ShowStatus(string text, Color color)
    {
        if (status == null)
            return;
        status.text = text;
        status.color = color;
    }

    void Refresh()
    {
        bool caretOn = (caretTime % 1f) < 0.55f;

        for (int i = 0; i < boxes.Length; i++)
        {
            bool selected = i == index;

            if (i <= 1)
            {
                frames[i].color = selected ? UIKit.Orange : UIKit.Violet;
                string shown = values[i];
                if (shown.Length == 0 && !selected)
                    texts[i].text = i == 0 ? "<color=#6f6690>e.g. Lena</color>" : "<color=#6f6690>e.g. 7K2QXP</color>";
                else
                    texts[i].text = shown + (selected && caretOn && !checking ? "|" : "");
            }
            else
            {
                boxes[i].color = selected ? UIKit.Orange : UIKit.Violet;
                texts[i].color = selected ? UIKit.Ink : UIKit.Cream;
                boxes[i].rectTransform.localScale = Vector3.one * (selected ? 1.04f : 1f);
            }
        }
    }

    public void Close()
    {
        if (Keyboard.current != null)
            Keyboard.current.onTextInput -= OnTextInput;
        InputCompat.TextInputActive = false;

        if (root != null)
        {
            Destroy(root);
            if (owner != null)
                owner.BlockInput();
        }

        root = null;
    }

    void OnDestroy()
    {
        if (Keyboard.current != null)
            Keyboard.current.onTextInput -= OnTextInput;
        InputCompat.TextInputActive = false;
    }
}
