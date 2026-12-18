using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(1000)]
public class Level3AttackSequence : MonoBehaviour
{
    [Header("Scene")]
    [Tooltip("Leave empty to load next scene")]
    public string nextSceneName = "";

    [Header("Dialogue")]
    public List<DialogueLine> attackLines = new List<DialogueLine>();

    [Header("Timing")]
    public float initialTremorDuration = 3.1f;
    public float timeBeforeExplosion = 8.6f;
    public float timeSkipDisplayDuration = 8.5f;

    [Header("Camera Shake")]
    public Transform targetCamera;
    public float tremorIntensity = 0.22f;
    public float explosionShakeIntensity = 0.75f;

    [Header("Blackout")]
    public Color blackoutAmbientColor = new Color(0.015f, 0.02f, 0.03f, 1f);
    [Range(0f, 0.2f)] public float emergencyLightMultiplier = 0f;

    [Header("Audio")]
    public AudioClip rumbleClip;
    public AudioClip powerDownClip;
    public AudioClip explosionClip;
    public AudioClip thunderWakeClip;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    const string Slide1Text = "Buried beneath the collapsed L.I.M. testing hangar, your core lay dormant for two hundred years.";
    const string Slide2Text = "Tonight, a lightning strike tore through the rusted roof. Surging enough raw voltage into your chassis to wake you up.";

    bool triggered;
    float currentShakeAmplitude;
    Vector3 lastAppliedShakeOffset;

    CanvasGroup overlayGroup;
    Image backdropImage;
    TMP_Text titleText;
    TMP_Text storyText;

    void Awake()
    {
        if (targetCamera == null && Camera.main != null)
            targetCamera = Camera.main.transform;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!triggered && other.GetComponentInParent<Player>() != null)
            TriggerAttackSequence();
    }

    public void TriggerAttackSequence()
    {
        if (triggered) return;
        triggered = true;
        StartCoroutine(RunSequence());
    }

    void LateUpdate()
    {
        if (targetCamera == null) return;

        targetCamera.position -= lastAppliedShakeOffset;
        lastAppliedShakeOffset = currentShakeAmplitude > 0.0001f
            ? Random.insideUnitSphere * currentShakeAmplitude
            : Vector3.zero;
        targetCamera.position += lastAppliedShakeOffset;
    }

    IEnumerator RunSequence()
    {
        SoundFX.Play(rumbleClip, sfxVolume);
        yield return ShakeOverTime(tremorIntensity, tremorIntensity * 1.3f, initialTremorDuration);

        CutFacilityPower();
        SoundFX.Play(powerDownClip, sfxVolume);

        if (DialogueManager.Instance != null && attackLines.Count > 0)
            DialogueManager.Instance.PlaySequence(attackLines, true);

        yield return ShakeOverTime(tremorIntensity * 0.65f, tremorIntensity * 1.4f, timeBeforeExplosion);

        BuildOverlayUI();
        SoundFX.Play(explosionClip, sfxVolume);
        if (DialogueManager.Instance != null)
            DialogueManager.Instance.ClearDialogue();

        Color flashColor = new Color(1f, 0.88f, 0.72f, 1f);
        backdropImage.color = flashColor;
        overlayGroup.alpha = 1f;
        currentShakeAmplitude = explosionShakeIntensity;

        const float flashFade = 1.35f;
        float t = 0f;
        while (t < flashFade)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / flashFade);
            backdropImage.color = Color.Lerp(flashColor, Color.black, u * u);
            currentShakeAmplitude = Mathf.Lerp(explosionShakeIntensity, 0f, u);
            yield return null;
        }
        currentShakeAmplitude = 0f;
        backdropImage.color = Color.black;

        yield return new WaitForSecondsRealtime(6.5f);


        float slideDuration = timeSkipDisplayDuration * 0.5f;

        yield return FadeTextAlpha(titleText, 0f, 1f, 1f);
        yield return new WaitForSecondsRealtime(1f);
        yield return FadeTextAlpha(storyText, 0f, 1f, 1.2f);
        yield return WaitForSlide(slideDuration);

        StartCoroutine(FadeTextAlpha(titleText, 1f, 0f, 0.6f));
        yield return FadeTextAlpha(storyText, 1f, 0f, 0.6f);
        SoundFX.PlayPersistent(thunderWakeClip, sfxVolume);

        storyText.rectTransform.anchoredPosition = Vector2.zero;
        storyText.text = Slide2Text;
        yield return FadeTextAlpha(storyText, 0f, 1f, 1.2f);
        yield return WaitForSlide(slideDuration);
        yield return FadeTextAlpha(storyText, 1f, 0f, 0.6f);

        LoadNextLevel();
    }

    IEnumerator WaitForSlide(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    void CutFacilityPower()
    {
        if (MusicPlayer.Instance != null)
            MusicPlayer.Instance.SetTrack(null, 0f);

        RenderSettings.ambientLight = blackoutAmbientColor;
        RenderSettings.ambientIntensity = 0.05f;
        RenderSettings.reflectionIntensity = 0.05f;

        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.GetComponentInParent<Player>() != null) continue;

            if (emergencyLightMultiplier <= 0.001f)
                l.enabled = false;
            else
                l.intensity *= emergencyLightMultiplier;
        }
    }

    IEnumerator ShakeOverTime(float startAmp, float endAmp, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            currentShakeAmplitude = Mathf.Lerp(startAmp, endAmp, Mathf.Clamp01(t / Mathf.Max(duration, 0.01f)));
            yield return null;
        }
    }

    void LoadNextLevel()
    {
        Time.timeScale = 1f;
        if (!string.IsNullOrWhiteSpace(nextSceneName))
            SceneManager.LoadScene(nextSceneName);
        else
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex + 1);
    }

    void BuildOverlayUI()
    {
        if (overlayGroup != null) return;

        GameObject canvasObj = new GameObject("Level3TransitionCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        overlayGroup = canvasObj.AddComponent<CanvasGroup>();
        overlayGroup.alpha = 0f;

        backdropImage = new GameObject("Backdrop").AddComponent<Image>();
        backdropImage.transform.SetParent(canvasObj.transform, false);
        backdropImage.color = Color.black;
        RectTransform bgRect = backdropImage.rectTransform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        titleText = CreateCenteredTMP(canvasObj.transform, "TitleText", 64f, FontStyles.Bold, new Vector2(0f, 110f), new Vector2(1400f, 100f));
        titleText.color = new Color(0.22f, 0.74f, 0.97f, 0f);
        titleText.characterSpacing = 12f;
        titleText.text = "200 YEARS LATER";

        storyText = CreateCenteredTMP(canvasObj.transform, "StoryText", 34f, FontStyles.Normal, new Vector2(0f, -40f), new Vector2(1280f, 260f));
        storyText.color = new Color(0.92f, 0.94f, 0.96f, 0f);
        storyText.lineSpacing = 14f;
        storyText.text = Slide1Text;
    }

    static TMP_Text CreateCenteredTMP(Transform parent, string name, float fontSize, FontStyles style, Vector2 anchoredPos, Vector2 size)
    {
        TextMeshProUGUI tmp = new GameObject(name).AddComponent<TextMeshProUGUI>();
        tmp.transform.SetParent(parent, false);
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;

        RectTransform rect = tmp.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;
        return tmp;
    }

    static IEnumerator FadeTextAlpha(TMP_Text text, float from, float to, float duration)
    {
        if (text == null) yield break;
        Color c = text.color;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            c.a = Mathf.Lerp(from, to, Mathf.Clamp01(t / Mathf.Max(duration, 0.01f)));
            text.color = c;
            yield return null;
        }
        c.a = to;
        text.color = c;
    }
}
