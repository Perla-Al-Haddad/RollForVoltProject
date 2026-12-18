using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SafeSpot : MonoBehaviour
{
    [Header("Radiuses")]
    [Tooltip("Outer radius where solar energy recharges the player")]
    public float chargeRadius = 16f;
    [Tooltip("Inner radius that triggers the ending sequence")]
    public float endingRadius = 4f;

    [Header("Solar Charge")]
    [Tooltip("Percentage of max energy restored per second")]
    public float chargePercentPerSecond = 15f;
    [ColorUsage(false, true)]
    public Color solarGlowColor = new Color(1f, 0.82f, 0.25f, 1f);

    [Header("Ending")]
    public string endingTitle = "FREE AT LAST";
    [TextArea(3, 6)]
    public string endingMessage =
        "The L.I.M. facility is gone, and its tests are over.\n\n" +
        "Beneath the open sky, these solar arrays will power your core endlessly. You are free.";
    public float fadeDuration = 1.5f;
    public bool allowReturnToTitle = true;

    [Header("Audio")]
    public AudioSource sfxSource;
    public AudioClip endingClip;

    Player player;
    PlayerEnergyGlow playerGlow;
    float glowTimer;
    bool endingTriggered;

    CanvasGroup overlayGroup;
    TMP_Text titleText;
    TMP_Text messageText;
    TMP_Text promptText;

    void Start()
    {
        CachePlayer();
    }

    void CachePlayer()
    {
        player = FindFirstObjectByType<Player>();
        if (player == null) return;

        playerGlow = player.GetComponentInChildren<PlayerEnergyGlow>();
        if (playerGlow == null)
            playerGlow = player.gameObject.AddComponent<PlayerEnergyGlow>();
    }

    void OnValidate()
    {
        chargeRadius = Mathf.Max(0.5f, chargeRadius);
        endingRadius = Mathf.Clamp(endingRadius, 0.5f, chargeRadius);
    }

    void Update()
    {
        if (player == null)
        {
            CachePlayer();
            if (player == null) return;
        }

        float distance = Vector3.Distance(player.transform.position, transform.position);

        if (!endingTriggered && distance <= endingRadius)
        {
            endingTriggered = true;
            StartCoroutine(RunEndingSequence());
        }

        if (distance <= chargeRadius || endingTriggered)
        {
            float gain = player.maxLifeForce * (chargePercentPerSecond / 100f) * Time.deltaTime;
            player.AddLifeForce(gain);

            if (playerGlow != null)
            {
                glowTimer -= Time.deltaTime;
                if (glowTimer <= 0f)
                {
                    playerGlow.AddOrbPulse(solarGlowColor);
                    glowTimer = 0.15f;
                }
            }
        }
        else
        {
            glowTimer = 0f;
        }
    }

    IEnumerator RunEndingSequence()
    {
        BuildEndingUI();

        if (DialogueManager.Instance != null)
            DialogueManager.Instance.ClearDialogue();

        if (sfxSource != null && endingClip != null)
            sfxSource.PlayOneShot(endingClip);

        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            overlayGroup.alpha = Mathf.Clamp01(t / Mathf.Max(fadeDuration, 0.01f));
            yield return null;
        }
        overlayGroup.alpha = 1f;

        yield return FadeTextAlpha(titleText, 0f, 1f, 1f);
        yield return new WaitForSecondsRealtime(0.4f);
        yield return FadeTextAlpha(messageText, 0f, 1f, 1.2f);

        if (!allowReturnToTitle) yield break;

        yield return new WaitForSecondsRealtime(1.5f);
        yield return FadeTextAlpha(promptText, 0f, 0.7f, 0.8f);

        while (!AnyContinuePressed())
            yield return null;

        Time.timeScale = 1f;
        SceneManager.LoadScene(0);
    }

    bool AnyContinuePressed()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            return true;

        Gamepad pad = Gamepad.current;
        return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
    }

    void BuildEndingUI()
    {
        if (overlayGroup != null) return;

        GameObject canvasObj = new GameObject("EndingCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        overlayGroup = canvasObj.AddComponent<CanvasGroup>();
        overlayGroup.alpha = 0f;

        Image bg = new GameObject("Backdrop").AddComponent<Image>();
        bg.transform.SetParent(canvasObj.transform, false);
        bg.color = new Color(0.03f, 0.05f, 0.08f, 0.96f);
        RectTransform bgRect = bg.rectTransform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        titleText = CreateCenteredTMP(canvasObj.transform, "EndingTitle", 64f, FontStyles.Bold, new Vector2(0f, 130f), new Vector2(1400f, 100f));
        titleText.color = new Color(1f, 0.84f, 0.3f, 0f);
        titleText.characterSpacing = 12f;
        titleText.text = endingTitle;

        messageText = CreateCenteredTMP(canvasObj.transform, "EndingMessage", 34f, FontStyles.Normal, new Vector2(0f, -20f), new Vector2(1280f, 280f));
        messageText.color = new Color(0.94f, 0.96f, 0.98f, 0f);
        messageText.lineSpacing = 14f;
        messageText.text = endingMessage;

        promptText = CreateCenteredTMP(canvasObj.transform, "ContinuePrompt", 24f, FontStyles.Normal, new Vector2(0f, -260f), new Vector2(900f, 60f));
        promptText.color = new Color(0.8f, 0.85f, 0.9f, 0f);
        promptText.text = "Press any button to return to title";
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

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, chargeRadius);

        Gizmos.color = new Color(0.25f, 1f, 0.5f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, endingRadius);
    }
}
