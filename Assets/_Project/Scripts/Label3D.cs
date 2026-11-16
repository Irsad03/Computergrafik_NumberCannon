using UnityEngine;

/// <summary>
/// Text that lives in the 3D world: the task on a brick plaque, the number on
/// the cannonball, the big fact that pops up after a hit.
///
/// It sits next to a TextMesh and does three small jobs:
///   - gives it the game font and a material that respects depth, so a label
///     on the back of a plaque is really hidden until the plaque flips,
///   - optionally lets the text glow (values above 1 bloom),
///   - shrinks long texts ("12 × 12 = 144") so they still fit their plaque.
/// </summary>
[RequireComponent(typeof(TextMesh))]
public class Label3D : MonoBehaviour
{
    [Tooltip("1 = normal. Above 1 the text is bright enough to glow.")]
    public float glow = 1f;

    [Tooltip("Widest the text may get, in units. 0 = no limit.")]
    public float maxWidth = 0f;

    TextMesh textMesh;
    Vector3 baseScale;
    bool ready;

    void Awake()
    {
        Apply();
    }

    /// <summary>Applies font and material. Safe to call more than once.</summary>
    public void Apply()
    {
        textMesh = GetComponent<TextMesh>();
        if (!ready)
        {
            baseScale = transform.localScale;
            ready = true;
        }

        textMesh.font = UIKit.Font;
        textMesh.fontStyle = UIKit.Style;

        MeshRenderer renderer = GetComponent<MeshRenderer>();
        renderer.sharedMaterial = UIKit.WorldTextMaterial(glow);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        Fit();
    }

    public string Text
    {
        get { return textMesh != null ? textMesh.text : ""; }
        set
        {
            if (textMesh == null)
                Apply();

            textMesh.text = value;
            Fit();
        }
    }

    public Color Color
    {
        get { return textMesh.color; }
        set { textMesh.color = value; }
    }

    public void SetGlow(float value)
    {
        glow = value;
        GetComponent<MeshRenderer>().sharedMaterial = UIKit.WorldTextMaterial(glow);
    }

    /// <summary>Scales the label down when the text is wider than maxWidth.</summary>
    void Fit()
    {
        if (maxWidth <= 0f || textMesh == null || textMesh.font == null)
            return;

        transform.localScale = baseScale;

        Font font = textMesh.font;
        font.RequestCharactersInTexture(textMesh.text, textMesh.fontSize, textMesh.fontStyle);

        float advance = 0f;
        foreach (char c in textMesh.text)
            if (font.GetCharacterInfo(c, out CharacterInfo info, textMesh.fontSize, textMesh.fontStyle))
                advance += info.advance;

        float width = advance * textMesh.characterSize * 0.1f * Mathf.Abs(transform.lossyScale.x);
        if (width > maxWidth)
            transform.localScale = baseScale * (maxWidth / width);
    }
}
