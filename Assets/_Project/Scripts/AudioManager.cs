using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Sounds, voice, music by file name (Resources/Audio, then Placeholder)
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

    Text badge;            // "SOUND OFF (M)" while muted
    Text toast;            // big toast after M
    float toastAge = 99f;

    void Awake()
    {
        Instance = this;

        // Several sources: own pitch, no cut-off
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

    // Music keeps playing muted, no restart needed
    public void RefreshMusic()
    {
        if (musicSource != null)
            musicSource.mute = !GameSession.MusicOn;
    }

    // --- Mute ---

    // Toggle mute + show it
    public void ToggleMute()
    {
        GameSession.Muted = !GameSession.Muted;
        RefreshMute();

        toast.text = GameSession.Muted ? "SOUND OFF" : "SOUND ON";
        toastAge = 0f;
    }

    // Update badge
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

        // Toast: pop, hold, fade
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
        source.spatialBlend = 0f;   // 2D
        return source;
    }

    // Own file first, then placeholder
    AudioClip Find(string id)
    {
        if (cache.TryGetValue(id, out AudioClip clip))
            return clip;

        clip = Resources.Load<AudioClip>("Audio/" + id);
        if (clip == null)
            clip = Resources.Load<AudioClip>("Audio/Placeholder/" + id);

        cache[id] = clip;   // caches "not found" too
        return clip;
    }

    public bool Has(string id)
    {
        return Find(id) != null;
    }

    // Short SFX; pitchRange = variation, pitch < 1 = deeper layer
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

    // Random "prefix_1..count", no repeat, else fallback (brick sounds)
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

    // Voice line, replaces running one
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

    // Random "prefix_1..count" voice
    public void PlayVoiceRandom(string prefix, int count, float volume = 1f)
    {
        int start = Random.Range(1, count + 1);

        // Try the others, some files may be missing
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

    // Music loop, same id = no-op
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
