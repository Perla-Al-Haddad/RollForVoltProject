using UnityEngine;
using UnityEngine.Audio;

public static class SoundFX
{
    static AudioMixerGroup sfxGroup;
    static bool mixerLookedUp;

    public static void Play(AudioClip clip, float volume)
    {
        Spawn(clip, volume, 1f, false);
    }

    public static void Play(AudioClip clip, float volume, float pitch)
    {
        Spawn(clip, volume, pitch, false);
    }

    public static void PlayPersistent(AudioClip clip, float volume)
    {
        Spawn(clip, volume, 1f, true);
    }

    static void Spawn(AudioClip clip, float volume, float pitch, bool persistAcrossLoad)
    {
        if (clip == null) return;

        GameObject go = new GameObject("SFX");
        if (persistAcrossLoad)
            Object.DontDestroyOnLoad(go);

        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.pitch = pitch;
        src.outputAudioMixerGroup = GetSfxGroup();
        src.Play();

        Object.Destroy(go, clip.length / Mathf.Max(Mathf.Abs(pitch), 0.1f));
    }

    public static AudioMixerGroup GetSfxGroup()
    {
        if (!mixerLookedUp)
        {
            mixerLookedUp = true;
            AudioMixer mixer = Resources.Load<AudioMixer>("MainMixer");
            if (mixer != null)
            {
                AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
                if (groups.Length > 0)
                    sfxGroup = groups[0];
            }
        }
        return sfxGroup;
    }
}
