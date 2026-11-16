using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A small toolbox that builds the user interface from code: canvases, text,
/// rounded boxes, stars and dots. All screens (HUD, results, menus) use it,
/// so they share the same look: cream plaques with dark ink, like the task
/// plaques on the bricks.
///
/// The font is "Arial Rounded MT Bold", the same one that is used on the
/// brick plaques in Blender. If a computer does not have it, Unity's built-in
/// font is used instead - the game still works, it only looks a bit plainer.
/// </summary>
public static class UIKit
{
    // ---------------------------------------------------------------- colours
    public static readonly Color Cream = new Color(0.96f, 0.89f, 0.72f);
    public static readonly Color Ink = new Color(0.07f, 0.07f, 0.12f);
    public static readonly Color Orange = new Color(1f, 0.58f, 0.14f);
    public static readonly Color Ember = new Color(1f, 0.36f, 0.08f);
    public static readonly Color Night = new Color(0.075f, 0.055f, 0.17f, 0.94f);
    public static readonly Color Violet = new Color(0.30f, 0.22f, 0.44f);
    public static readonly Color Blue = new Color(0.42f, 0.66f, 1f);
    public static readonly Color Green = new Color(0.42f, 0.86f, 0.56f);
    public static readonly Color Dim = new Color(0.62f, 0.58f, 0.74f);

    // ---------------------------------------------------------------- font
    static Font font;
    static bool roundedFont;

    public static Font Font
    {
        get
        {
            if (font == null)
                LoadFont();
            return font;
        }
    }

    /// <summary>The rounded font is already bold; the fallback needs FontStyle.Bold.</summary>
    public static FontStyle Style
    {
        get
        {
            if (font == null)
                LoadFont();
            return roundedFont ? FontStyle.Normal : FontStyle.Bold;
        }
    }

    static void LoadFont()
    {
        string[] wanted = { "Arial Rounded MT Bold", "Arial Rounded MT" };
        HashSet<string> installed = new HashSet<string>(Font.GetOSInstalledFontNames());

        foreach (string name in wanted)
        {
            if (!installed.Contains(name))
                continue;

            font = Font.CreateDynamicFontFromOSFont(name, 48);
            roundedFont = true;
            return;
        }

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        roundedFont = false;
    }

    // ---------------------------------------------------------------- 3D text material
    static readonly Dictionary<int, Material> worldTextMaterials = new Dictionary<int, Material>();

    /// <summary>
    /// Material for text that lives in the 3D world (brick plaques, the number
    /// on the ball). "glow" above 1 makes it bright enough to bloom.
    /// </summary>
    public static Material WorldTextMaterial(float glow)
    {
        int key = Mathf.RoundToInt(glow * 100f);
        if (worldTextMaterials.TryGetValue(key, out Material mat) && mat != null)
            return mat;

        Material template = Resources.Load<Material>("Materials/M_Text3D");
        mat = template != null ? new Material(template) : new Material(Font.material);
        mat.name = "Text3D glow " + glow;
        mat.mainTexture = Font.material.mainTexture;
        if (mat.HasProperty("_Glow"))
            mat.SetFloat("_Glow", glow);

        worldTextMaterials[key] = mat;
        return mat;
    }

    /// <summary>Creates a piece of 3D text. "height" is roughly the height of a capital letter in units.</summary>
    public static Label3D WorldText(Transform parent, string name, string text, float height, Color color, float glow = 1f)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 80;
        tm.characterSize = height / 5.6f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;

        Label3D label = go.AddComponent<Label3D>();
        label.glow = glow;
        label.Apply();
        return label;
    }

    // ---------------------------------------------------------------- canvas
    public static Canvas CreateCanvas(string name, int sortingOrder, Transform parent = null)
    {
        GameObject go = new GameObject(name);
        if (parent != null)
            go.transform.SetParent(parent, false);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        // The UI is designed for 1920 x 1080 and scales with the window.
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        return canvas;
    }

    public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    /// <summary>A rounded, coloured box.</summary>
    public static Image Box(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = Rect(parent, name, anchor, pivot, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = RoundedSprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>A dark veil over the whole screen (behind panels).</summary>
    public static Image Veil(Transform parent, Color color)
    {
        GameObject go = new GameObject("Veil");
        go.transform.SetParent(parent, false);

        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static Image Icon(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, float size, Color color)
    {
        RectTransform rect = Rect(parent, name, anchor, new Vector2(0.5f, 0.5f), position, new Vector2(size, size));
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static Text Label(Transform parent, string name, string content, int fontSize, Color color,
        TextAnchor alignment, Vector2 anchor, Vector2 position, Vector2 size, bool shadow = true)
    {
        RectTransform rect = Rect(parent, name, anchor, PivotFor(alignment), position, size);

        Text text = rect.gameObject.AddComponent<Text>();
        text.font = Font;
        text.fontStyle = Style;
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        if (shadow)
        {
            Shadow s = rect.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.55f);
            s.effectDistance = new Vector2(2f, -3f);
        }

        return text;
    }

    static Vector2 PivotFor(TextAnchor a)
    {
        float x = 0.5f;
        float y = 0.5f;

        if (a == TextAnchor.UpperLeft || a == TextAnchor.MiddleLeft || a == TextAnchor.LowerLeft) x = 0f;
        if (a == TextAnchor.UpperRight || a == TextAnchor.MiddleRight || a == TextAnchor.LowerRight) x = 1f;
        if (a == TextAnchor.UpperLeft || a == TextAnchor.UpperCenter || a == TextAnchor.UpperRight) y = 1f;
        if (a == TextAnchor.LowerLeft || a == TextAnchor.LowerCenter || a == TextAnchor.LowerRight) y = 0f;

        return new Vector2(x, y);
    }

    /// <summary>True when the mouse / finger is over this UI rectangle.</summary>
    public static bool PointerOver(RectTransform rect)
    {
        if (rect == null || !rect.gameObject.activeInHierarchy)
            return false;

        if (!InputCompat.TryGetPointer(out Vector2 point))
            return false;

        return RectTransformUtility.RectangleContainsScreenPoint(rect, point, null);
    }

    // ---------------------------------------------------------------- sprites (drawn by code)
    static Sprite roundedSprite;
    static Sprite circleSprite;
    static Sprite starSprite;

    public static Sprite RoundedSprite
    {
        get
        {
            if (roundedSprite == null)
            {
                const int size = 64;
                const float radius = 20f;
                Texture2D tex = NewTexture(size);

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        // distance to the rounded rectangle, for a soft edge
                        float dx = Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius), 0f);
                        float dy = Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius), 0f);
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - d + 0.5f)));
                    }
                }

                tex.Apply();
                roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(radius + 2, radius + 2, radius + 2, radius + 2));
            }

            return roundedSprite;
        }
    }

    public static Sprite CircleSprite
    {
        get
        {
            if (circleSprite == null)
            {
                const int size = 96;
                Texture2D tex = NewTexture(size);
                float r = size * 0.5f - 1f;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
                    }
                }

                tex.Apply();
                circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            }

            return circleSprite;
        }
    }

    public static Sprite StarSprite
    {
        get
        {
            if (starSprite == null)
            {
                const int size = 128;
                Texture2D tex = NewTexture(size);

                // the ten corners of a five-pointed star
                Vector2[] pts = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                    float radius = (i % 2 == 0) ? 0.48f : 0.21f;
                    pts[i] = new Vector2(0.5f + Mathf.Cos(angle) * radius, 0.47f + Mathf.Sin(angle) * radius);
                }

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        // 3 x 3 samples per pixel give a smooth edge
                        int inside = 0;
                        for (int sy = 0; sy < 3; sy++)
                            for (int sx = 0; sx < 3; sx++)
                                if (InPolygon(pts, new Vector2((x + (sx + 0.5f) / 3f) / size, (y + (sy + 0.5f) / 3f) / size)))
                                    inside++;

                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, inside / 9f));
                    }
                }

                tex.Apply();
                starSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            }

            return starSprite;
        }
    }

    static Texture2D NewTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }

    static bool InPolygon(Vector2[] poly, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if ((poly[i].y > p.y) != (poly[j].y > p.y)
                && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        }
        return inside;
    }
}
