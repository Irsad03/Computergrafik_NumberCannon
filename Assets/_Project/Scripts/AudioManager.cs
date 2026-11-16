using System.Collections.Generic;
using UnityEngine;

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

        AudioListener.volume = GameSession.Volume;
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
    /// little different, which stops it from feeling mechanical.
    /// </summary>
    public void Play(string id, float volume = 1f, float pitchRange = 0.06f)
    {
        AudioClip clip = Find(id);
        if (clip == null)
            return;

        AudioSource source = sfxSources[next];
        next = (next + 1) % sfxSources.Length;

        source.pitch = 1f + Random.Range(-pitchRange, pitchRange);
        source.PlayOneShot(clip, volume);
    }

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
