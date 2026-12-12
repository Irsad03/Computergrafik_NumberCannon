using System;
using System.Collections.Generic;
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
///   Mouse / touch ..... click a field, a button or a key of the
///                       on-screen keyboard
///
/// On a touch screen (tablet) the on-screen keyboard is shown, on other
/// computers the real keyboard is used.
///
/// Without a class code the child can still play; the data then stays on
/// this computer.
/// </summary>
public class LoginPanel : MonoBehaviour
{
    const int MaxName = 20;
    const int MaxCode = 8;

    // the on-screen keyboard (German layout, as in Austrian schools)
    static readonly string[] KeyRows = { "1234567890", "QWERTZUIOP", "ASDFGHJKL-", "YXCVBNM" };
    const char KeyBackspace = '\b';
    const char KeyNext = '\n';

    static readonly Color KeyColor = new Color(0.20f, 0.15f, 0.32f, 1f);

    class Key
    {
        public RectTransform rect;
        public Image box;
        public char value;
    }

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
    readonly List<Key> keys = new List<Key>();
    Key flashKey;
    float flashTime;

    bool checking;
    int openFrame;           // the key press / click that opened the panel must not act in it
    float caretTime;
    bool caretOn;
    bool dirty;              // something changed: the texts are written again
    string statusText = "";
    Color statusColor;

    public bool IsOpen
    {
        get { return root != null; }
    }

    bool KeyboardOn
    {
        get { return Touchscreen.current != null; }
    }

    /// <summary>Opens the panel. message: shown in red, and the class code field is selected (e.g. the class was deleted).</summary>
    public void Open(TitleMenu title, Action done = null, string message = null)
    {
        owner = title;
        onDone = done;
        values[0] = PlayerProfile.Name;
        values[1] = PlayerProfile.ClassCode;
        checking = false;
        openFrame = Time.frameCount;
        index = values[0].Length == 0 ? 0 : (values[1].Length == 0 || message != null ? 1 : 2);
        statusText = CloudSync.IsConfigured ? "" : "Online class not set up yet - you can still play.";
        statusColor = UIKit.Dim;
        if (message != null)
        {
            statusText = message;
            statusColor = UIKit.Ember;
        }

        Build();

        InputCompat.TextInputActive = true;
        if (Keyboard.current != null)
        {
            Keyboard.current.onTextInput -= OnTextInput;
            Keyboard.current.onTextInput += OnTextInput;
        }
    }

    // ---------------------------------------------------------------- layout

    /// <summary>Builds the panel, with or without the on-screen keyboard.</summary>
    void Build()
    {
        if (root != null)
            Destroy(root);

        keys.Clear();
        flashKey = null;
        bool keyboard = KeyboardOn;

        Canvas canvas = UIKit.CreateCanvas("Login Canvas", 25, transform);
        root = canvas.gameObject;
        UIKit.Veil(root.transform, new Color(0.02f, 0.01f, 0.06f, 0.82f));

        Vector2 centre = new Vector2(0.5f, 0.5f);
        Vector2 size = keyboard ? new Vector2(1400f, 1040f) : new Vector2(1100f, 780f);
        Transform panel = UIKit.Box(root.transform, "Panel", centre, centre, Vector2.zero, size, UIKit.Night).transform;

        frames = new Image[4];
        boxes = new Image[4];
        texts = new Text[4];

        if (keyboard)
        {
            UIKit.Label(panel, "Title", "WHO IS PLAYING?", 50, UIKit.Orange, TextAnchor.MiddleCenter, centre, new Vector2(0f, 455f), new Vector2(1300f, 60f));

            AddField(panel, 0, "Your name", 365f);
            AddField(panel, 1, "Class code", 275f);
            status = UIKit.Label(panel, "Status", "", 26, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, 212f), new Vector2(1300f, 36f));

            // four rows of keys, then space and next
            for (int r = 0; r < KeyRows.Length; r++)
            {
                string row = KeyRows[r];
                float y = 135f - r * 80f;
                float shift = r == 3 ? -60f : 0f;
                for (int i = 0; i < row.Length; i++)
                    AddKey(panel, row[i], row[i].ToString(), new Vector2((i - (row.Length - 1) / 2f) * 110f + shift, y), new Vector2(100f, 70f));
            }
            AddKey(panel, KeyBackspace, "DELETE", new Vector2(435f, -105f), new Vector2(210f, 70f));
            AddKey(panel, ' ', "SPACE", new Vector2(-110f, -185f), new Vector2(650f, 70f));
            AddKey(panel, KeyNext, "NEXT", new Vector2(390f, -185f), new Vector2(280f, 70f));

            AddButton(panel, 2, "Let's go!", new Vector2(-290f, -300f), new Vector2(540f, 76f), 36);
            AddButton(panel, 3, "Play without a class", new Vector2(290f, -300f), new Vector2(540f, 76f), 28);
        }
        else
        {
            UIKit.Label(panel, "Title", "WHO IS PLAYING?", 58, UIKit.Orange, TextAnchor.MiddleCenter, centre, new Vector2(0f, 318f), new Vector2(1000f, 70f));
            UIKit.Label(panel, "Sub", "Type your name. Your teacher gives you the class code.", 28, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, 258f), new Vector2(1000f, 40f));

            AddField(panel, 0, "Your name", 150f);
            AddField(panel, 1, "Class code", 10f);
            status = UIKit.Label(panel, "Status", "", 26, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, -72f), new Vector2(1000f, 36f));

            AddButton(panel, 2, "Let's go!", new Vector2(0f, -160f), new Vector2(560f, 76f), 38);
            AddButton(panel, 3, "Play without a class", new Vector2(0f, -258f), new Vector2(560f, 60f), 28);

            UIKit.Label(panel, "Hint", "TYPE          UP / DOWN   FIELD          ENTER   NEXT", 22, UIKit.Dim, TextAnchor.MiddleCenter,
                centre, new Vector2(0f, -346f), new Vector2(1000f, 34f));
        }

        dirty = true;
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

    void AddKey(Transform panel, char value, string label, Vector2 position, Vector2 size)
    {
        Vector2 centre = new Vector2(0.5f, 0.5f);
        Image box = UIKit.Box(panel, "Key " + label, centre, centre, position, size, KeyColor);
        UIKit.Label(box.transform, "Label", label, label.Length > 1 ? 26 : 34, UIKit.Cream, TextAnchor.MiddleCenter, centre, Vector2.zero, size, false);
        keys.Add(new Key { rect = box.rectTransform, box = box, value = value });
    }

    // ---------------------------------------------------------------- typing

    /// <summary>A character from the real keyboard.</summary>
    void OnTextInput(char c)
    {
        if (!IsOpen || checking || char.IsControl(c) || Time.frameCount == openFrame)
            return;
        // A button is selected (e.g. the mouse is over it): typing goes back
        // into the fields, like the on-screen keys do.
        if (index > 1)
            SetIndex(values[0].Length == 0 ? 0 : 1);
        Type(c, false);
    }

    /// <summary>A key of the on-screen keyboard.</summary>
    void PressKey(char value)
    {
        if (value == KeyNext)
        {
            Submit();
            return;
        }

        if (index > 1)
            SetIndex(values[0].Length == 0 ? 0 : 1);

        if (value == KeyBackspace)
            Backspace();
        else
            Type(value, true);
    }

    void Type(char c, bool onScreen)
    {
        if (index == 0)
        {
            // The on-screen keys are capitals: "Lena", not "LENA".
            if (onScreen && char.IsLetter(c))
            {
                string v = values[0];
                bool wordStart = v.Length == 0 || v[v.Length - 1] == ' ' || v[v.Length - 1] == '-';
                c = wordStart ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c);
            }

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
        dirty = true;
    }

    void Backspace()
    {
        if (index <= 1 && values[index].Length > 0)
        {
            values[index] = values[index].Substring(0, values[index].Length - 1);
            caretTime = 0f;
            dirty = true;
        }
    }

    void Update()
    {
        if (!IsOpen)
            return;

        float dt = Time.unscaledDeltaTime;
        caretTime += dt;
        if (Time.frameCount == openFrame)
            return;

        Keyboard k = Keyboard.current;

        if (!checking && k != null)
        {
            if (k.backspaceKey.wasPressedThisFrame)
                Backspace();

            // Only the arrow keys here: W / S are letters of a name.
            if (k.upArrowKey.wasPressedThisFrame) Move(-1);
            if (k.downArrowKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame) Move(1);

            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)
                Submit();

            // Esc closes only when somebody was set before (changing the player).
            if (IsOpen && k.escapeKey.wasPressedThisFrame && PlayerProfile.HasName)
            {
                Close();
                return;
            }
        }

        // Mouse / touch
        bool pressed = InputCompat.PointerPressed();
        if (IsOpen && !checking && (pressed || InputCompat.PointerMovement() > 0.5f))
            HandlePointer(pressed);

        if (!IsOpen)
            return;

        // a pressed on-screen key lights up for a moment
        if (flashKey != null)
        {
            flashTime -= dt;
            if (flashTime <= 0f)
            {
                flashKey.box.color = KeyColor;
                flashKey = null;
            }
        }

        // The texts are only written when something changed (or the caret blinks).
        bool caret = (caretTime % 1f) < 0.55f;
        if (dirty || caret != caretOn)
        {
            caretOn = caret;
            Refresh();
        }
    }

    void HandlePointer(bool pressed)
    {
        if (pressed)
        {
            foreach (Key key in keys)
            {
                if (!UIKit.PointerOver(key.rect))
                    continue;

                if (flashKey != null)
                    flashKey.box.color = KeyColor;
                flashKey = key;
                flashTime = 0.12f;
                key.box.color = UIKit.Orange;
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play("menu_move", 0.4f);

                PressKey(key.value);
                return;
            }
        }

        for (int i = 0; i < boxes.Length; i++)
        {
            RectTransform r = (frames[i] != null ? frames[i] : boxes[i]).rectTransform;
            if (!UIKit.PointerOver(r))
                continue;

            if (pressed)
            {
                SetIndex(i);
                if (i >= 2) Submit();
            }
            else if (i >= 2)
            {
                SetIndex(i);   // hovering a button selects it
            }
            return;
        }
    }

    void SetIndex(int i)
    {
        if (index == i)
            return;
        index = i;
        caretTime = 0f;
        dirty = true;
    }

    void Move(int step)
    {
        SetIndex((index + step + 4) % 4);
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("menu_move", 0.5f);
    }

    // ---------------------------------------------------------------- done

    void Submit()
    {
        if (index == 0)
        {
            SetIndex(1);
            return;
        }

        string name = values[0].Trim();
        if (name.Length == 0)
        {
            SetIndex(0);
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
            dirty = true;

            if (result == CloudSync.Result.Ok)
            {
                Finish(name, code, info.name, info.open_walls);
            }
            else if (result == CloudSync.Result.UnknownCode)
            {
                SetIndex(1);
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
        statusText = text;
        statusColor = color;
        dirty = true;
    }

    void Refresh()
    {
        dirty = false;

        status.text = statusText;
        status.color = statusColor;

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
        keys.Clear();
        flashKey = null;
    }

    void OnDestroy()
    {
        if (Keyboard.current != null)
            Keyboard.current.onTextInput -= OnTextInput;
        InputCompat.TextInputActive = false;
    }
}
