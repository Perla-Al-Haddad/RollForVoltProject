using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

[Serializable]
public class DialogueLine
{
    public string speakerName = "Commander";
    public Color speakerColor = new Color(1f, 1f, 1f, 1f);

    [TextArea(2, 4)]
    public string text;

    [Tooltip("Voice blip file")]
    public AudioClip voiceBlipOverride;
    [Range(0.5f, 2f)]
    public float voicePitch = 1f;

    [Tooltip("Speed in characters per second.")]
    public float charsPerSecond = 42f;
    [Tooltip("Hold duration")]
    public float holdDuration = 2.6f;
}

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [Header("UI References")]
    public CanvasGroup boxCanvasGroup;
    public Image speakerAccent;
    public TextMeshProUGUI speakerText;
    public TextMeshProUGUI bodyText;

    [Header("fade duration")]
    public float fadeDuration = 0.2f;

    [Header("audio source")]
    public AudioSource audioSource;
    [Tooltip("Default VoiceBlip")]
    public AudioClip defaultVoiceBlip;
    [Tooltip("Chars Per Blip")]
    [Min(1)] public int charsPerBlip = 2;
    [Range(0f, 0.3f)] public float pitchVariation = 0.08f;
    [Range(0f, 1f)] public float blipVolume = 0.55f;

    readonly Queue<DialogueLine> lineQueue = new Queue<DialogueLine>();
    AudioClip generatedSynthBlip;
    Coroutine playbackRoutine;
    float currentAlpha;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        if (audioSource.outputAudioMixerGroup == null)
            audioSource.outputAudioMixerGroup = GetSfxGroup();

        generatedSynthBlip = CreateCleanSynthBlip();

        if (boxCanvasGroup != null)
        {
            boxCanvasGroup.alpha = 0f;
            boxCanvasGroup.blocksRaycasts = false;
            boxCanvasGroup.interactable = false;
            currentAlpha = 0f;
        }
    }

    static AudioMixerGroup GetSfxGroup()
    {
        AudioMixer mixer = Resources.Load<AudioMixer>("MainMixer");
        if (mixer == null) return null;

        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        return groups.Length > 0 ? groups[0] : null;
    }

    void OnDestroy()
    {
        if (generatedSynthBlip != null)
            Destroy(generatedSynthBlip);
    }

    public void PlaySequence(IEnumerable<DialogueLine> lines, bool interruptCurrent = false)
    {
        if (lines == null) return;

        if (interruptCurrent)
        {
            lineQueue.Clear();
            StopVoiceImmediate();
            if (playbackRoutine != null)
            {
                StopCoroutine(playbackRoutine);
                playbackRoutine = null;
            }
        }

        foreach (DialogueLine line in lines)
        {
            if (line != null && !string.IsNullOrWhiteSpace(line.text))
                lineQueue.Enqueue(line);
        }

        if (playbackRoutine == null && lineQueue.Count > 0)
            playbackRoutine = StartCoroutine(RunDialogueQueue());
    }

    public void ClearDialogue()
    {
        lineQueue.Clear();
        StopVoiceImmediate();
        if (playbackRoutine != null)
        {
            StopCoroutine(playbackRoutine);
            playbackRoutine = null;
        }
        StartCoroutine(FadeBox(0f));
    }

    IEnumerator RunDialogueQueue()
    {
        yield return FadeBox(1f);

        while (lineQueue.Count > 0)
        {
            DialogueLine line = lineQueue.Dequeue();

            Color activeSpeakerColor = line.speakerColor.a > 0.01f
                ? line.speakerColor
                : Color.white;

            if (speakerAccent != null)
                speakerAccent.color = activeSpeakerColor;

            if (speakerText != null)
            {
                speakerText.text = line.speakerName;
                speakerText.color = activeSpeakerColor;
            }

            if (bodyText != null)
            {
                bodyText.text = line.text;
                bodyText.maxVisibleCharacters = 0;
                bodyText.ForceMeshUpdate();
            }

            AudioClip activeClip = ResolveClip(line);
            bool useStreamMode = activeClip != null && activeClip.length > 0.35f;

            if (useStreamMode)
                StartVoiceStream(activeClip, line);

            int totalVisible = bodyText != null ? bodyText.textInfo.characterCount : line.text.Length;
            float baseDelay = 1f / Mathf.Max(line.charsPerSecond, 1f);
            int audibleCharCounter = 0;

            for (int i = 1; i <= totalVisible; i++)
            {
                if (bodyText != null)
                    bodyText.maxVisibleCharacters = i;

                char currentChar = GetVisibleChar(i - 1);
                if (!char.IsWhiteSpace(currentChar))
                {
                    audibleCharCounter++;
                    if (audibleCharCounter % charsPerBlip == 1 || charsPerBlip == 1)
                    {
                        if (useStreamMode)
                            ModulateVoiceStream(line);
                        else
                            PlayShortBlip(activeClip, line);
                    }
                }

                float pauseExtra = 0f;
                if (currentChar == '.' || currentChar == '!' || currentChar == '?')
                    pauseExtra = 0.18f;
                else if (currentChar == ',')
                    pauseExtra = 0.08f;

                if (useStreamMode && pauseExtra > 0f)
                {
                    yield return FadeVoiceVolume(0f, 0.03f);
                    yield return new WaitForSeconds(Mathf.Max(0f, baseDelay + pauseExtra - 0.03f));
                    if (i < totalVisible)
                        yield return FadeVoiceVolume(blipVolume, 0.03f);
                }
                else
                {
                    yield return new WaitForSeconds(baseDelay + pauseExtra);
                }
            }

            if (useStreamMode)
                yield return StopVoiceStreamSmooth(0.05f);

            if (line.holdDuration > 0f)
                yield return new WaitForSeconds(line.holdDuration);
        }

        yield return FadeBox(0f);
        playbackRoutine = null;
    }

    AudioClip ResolveClip(DialogueLine line)
    {
        if (line.voiceBlipOverride != null) return line.voiceBlipOverride;
        if (defaultVoiceBlip != null) return defaultVoiceBlip;
        return generatedSynthBlip;
    }

    void StartVoiceStream(AudioClip clip, DialogueLine line)
    {
        if (audioSource == null || clip == null) return;

        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.loop = true;
        audioSource.pitch = line.voicePitch;
        audioSource.volume = 0f;

        // random offset 
        float maxStart = Mathf.Max(0f, clip.length - 1f);
        audioSource.time = UnityEngine.Random.Range(0f, maxStart);
        audioSource.Play();
        StartCoroutine(FadeVoiceVolume(blipVolume, 0.04f));
    }

    void ModulateVoiceStream(DialogueLine line)
    {
        if (audioSource == null) return;
        audioSource.pitch = line.voicePitch + UnityEngine.Random.Range(-pitchVariation * 0.5f, pitchVariation * 0.5f);
    }

    IEnumerator StopVoiceStreamSmooth(float duration)
    {
        if (audioSource == null || !audioSource.isPlaying) yield break;
        yield return FadeVoiceVolume(0f, duration);
        audioSource.Stop();
        audioSource.loop = false;
    }

    void StopVoiceImmediate()
    {
        if (audioSource == null) return;
        audioSource.Stop();
        audioSource.loop = false;
        audioSource.volume = blipVolume;
    }

    IEnumerator FadeVoiceVolume(float targetVolume, float duration)
    {
        if (audioSource == null) yield break;

        float startVolume = audioSource.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / Mathf.Max(duration, 0.001f));
            audioSource.volume = Mathf.Lerp(startVolume, targetVolume, u);
            yield return null;
        }
        audioSource.volume = targetVolume;
    }

    void PlayShortBlip(AudioClip clip, DialogueLine line)
    {
        if (clip == null || audioSource == null) return;

        audioSource.loop = false;
        audioSource.volume = blipVolume;
        audioSource.pitch = line.voicePitch + UnityEngine.Random.Range(-pitchVariation, pitchVariation);
        audioSource.PlayOneShot(clip, 1f);
    }

    static AudioClip CreateCleanSynthBlip()
    {
        const int sampleRate = 44100;
        const float duration = 0.045f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            float timeSec = (float)i / sampleRate;

            float attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.15f));
            float decay = Mathf.Pow(1f - t, 1.8f);
            float envelope = attack * decay;

            float freq = Mathf.Lerp(520f, 640f, t);
            float wave = Mathf.Sin(2f * Mathf.PI * freq * timeSec) * 0.7f
                       + Mathf.Sin(4f * Mathf.PI * freq * timeSec) * 0.2f;

            samples[i] = wave * envelope * 0.5f;
        }

        AudioClip clip = AudioClip.Create("ProceduralVoiceBlip", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    char GetVisibleChar(int visibleIndex)
    {
        if (bodyText != null &&
            bodyText.textInfo != null &&
            visibleIndex >= 0 &&
            visibleIndex < bodyText.textInfo.characterInfo.Length)
        {
            return bodyText.textInfo.characterInfo[visibleIndex].character;
        }
        return 'a';
    }

    IEnumerator FadeBox(float targetAlpha)
    {
        if (boxCanvasGroup == null) yield break;

        float startAlpha = currentAlpha;
        float t = 0f;

        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / Mathf.Max(fadeDuration, 0.001f));
            currentAlpha = Mathf.Lerp(startAlpha, targetAlpha, u);
            boxCanvasGroup.alpha = currentAlpha;
            yield return null;
        }

        currentAlpha = targetAlpha;
        boxCanvasGroup.alpha = targetAlpha;
    }
}
