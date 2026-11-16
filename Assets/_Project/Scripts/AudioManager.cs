using UnityEngine;

/// <summary>
/// Plays the small sound effects of the game.
///
/// All sounds are played through one AudioSource on this object, using
/// "PlayOneShot". That means several sounds can overlap without cutting each
/// other off - perfect for quick arcade effects.
///
/// Students: drop your own .wav / .mp3 files into Assets/_Project/Audio, then
/// drag them into the slots on this component in the Inspector.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("Sound clips")]
    public AudioClip paddleHit;
    public AudioClip brickBreak;
    public AudioClip wallHit;
    public AudioClip lifeLost;

    AudioSource source;

    void Awake()
    {
        Instance = this;

        source = GetComponent<AudioSource>();
        if (source == null)
            source = gameObject.AddComponent<AudioSource>();

        // 2D sound: no distance falloff, it is always equally loud.
        source.spatialBlend = 0f;
        source.playOnAwake = false;
    }

    public void PlayPaddleHit() { Play(paddleHit, 0.55f); }
    public void PlayBrickBreak() { Play(brickBreak, 0.5f); }
    public void PlayWallHit() { Play(wallHit, 0.25f); }
    public void PlayLifeLost() { Play(lifeLost, 0.6f); }

    void Play(AudioClip clip, float volume)
    {
        if (clip == null || source == null)
            return;

        source.PlayOneShot(clip, volume);
    }
}
