using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A list of menu entries that works with the keyboard AND the mouse.
///
///   Up / Down ....... move the selection
///   Left / Right .... change a value (volume, wall number ...)
///   Enter / Space ... choose the selected entry
///   Mouse ........... hover selects, click chooses
///
/// Used by the settings, the world map, the pause menu and the results
/// screen. It is a plain class (not a MonoBehaviour): the screen that owns it
/// calls Update() once per frame.
/// </summary>
public class MenuList
{
    public class Item
    {
        public RectTransform rect;
        public Image background;
        public Text label;
        public bool enabled = true;
        public Action onSubmit;
        public Action<int> onAdjust;   // -1 = left, +1 = right
    }

    public readonly List<Item> items = new List<Item>();
    public int index;

    public Color normalColor = new Color(0.20f, 0.15f, 0.32f, 0.95f);
    public Color selectedColor = UIKit.Orange;
    public Color disabledColor = new Color(0.14f, 0.12f, 0.20f, 0.8f);
    public Color textColor = UIKit.Cream;
    public Color selectedTextColor = UIKit.Ink;
    public Color disabledTextColor = new Color(0.45f, 0.42f, 0.55f);

    int ignoreFrame = -1;

    /// <summary>Adds an entry. The position is relative to the middle of the parent.</summary>
    public Item Add(Transform parent, string text, Vector2 position, Vector2 size, Action onSubmit, int fontSize = 40)
    {
        Image box = UIKit.Box(parent, "Item " + items.Count, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            position, size, normalColor);

        Text label = UIKit.Label(box.transform, "Label", text, fontSize, textColor, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(30f, 0f), false);

        Item item = new Item
        {
            rect = box.rectTransform,
            background = box,
            label = label,
            onSubmit = onSubmit
        };

        items.Add(item);
        return item;
    }

    /// <summary>
    /// Call this when the menu appears. The key press that opened the menu
    /// must not immediately choose its first entry.
    /// </summary>
    public void Open(int startIndex = 0)
    {
        index = Mathf.Clamp(startIndex, 0, Mathf.Max(0, items.Count - 1));
        if (items.Count > 0 && !items[index].enabled)
            Move(1);

        ignoreFrame = Time.frameCount;
        Refresh();
    }

    public void Update()
    {
        if (items.Count == 0 || Time.frameCount == ignoreFrame)
            return;

        if (InputCompat.UpPressed()) Move(-1);
        if (InputCompat.DownPressed()) Move(1);

        Item current = items[index];

        if (current.onAdjust != null)
        {
            if (InputCompat.LeftPressed()) { current.onAdjust(-1); Tick(); }
            if (InputCompat.RightPressed()) { current.onAdjust(1); Tick(); }
        }

        // Mouse: hovering selects, clicking chooses.
        bool clicked = InputCompat.PointerPressed();
        if (clicked || InputCompat.PointerMovement() > 0.5f)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (!items[i].enabled || !UIKit.PointerOver(items[i].rect))
                    continue;

                if (index != i)
                {
                    index = i;
                    Tick();
                }

                if (clicked)
                {
                    Submit();
                    Refresh();
                    return;
                }
            }
        }

        if (InputCompat.SubmitPressed())
            Submit();

        Refresh();
    }

    /// <summary>Chooses the selected entry, as if Enter was pressed (used by the demo mode).</summary>
    public void SubmitCurrent()
    {
        Submit();
        Refresh();
    }

    /// <summary>Removes all entries from the screen.</summary>
    public void Clear()
    {
        foreach (Item item in items)
            if (item.rect != null)
                UnityEngine.Object.Destroy(item.rect.gameObject);

        items.Clear();
        index = 0;
    }

    void Submit()
    {
        Item item = items[index];
        if (!item.enabled)
            return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("menu_select", 0.7f);

        if (item.onSubmit != null)
            item.onSubmit();
        else if (item.onAdjust != null)
            item.onAdjust(1);
    }

    void Move(int direction)
    {
        // Step over entries that are switched off.
        for (int step = 0; step < items.Count; step++)
        {
            index = (index + direction + items.Count) % items.Count;
            if (items[index].enabled)
                break;
        }

        Tick();
    }

    void Tick()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("menu_move", 0.5f);
    }

    /// <summary>Colours every entry: selected, normal or disabled.</summary>
    public void Refresh()
    {
        for (int i = 0; i < items.Count; i++)
        {
            Item item = items[i];
            if (item.rect == null)
                continue;

            bool selected = i == index && item.enabled;

            item.background.color = !item.enabled ? disabledColor : (selected ? selectedColor : normalColor);
            item.label.color = !item.enabled ? disabledTextColor : (selected ? selectedTextColor : textColor);
            item.rect.localScale = Vector3.one * (selected ? 1.04f : 1f);
        }
    }
}
