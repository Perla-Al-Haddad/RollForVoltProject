using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class EnergyDoor : MonoBehaviour
{
    InputAction interactAction;

    [Tooltip("The Gate")]
    public Transform gate;
    [Tooltip("Trigger Zone")]
    public Collider triggerZone;

    [Header("Audio")]
    public AudioClip notEnoughEnergySound;
    public AudioClip slidingDoor;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    [Tooltip("Energy Cost Percent")]
    [Range(0f, 100f)] public float energyCostPercent = 25f;
    public KeyCode interactKey = KeyCode.E;

    [Tooltip("Slide Height")]
    public float slideHeight = 3.2f;
    [Tooltip("Speed")]
    public float slideSpeed = 2.5f;

    [Header("Events")]
    public UnityEvent onDoorOpened;

    public bool IsOpen { get; private set; }
    public bool PlayerInRange => playerInRange && player != null && !player.IsDead;

    Player player;
    bool playerInRange;
    float notEnoughTimer;

    Vector3 closedLocalPos;
    Vector3 openLocalPos;
    GUIStyle promptStyle;

    void Awake()
    {
        interactAction = InputSystem.actions.FindAction("Player/Interact", throwIfNotFound: true);

        if (gate != null)
        {
            closedLocalPos = gate.localPosition;
            openLocalPos = closedLocalPos + Vector3.up * slideHeight;
        }

        if (triggerZone != null)
        {
            triggerZone.isTrigger = true;
            TriggerZoneRelay relay = triggerZone.GetComponent<TriggerZoneRelay>();
            if (relay == null) relay = triggerZone.gameObject.AddComponent<TriggerZoneRelay>();
            relay.Init(HandleTriggerEnter, HandleTriggerExit);
        }
    }

    void Update()
    {
        if (notEnoughTimer > 0f) notEnoughTimer -= Time.deltaTime;

        if (PlayerInRange && !IsOpen && InteractPressed())
            TryOpen();

        if (IsOpen && gate != null)
        {
            gate.localPosition = Vector3.MoveTowards(
                gate.localPosition,
                openLocalPos,
                slideSpeed * Time.deltaTime
            );
        }
    }

    bool InteractPressed()
    {
        return interactAction.WasPressedThisFrame();
    }

    void TryOpen()
    {
        if (!player.TrySpendLifeForcePercent(energyCostPercent, requireRemainder: true))
        {
            SoundFX.Play(notEnoughEnergySound, sfxVolume);
            notEnoughTimer = 1.5f;
            return;
        }

        IsOpen = true;
        SoundFX.Play(slidingDoor, sfxVolume);
        onDoorOpened?.Invoke();
    }

    void HandleTriggerEnter(Collider other)
    {
        Player p = other.GetComponentInParent<Player>();
        if (p == null) return;

        player = p;
        playerInRange = true;
    }

    void HandleTriggerExit(Collider other)
    {
        Player p = other.GetComponentInParent<Player>();
        if (p == null || p != player) return;

        playerInRange = false;
        player = null;
    }

}

public class TriggerZoneRelay : MonoBehaviour
{
    Action<Collider> onEnter;
    Action<Collider> onExit;

    public void Init(Action<Collider> enterCallback, Action<Collider> exitCallback)
    {
        onEnter = enterCallback;
        onExit = exitCallback;
    }

    void OnTriggerEnter(Collider other) => onEnter?.Invoke(other);
    void OnTriggerExit(Collider other) => onExit?.Invoke(other);
}