using UnityEngine;
using UnityEngine.InputSystem;

public class PromptTrigger : MonoBehaviour
{
    [Header("Prompt Text")]
    [TextArea(1, 3)] public string keyboardText = "Press [Space] to turn into a ball";
    [TextArea(1, 3)] public string gamepadText = "Press [X] to turn into a ball";

    [Header("Behavior")]
    [Tooltip("Seconds before auto-hiding. Set to 0 to keep visible until dismissed.")]
    public float duration = 0f;
    public bool triggerOnPlayerEnter = true;
    public bool hideOnPlayerExit = false;
    public bool showOnce = true;

    [Tooltip("Optional: hide when the player presses this action (e.g., Player/Roll or Player/Charge).")]
    public InputActionReference dismissAction;

    bool hasShown;
    bool showing;

    void OnTriggerEnter(Collider other)
    {
        if (!triggerOnPlayerEnter) return;
        if (other.GetComponentInParent<Player>() == null) return;
        Show();
    }

    void OnTriggerExit(Collider other)
    {
        if (!hideOnPlayerExit || !showing) return;
        if (other.GetComponentInParent<Player>() == null) return;
        Hide();
    }

    void Update()
    {
        if (!showing) return;

        if (dismissAction != null &&
            dismissAction.action != null &&
            dismissAction.action.enabled &&
            dismissAction.action.WasPressedThisFrame())
        {
            Hide();
        }
    }

    public void Show()
    {
        if (showOnce && hasShown) return;
        hasShown = true;
        showing = true;

        PromptHUD.Instance?.ShowHint(keyboardText, gamepadText, duration, this);
    }

    public void Hide()
    {
        if (!showing) return;
        showing = false;

        PromptHUD.Instance?.HideHint(this);
    }
}
