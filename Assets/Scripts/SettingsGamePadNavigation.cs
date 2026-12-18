using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SettingsGamepadNavigation : MonoBehaviour
{
    [Header("Left Sidebar")]
    public GameObject gameTabButton;
    public GameObject videoTabButton;
    public Button returnButton;

    GameObject lastActiveTab;

    void OnEnable()
    {
        lastActiveTab = gameTabButton;
    }

    void Update()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) return;

        GameObject current = eventSystem.currentSelectedGameObject;

        if (current != null && (current == gameTabButton || current == videoTabButton))
            lastActiveTab = current;

        if (!WasBackPressed()) return;

        bool onSidebar = current == gameTabButton
                      || current == videoTabButton
                      || (returnButton != null && current == returnButton.gameObject);

        if (!onSidebar)
        {
            GameObject targetTab = lastActiveTab != null ? lastActiveTab : gameTabButton;
            if (targetTab != null)
                eventSystem.SetSelectedGameObject(targetTab);
        }
        else if (returnButton != null)
        {
            returnButton.onClick.Invoke();
        }
    }

    bool WasBackPressed()
    {
        if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)
            return true;

        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    }
}
