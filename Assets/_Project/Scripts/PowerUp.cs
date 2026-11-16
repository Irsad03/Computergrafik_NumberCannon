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
/// The crate is a Blender model (Crate.fbx). It has no collider: it simply
/// checks every frame whether it has reached the cannon.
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

    float spin;
    Vector3 startRotation;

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
    }

    void Update()
    {
        transform.position += Vector3.down * fallSpeed * Time.deltaTime;

        // A gentle rocking motion, so it reads as "something to catch".
        spin += Time.deltaTime;
        transform.localEulerAngles = startRotation + new Vector3(0f, 0f, Mathf.Sin(spin * 3f) * 9f);

        GameManager game = GameManager.Instance;
        if (game == null || game.cannon == null)
            return;

        // Reached the cannon?
        Vector3 cannon = game.cannon.transform.position;
        Vector3 p = transform.position;

        if (Mathf.Abs(p.x - cannon.x) < 1.3f && p.y < cannon.y + 1.0f && p.y > cannon.y - 0.5f)
        {
            game.CollectPowerUp(this);
            Destroy(gameObject);
            return;
        }

        if (p.y < PlayArea.KillY)
            Destroy(gameObject);
    }
}
