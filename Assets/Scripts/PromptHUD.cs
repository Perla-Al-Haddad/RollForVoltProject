using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class PromptHUD : MonoBehaviour
{
    public static PromptHUD Instance { get; private set; }

    [Header("HUD References")]
    public TextMeshProUGUI promptText;
    public CanvasGroup promptCanvasGroup;
    public float fadeDuration = 0.15f;

    [Header("Death / Restart Prompt")]
    [TextArea(1, 2)]
    public string deathKeyboardText = "Out of energy [Enter] Restart";
    [TextArea(1, 2)]
    public string deathGamepadText = "Out of energy [Square] Restart";

    [Header("Default Input")]
    public bool defaultToGamepad = false;

    public bool IsUsingGamepad { get; private set; }

    bool deathPromptVisible;
    bool hintActive;
    string hintKeyboardText;
    string hintGamepadText;
    object currentOwner;

    Coroutine autoHideRoutine;
    Coroutine fadeRoutine;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        IsUsingGamepad = defaultToGamepad;

        if (promptCanvasGroup != null)
        {
            promptCanvasGroup.alpha = 0f;
            promptCanvasGroup.blocksRaycasts = false;
            promptCanvasGroup.interactable = false;
        }
        else if (promptText != null)
        {
            promptText.gameObject.SetActive(false);
        }
    }

    void OnEnable()
    {
        InputSystem.onActionChange += OnActionChange;
    }

    void OnDisable()
    {
        InputSystem.onActionChange -= OnActionChange;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void OnActionChange(object obj, InputActionChange change)
    {
        if (change != InputActionChange.ActionStarted && change != InputActionChange.ActionPerformed)
            return;

        InputAction action = obj as InputAction;
        if (action == null || action.activeControl == null)
            return;

        InputDevice device = action.activeControl.device;
        bool nextIsGamepad = IsUsingGamepad;

        if (device is Gamepad)
            nextIsGamepad = true;
        else if (device is Keyboard || (device is Mouse && action.type == InputActionType.Button))
            nextIsGamepad = false;

        if (nextIsGamepad != IsUsingGamepad)
        {
            IsUsingGamepad = nextIsGamepad;
            RefreshDisplay();
        }
    }

    public void ShowHint(string keyboardText, string gamepadText, float duration = 0f, object owner = null)
    {
        StopAutoHide();

        hintKeyboardText = keyboardText;
        hintGamepadText = gamepadText;
        currentOwner = owner;
        hintActive = true;

        RefreshDisplay();

        if (duration > 0f && !deathPromptVisible)
            autoHideRoutine = StartCoroutine(AutoHideRoutine(duration, owner));
    }

    public void HideHint(object owner = null)
    {
        if (!hintActive) return;
        if (owner != null && currentOwner != owner) return;

        StopAutoHide();
        hintActive = false;
        currentOwner = null;

        RefreshDisplay();
    }

    public void SetDeathPromptVisible(bool visible)
    {
        deathPromptVisible = visible;

        if (visible)
        {
            StopAutoHide();
            hintActive = false;
            currentOwner = null;
        }

        RefreshDisplay();
    }

    void RefreshDisplay()
    {
        bool shouldShow = deathPromptVisible || hintActive;

        if (promptText != null)
        {
            if (deathPromptVisible)
                promptText.text = IsUsingGamepad ? deathGamepadText : deathKeyboardText;
            else if (hintActive)
                promptText.text = IsUsingGamepad ? hintGamepadText : hintKeyboardText;
        }

        SetPromptVisible(shouldShow);
    }

    void SetPromptVisible(bool visible)
    {
        if (promptCanvasGroup != null)
        {
            float target = visible ? 1f : 0f;
            if (Mathf.Approximately(promptCanvasGroup.alpha, target))
                return;

            if (fadeRoutine != null)
                StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeCanvasGroup(target));
        }
        else if (promptText != null)
        {
            promptText.gameObject.SetActive(visible);
        }
    }

    IEnumerator AutoHideRoutine(float delay, object owner)
    {
        yield return new WaitForSeconds(delay);
        HideHint(owner);
    }

    IEnumerator FadeCanvasGroup(float target)
    {
        float start = promptCanvasGroup.alpha;
        if (fadeDuration <= 0f)
        {
            promptCanvasGroup.alpha = target;
            yield break;
        }

        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            promptCanvasGroup.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(t / fadeDuration));
            yield return null;
        }
        promptCanvasGroup.alpha = target;
    }

    void StopAutoHide()
    {
        if (autoHideRoutine != null)
        {
            StopCoroutine(autoHideRoutine);
            autoHideRoutine = null;
        }
    }
}
