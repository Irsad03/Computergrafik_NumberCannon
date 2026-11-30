using UnityEngine;

/// <summary>The four power-ups of Number Cannon.</summary>
public enum PowerUpType
{
    ScatterShot,   // three balls with the same number, fired as a fan
    SlowRebound,   // the ball flies slower, so it is easier to catch
    AimLine,       // the full dotted trajectory is shown
    HotShot        // a glowing ball that flies through the bricks it solves
}

/// <summary>
/// A glowing crate that drops out of a brick after three correct first
/// shots in a row. The cannon has to catch it - every reward is tied to the
/// math, never to speed.
///
/// The crate is a Blender model (Crate.fbx, BlenderSource/scripts/build_juice.py)
/// with three clips: "Spawn" (pops out of the brick), "Hover" (bobs and rattles
/// its lid while it falls, loops) and "Open" (caught: the lid flies off, light
/// rays and sparks burst out, the crate vanishes).
///
/// It has no collider: it simply checks every frame whether it has reached
/// the cannon.
/// </summary>
public class PowerUp : MonoBehaviour
{
    public PowerUpType type;

    [Tooltip("How fast the crate falls, in units per second.")]
    public float fallSpeed = 2.4f;

    [Header("Parts of the model")]
    public Label3D label;
    public Renderer glowRenderer;
    public int glowSlot;
    public Animation modelAnimation;

    float spin;
    Vector3 startRotation;
    bool opened;
    float openAge;
    float openLength;
    Vector3 offsetToCannon;
    Vector3 labelStart;
    Vector3 labelScale;

    public static string Title(PowerUpType t)
    {
        switch (t)
        {
            case PowerUpType.ScatterShot: return "SCATTER SHOT";
            case PowerUpType.SlowRebound: return "SLOW REBOUND";
            case PowerUpType.AimLine: return "AIM LINE";
            default: return "HOT SHOT";
        }
    }

    public static string Short(PowerUpType t)
    {
        switch (t)
        {
            case PowerUpType.ScatterShot: return "×3";
            case PowerUpType.SlowRebound: return "SLOW";
            case PowerUpType.AimLine: return "AIM";
            default: return "HOT";
        }
    }

    public static Color Tint(PowerUpType t)
    {
        switch (t)
        {
            case PowerUpType.ScatterShot: return new Color(1f, 0.62f, 0.12f);
            case PowerUpType.SlowRebound: return new Color(0.35f, 0.65f, 1f);
            case PowerUpType.AimLine: return new Color(0.45f, 0.95f, 0.55f);
            default: return new Color(1f, 0.28f, 0.10f);
        }
    }

    public static string VoiceId(PowerUpType t)
    {
        switch (t)
        {
            case PowerUpType.ScatterShot: return "voice_powerup_scatter";
            case PowerUpType.SlowRebound: return "voice_powerup_slow";
            case PowerUpType.AimLine: return "voice_powerup_aim";
            default: return "voice_powerup_hot";
        }
    }

    public void Setup(PowerUpType powerUp)
    {
        type = powerUp;
        startRotation = transform.localEulerAngles;

        if (label != null)
        {
            label.Text = Short(type);
            label.Color = Color.white;
        }

        // Colour the glowing emblem of the crate.
        if (glowRenderer != null)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            glowRenderer.GetPropertyBlock(block, glowSlot);
            block.SetColor("_BaseColor", Tint(type));
            block.SetColor("_EmissionColor", Tint(type) * 3f);
            glowRenderer.SetPropertyBlock(block, glowSlot);
        }

        PlayClip("Spawn");      // "Hover" follows in Update
        Juice.Shake(0.15f, 0.2f);
    }

    bool PlayClip(string clipName)
    {
        if (modelAnimation == null || modelAnimation.GetClip(clipName) == null)
            return false;

        modelAnimation.Stop();
        modelAnimation.Play(clipName);
        return true;
    }

    void Update()
    {
        if (opened)
        {
            UpdateOpen();
            return;
        }

        // After the spawn pop: the hover loop.
        if (modelAnimation != null && !modelAnimation.isPlaying)
            PlayClip("Hover");

        transform.position += Vector3.down * fallSpeed * Time.deltaTime;

        // A gentle rocking motion, so it reads as "something to catch".
        spin += Time.deltaTime;
        transform.localEulerAngles = startRotation + new Vector3(0f, 0f, Mathf.Sin(spin * 3f) * 16f);

        GameManager game = GameManager.Instance;
        if (game == null || game.cannon == null)
            return;

        // Reached the cannon?
        Vector3 cannon = game.cannon.transform.position;
        Vector3 p = transform.position;

        if (Mathf.Abs(p.x - cannon.x) < 1.3f && p.y < cannon.y + 1.0f && p.y > cannon.y - 0.5f)
        {
            game.CollectPowerUp(this);
            Open(cannon);
            return;
        }

        if (p.y < PlayArea.KillY)
            Destroy(gameObject);
    }

    /// <summary>Caught: the Blender clip "Open" plays, then the crate is removed.</summary>
    void Open(Vector3 cannon)
    {
        if (!PlayClip("Open"))
        {
            Destroy(gameObject);
            return;
        }

        opened = true;
        openLength = modelAnimation.GetClip("Open").length;

        Juice.Freeze(0.12f);
        Juice.Shake(0.45f, 0.4f);
        Color tint = Tint(type);
        Juice.Flash(new Color(tint.r, tint.g, tint.b, 0.4f), 0.35f);
        offsetToCannon = transform.position - cannon;

        if (label != null)
        {
            labelStart = label.transform.localPosition;
            labelScale = label.transform.localScale;
        }

        Destroy(gameObject, openLength + 0.05f);
    }

    void UpdateOpen()
    {
        openAge += Time.deltaTime;

        // Stay on the cannon while it moves.
        GameManager game = GameManager.Instance;
        if (game != null && game.cannon != null)
            transform.position = game.cannon.transform.position + offsetToCannon;

        // The label rises out of the crate, grows a little and shrinks away.
        if (label != null)
        {
            float t = Mathf.Clamp01(openAge / Mathf.Max(0.01f, openLength));
            float size = t < 0.6f ? 1f + 1.6f * Mathf.Sin(t / 0.6f * Mathf.PI * 0.5f) : 2.6f * (1f - (t - 0.6f) / 0.4f);
            label.transform.localPosition = labelStart + Vector3.up * (2.6f * Mathf.Sqrt(t));
            label.transform.localScale = labelScale * Mathf.Max(0f, size);
        }
    }
}
