using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The world map: one fortress per math world - the five times-table worlds
/// and, after a small gap, the three plus / minus worlds.
///
///   Up / Down ...... choose a world
///   Left / Right ... choose one of its five walls
///   Enter .......... play
///   Esc ............ back to the title
///
/// In a class the teacher opens and locks every wall in the dashboard; only
/// open walls can be chosen. Without a class a world opens when the one
/// before it has 10 of its 15 stars - children move forward by mastery,
/// not by minutes.
/// </summary>
public class WorldMapPanel : MonoBehaviour
{
    GameObject root;
    MenuList menu;
    TitleMenu owner;
    int[] wall;
    Text[] wallTexts;
    Text[] subTexts;
    Text[] starTexts;
    Image[][] wallStars;

    public bool IsOpen
    {
        get { return root != null; }
    }

    public MenuList Menu
    {
        get { return menu; }
    }

    public void Open(TitleMenu title)
    {
        owner = title;

        Canvas canvas = UIKit.CreateCanvas("World Map Canvas", 20, transform);
        root = canvas.gameObject;
        UIKit.Veil(root.transform, new Color(0.02f, 0.01f, 0.06f, 0.78f));

        Vector2 centre = new Vector2(0.5f, 0.5f);
        Transform panel = UIKit.Box(root.transform, "Panel", centre, centre, Vector2.zero, new Vector2(1500f, 1000f), UIKit.Night).transform;

        UIKit.Label(panel, "Title", "CHOOSE YOUR FORTRESS", 58, UIKit.Orange, TextAnchor.MiddleCenter, centre, new Vector2(0f, 440f), new Vector2(1400f, 70f));

        int count = GameSession.WorldCount;

        // The rows share the space between title and hint. Where a new path
        // starts (Plus Palisade) there is a small gap.
        const float top = 345f, bottom = -351f, pathGap = 24f;
        int gaps = 0;
        for (int w = 1; w < count; w++)
            if (MathWorld.All[w].openFromStart) gaps++;
        float rowStep = count > 1 ? Mathf.Min(118f, (top - bottom - gaps * pathGap) / (count - 1)) : 0f;
        float rowHeight = Mathf.Min(104f, rowStep - 8f);
        float rowY = top;
        wall = new int[count];
        wallTexts = new Text[count];
        subTexts = new Text[count];
        starTexts = new Text[count];
        wallStars = new Image[count][];
        menu = new MenuList();
        menu.selectedColor = UIKit.Cream;   // orange stars must stay visible on the selected row

        for (int w = 0; w < count; w++)
        {
            int world = w;   // a copy for the lambdas below
            MathWorld info = MathWorld.All[w];
            bool unlocked = GameSession.IsUnlocked(w);
            wall[w] = GameSession.NextOpenLevel(w);

            if (w > 0)
                rowY -= rowStep + (info.openFromStart ? pathGap : 0f);

            MenuList.Item item = menu.Add(panel, "", new Vector2(0f, rowY), new Vector2(1380f, rowHeight),
                () => owner.StartLevel(world, wall[world]), 36);

            item.enabled = unlocked;
            item.onAdjust = step =>
            {
                // step over walls the teacher locked
                for (int tries = 0; tries < GameSession.LevelsPerWorld; tries++)
                {
                    wall[world] = (wall[world] + step + GameSession.LevelsPerWorld) % GameSession.LevelsPerWorld;
                    if (GameSession.IsWallOpen(world, wall[world]))
                        break;
                }
                RefreshRow(world);
            };

            // left: number, name and what is practised
            item.label.alignment = TextAnchor.MiddleLeft;
            item.label.rectTransform.anchoredPosition = new Vector2(40f, 14f);
            item.label.text = (w + 1) + "    " + info.name.ToUpper();

            // in a class: how many walls of this world the teacher opened
            int openWalls = 0;
            for (int l = 0; l < GameSession.LevelsPerWorld; l++)
                if (GameSession.IsWallOpen(w, l)) openWalls++;
            string sub = unlocked
                ? (GameSession.TeacherControlled && openWalls < GameSession.LevelsPerWorld
                    ? info.subtitle + "      " + openWalls + " of " + GameSession.LevelsPerWorld + " walls open"
                    : info.subtitle)
                : GameSession.TeacherControlled
                    ? "Locked    your teacher opens this world"
                    : "Locked    earn " + GameSession.StarsToUnlock + " stars in " + MathWorld.All[w - 1].name;

            subTexts[w] = UIKit.Label(item.rect, "Subtitle", sub, 22, UIKit.Dim, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(118f, -26f), new Vector2(800f, 30f), false);

            // right: stars of the world, and the chosen wall with its stars
            UIKit.Icon(item.rect, "Star", UIKit.StarSprite, new Vector2(1f, 0.5f), new Vector2(-560f, 0f), 44f, UIKit.Orange);
            starTexts[w] = UIKit.Label(item.rect, "Stars", GameSession.WorldStars(w) + " / 15", 30, UIKit.Cream, TextAnchor.MiddleLeft,
                new Vector2(1f, 0.5f), new Vector2(-530f, 0f), new Vector2(160f, 40f), false);

            wallTexts[w] = UIKit.Label(item.rect, "Wall", "", 28, UIKit.Cream, TextAnchor.MiddleCenter,
                new Vector2(1f, 0.5f), new Vector2(-250f, 0f), new Vector2(260f, 40f), false);

            wallStars[w] = new Image[3];
            for (int s = 0; s < 3; s++)
                wallStars[w][s] = UIKit.Icon(item.rect, "Wall Star " + s, UIKit.StarSprite, new Vector2(1f, 0.5f),
                    new Vector2(-96f + s * 30f, 0f), 28f, Color.white);

            RefreshRow(w);
        }

        UIKit.Label(panel, "Hint", "UP / DOWN   WORLD          LEFT / RIGHT   WALL          ENTER   PLAY          ESC   BACK",
            22, UIKit.Dim, TextAnchor.MiddleCenter, centre, new Vector2(0f, -455f), new Vector2(1400f, 34f));

        // Start on the world that was played last, if it is open.
        int start = Mathf.Clamp(GameSession.World, 0, count - 1);
        menu.Open(GameSession.IsUnlocked(start) ? start : 0);
    }

    void RefreshRow(int w)
    {
        bool unlocked = GameSession.IsUnlocked(w);
        int open = 0;
        for (int l = 0; l < GameSession.LevelsPerWorld; l++)
            if (GameSession.IsWallOpen(w, l)) open++;
        string arrows = open > 1 ? "<  " : "";
        wallTexts[w].text = unlocked ? arrows + "WALL " + (wall[w] + 1) + " / " + GameSession.LevelsPerWorld + (open > 1 ? "  >" : "") : "";

        int earned = GameSession.GetStars(w, wall[w]);
        for (int s = 0; s < 3; s++)
        {
            wallStars[w][s].enabled = unlocked;
            wallStars[w][s].color = s < earned ? UIKit.Ember : new Color(0.45f, 0.40f, 0.58f);
        }
    }

    public void Close()
    {
        if (root != null)
        {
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

        // The small texts follow the colour of their row.
        if (menu == null)
            return;

        for (int w = 0; w < subTexts.Length; w++)
        {
            bool selected = w == menu.index && menu.items[w].enabled;
            subTexts[w].color = selected ? new Color(0.33f, 0.27f, 0.42f) : UIKit.Dim;
            starTexts[w].color = selected ? UIKit.Ink : UIKit.Cream;
            wallTexts[w].color = selected ? UIKit.Ink : UIKit.Cream;
        }
    }
}
