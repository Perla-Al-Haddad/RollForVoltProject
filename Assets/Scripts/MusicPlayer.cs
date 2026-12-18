using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

public class MusicPlayer : MonoBehaviour
{
    public static MusicPlayer Instance { get; private set; }

    public AudioClip defaultTrack;
    [Range(0f, 1f)] public float volume = 0.5f;
    public float sceneTransitionFade = 1.5f;

    AudioSource source;
    Coroutine fadeRoutine;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            if (defaultTrack != null)
            {
                Instance.volume = volume;
                Instance.SetTrack(defaultTrack, sceneTransitionFade);
            }
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.volume = volume;
        source.outputAudioMixerGroup = GetMusicGroup();

        if (defaultTrack != null)
        {
            source.clip = defaultTrack;
            source.Play();
        }
    }

    public void SetTrack(AudioClip newClip, float fadeDuration)
    {
        if (source.clip == newClip && source.isPlaying) return;

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeToTrack(newClip, fadeDuration));
    }

    IEnumerator FadeToTrack(AudioClip newClip, float duration)
    {
        float half = Mathf.Max(duration * 0.5f, 0.01f);

        if (source.isPlaying)
        {
            for (float t = 0f; t < half; t += Time.unscaledDeltaTime)
            {
                source.volume = Mathf.Lerp(volume, 0f, t / half);
                yield return null;
            }
            source.Stop();
        }

        source.clip = newClip;
        if (newClip == null) yield break;

        source.Play();
        for (float t = 0f; t < half; t += Time.unscaledDeltaTime)
        {
            source.volume = Mathf.Lerp(0f, volume, t / half);
            yield return null;
        }
        source.volume = volume;
    }

    static AudioMixerGroup GetMusicGroup()
    {
        AudioMixer mixer = Resources.Load<AudioMixer>("MainMixer");
        if (mixer == null) return null;

        AudioMixerGroup[] groups = mixer.FindMatchingGroups("Music");
        return groups.Length > 0 ? groups[0] : null;
    }
}
