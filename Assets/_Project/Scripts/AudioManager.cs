using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Plays the sounds, the voice lines and the music of the game.
///
/// Sounds are found BY FILE NAME, so nothing has to be wired up in the
/// Inspector. To replace a sound, save your file (wav, mp3 or ogg) as
///
///     Assets/_Project/Resources/Audio/cannon_fire.mp3
///
/// The game looks there first. If there is no such file it falls back to the
/// simple placeholder in Resources/Audio/Placeholder. A sound that exists in
/// neither folder is simply silent - nothing breaks.
///
/// The full list of names is in Docs/AUDIO_ELEVENLABS.md.
///
/// Use it from any script:
///     AudioManager.Instance.Play("brick_burst");
///     AudioManager.Instance.PlayVoice("voice_level_complete");
///
/// Mute mode: the M key (anywhere) or Settings > Sound switches all sound off
/// and on. It is remembered (GameSession.Muted); while it is on, a small
/// "SOUND OFF" badge stays in the top right corner.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Tooltip("How many short sounds may overlap.")]
    public int voices = 8;

    readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
    AudioSource[] sfxSources;
    AudioSource voiceSource;
    AudioSource musicSource;
    int next;

    Text badge;            // "SOUND OFF  (M)" while muted
    Text toast;            // big "SOUND ON / OFF" right after pressing M
    float toastAge = 99f;

    void Awake()
    {
        Instance = this;

        // Several sources, so every sound can have its own pitch and they do
        // not cut each other off.
        sfxSources = new AudioSource[Mathf.Max(1, voices)];
        for (int i = 0; i < sfxSources.Length; i++)
            sfxSources[i] = NewSource();

        voiceSource = NewSource();
        musicSource = NewSource();
        musicSource.loop = true;

        GameSession.ApplyAudio();
        BuildMuteUI();
        RefreshMute();
        RefreshMusic();
    }

    /// <summary>Settings > Music: the music keeps playing silently, so switching it on again needs no restart.</summary>
    public void RefreshMusic()
    {
        if (musicSource != null)
            musicSource.mute = !GameSession.MusicOn;
    }

    // ---------------------------------------------------------------- mute mode

    /// <summary>Switches the mute mode and shows it on screen.</summary>
    public void ToggleMute()
    {
        GameSession.Muted = !GameSession.Muted;
        RefreshMute();

        toast.text = GameSession.Muted ? "SOUND OFF" : "SOUND ON";
        toastAge = 0f;
    }

    /// <summary>Updates the badge (also called by the settings).</summary>
    public void RefreshMute()
    {
        GameSession.ApplyAudio();
        if (badge != null)
            badge.gameObject.SetActive(GameSession.Muted);
    }

    void BuildMuteUI()
    {
        Canvas canvas = UIKit.CreateCanvas("Mute Canvas", 45, transform);
        badge = UIKit.Label(canvas.transform, "Mute Badge", "SOUND OFF  (M)", 24, UIKit.Orange, TextAnchor.UpperRight,
            new Vector2(1f, 1f), new Vector2(-48f, -118f), new Vector2(360f, 34f));
        toast = UIKit.Label(canvas.transform, "Mute Toast", "", 90, UIKit.Cream, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1200f, 120f));
        toast.gameObject.SetActive(false);
    }

    void Update()
    {
        if (InputCompat.MutePressed())
            ToggleMute();

        // the toast pops up big, stays a moment and fades
        if (toast != null)
        {
            toastAge += Time.unscaledDeltaTime;
            bool visible = toastAge < 1.1f;
            if (toast.gameObject.activeSelf != visible)
                toast.gameObject.SetActive(visible);

            if (visible)
            {
                float pop = toastAge < 0.12f ? Mathf.Lerp(1.6f, 1f, toastAge / 0.12f) : 1f;
                toast.rectTransform.localScale = Vector3.one * pop;
                Color c = toast.color;
                c.a = toastAge < 0.7f ? 1f : 1f - (toastAge - 0.7f) / 0.4f;
                toast.color = c;
            }
        }
    }

    AudioSource NewSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;   // 2D: equally loud everywhere
        return source;
    }

    /// <summary>Looks for a clip: first your own file, then the placeholder.</summary>
    AudioClip Find(string id)
    {
        if (cache.TryGetValue(id, out AudioClip clip))
            return clip;

        clip = Resources.Load<AudioClip>("Audio/" + id);
        if (clip == null)
            clip = Resources.Load<AudioClip>("Audio/Placeholder/" + id);

        cache[id] = clip;   // also remembers "not found", so we only look once
        return clip;
    }

    public bool Has(string id)
    {
        return Find(id) != null;
    }

    /// <summary>
    /// Plays a short sound effect. "pitchRange" makes every hit sound a
    /// little different, which stops it from feeling mechanical. "pitch" below 1
    /// makes a clip deeper - layered under the normal one it adds weight.
    /// </summary>
    public void Play(string id, float volume = 1f, float pitchRange = 0.06f, float pitch = 1f)
    {
        AudioClip clip = Find(id);
        if (clip == null)
            return;

        AudioSource source = sfxSources[next];
        next = (next + 1) % sfxSources.Length;

        source.pitch = pitch + Random.Range(-pitchRange, pitchRange);
        source.PlayOneShot(clip, volume);
    }

    /// <summary>
    /// Plays one of "prefix_1" ... "prefix_count" (chosen at random, never the
    /// same one twice in a row). If none of them exists, "fallback" is played.
    /// Used for the brick sounds: every material has its own set.
    /// </summary>
    public void PlayVariant(string prefix, int count, string fallback, float volume = 1f, float pitchRange = 0.06f, float pitch = 1f)
    {
        lastVariant.TryGetValue(prefix, out int last);

        int start = Random.Range(1, count + 1);
        if (count > 1 && start == last)
            start = start % count + 1;

        for (int i = 0; i < count; i++)
        {
            int n = (start + i - 1) % count + 1;
            if (Has(prefix + "_" + n))
            {
                lastVariant[prefix] = n;
                Play(prefix + "_" + n, volume, pitchRange, pitch);
                return;
            }
        }

        Play(fallback, volume, pitchRange, pitch);
    }

    readonly Dictionary<string, int> lastVariant = new Dictionary<string, int>();

    /// <summary>Plays a spoken line. A new line replaces the one that is still talking.</summary>
    public bool PlayVoice(string id, float volume = 1f)
    {
        AudioClip clip = Find(id);
        if (clip == null)
            return false;

        voiceSource.Stop();
        voiceSource.pitch = 1f;
        voiceSource.clip = clip;
        voiceSource.volume = volume;
        voiceSource.Play();
        return true;
    }

    /// <summary>Plays one of "prefix_1" ... "prefix_count", chosen at random.</summary>
    public void PlayVoiceRandom(string prefix, int count, float volume = 1f)
    {
        int start = Random.Range(1, count + 1);

        // Try the others too, in case only some of the files exist.
        for (int i = 0; i < count; i++)
        {
            int n = (start + i - 1) % count + 1;
            if (PlayVoice(prefix + "_" + n, volume))
                return;
        }
    }

    public bool VoiceIsTalking
    {
        get { return voiceSource != null && voiceSource.isPlaying; }
    }

    /// <summary>Starts a music loop (if the file exists). Calling it again with the same id does nothing.</summary>
    public void PlayMusic(string id, float volume = 0.35f)
    {
        AudioClip clip = Find(id);
        if (clip == null)
        {
            musicSource.Stop();
            return;
        }

        if (musicSource.clip == clip && musicSource.isPlaying)
            return;

        musicSource.clip = clip;
        musicSource.volume = volume;
        musicSource.Play();
    }
}
