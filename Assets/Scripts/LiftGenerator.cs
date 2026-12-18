using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class LiftGenerator : MonoBehaviour
{
    [Header("Interaction")]
    [Tooltip("Trigger collider for activation")]
    public Collider triggerZone;
    public Transform interactPoint;
    public float interactRadius = 0.5f;
    [Tooltip("Percentage of max energy required")]
    [Range(0f, 100f)] public float energyCostPercent = 25f;
    [Tooltip("Seconds active (0 = forever)")]
    [Min(0f)] public float runDuration = 0f;
    public bool autoActivate = false;
    public bool showPrompt = true;

    [Header("Audio")]
    public AudioClip notEnoughEnergySound;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    [Header("Vibration")]
    public Transform vibratingPart;
    public float vibrationAmount = 0.004f;
    public float vibrationRotation = 0.4f;
    public float vibrationSpeed = 40f;
    [Min(0.01f)] public float rampTime = 1f;

    [Header("Smoke")]
    public ParticleSystem smoke;

    public bool IsOn { get; private set; }
    public bool PlayerInRange { get; private set; }
    public float Intensity => intensity;

    Player player;
    LiftTriggerRelay triggerRelay;
    InputAction interactAction;
    float intensity;
    float runTimer;
    float notEnoughTimer;

    Vector3 baseLocalPosition;
    Quaternion baseLocalRotation;
    float modelSize = 1f;
    bool shaking;

    float smokeBaseRate;
    GUIStyle promptStyle;

    void Awake()
    {
        interactAction = InputSystem.actions.FindAction("Player/Interact", throwIfNotFound: true);
        interactAction.Enable();
    }

    void Start()
    {
        player = FindFirstObjectByType<Player>();

        if (triggerZone != null)
        {
            triggerZone.isTrigger = true;
            if (!triggerZone.TryGetComponent(out triggerRelay))
                triggerRelay = triggerZone.gameObject.AddComponent<LiftTriggerRelay>();
        }

        if (vibratingPart == null) vibratingPart = transform;
        baseLocalPosition = vibratingPart.localPosition;
        baseLocalRotation = vibratingPart.localRotation;

        bool hasBounds = false;
        Bounds b = new Bounds(vibratingPart.position, Vector3.zero);
        foreach (Renderer r in vibratingPart.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!hasBounds) { b = r.bounds; hasBounds = true; }
            else b.Encapsulate(r.bounds);
        }
        if (hasBounds) modelSize = Mathf.Max(b.size.magnitude, 0.0001f);

        if (smoke != null)
        {
            smokeBaseRate = smoke.emission.rateOverTimeMultiplier;
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    void Update()
    {
        if (player == null) player = FindFirstObjectByType<Player>();

        bool inRange = triggerRelay != null
            ? triggerRelay.IsPlayerInside
            : player != null && Vector3.Distance(player.transform.position, interactPoint != null ? interactPoint.position : transform.position) <= interactRadius;

        PlayerInRange = player != null && !player.IsDead && inRange;
        notEnoughTimer = Mathf.Max(0f, notEnoughTimer - Time.deltaTime);

        if (PlayerInRange && !IsOn && (autoActivate || interactAction.WasPressedThisFrame()))
            TryPower();

        if (IsOn && runDuration > 0f)
        {
            runTimer -= Time.deltaTime;
            if (runTimer <= 0f) IsOn = false;
        }

        intensity = Mathf.MoveTowards(intensity, IsOn ? 1f : 0f, Time.deltaTime / rampTime);
        UpdateSmoke();
    }

    void LateUpdate()
    {
        if (vibratingPart == null) return;

        if (intensity <= 0.0001f)
        {
            if (shaking)
            {
                vibratingPart.localPosition = baseLocalPosition;
                vibratingPart.localRotation = baseLocalRotation;
                shaking = false;
            }
            return;
        }

        float t = Time.time * vibrationSpeed;
        Vector3 worldOffset = new Vector3(Noise(t, 0f), Noise(t, 10f), Noise(t, 20f)) * (modelSize * vibrationAmount * intensity);
        Vector3 localOffset = vibratingPart.parent != null ? vibratingPart.parent.InverseTransformVector(worldOffset) : worldOffset;
        Vector3 shakeAngles = new Vector3(Noise(t, 30f), Noise(t, 40f), Noise(t, 50f)) * (vibrationRotation * intensity);

        vibratingPart.localPosition = baseLocalPosition + localOffset;
        vibratingPart.localRotation = baseLocalRotation * Quaternion.Euler(shakeAngles);
        shaking = true;
    }

    static float Noise(float t, float seed) => Mathf.PerlinNoise(t, seed + 0.5f) * 2f - 1f;

    void TryPower()
    {
        float cost = player.maxLifeForce * energyCostPercent / 100f;
        if (player.LifeForce <= cost)
        {
            if (!autoActivate || notEnoughTimer <= 0f)
                SoundFX.Play(notEnoughEnergySound, sfxVolume);
            notEnoughTimer = 1.5f;
            return;
        }

        player.AddLifeForce(-cost);
        IsOn = true;
        runTimer = runDuration;
    }

    void UpdateSmoke()
    {
        if (smoke == null) return;

        var emission = smoke.emission;
        emission.rateOverTimeMultiplier = smokeBaseRate * intensity;

        if (intensity > 0.001f && !smoke.isPlaying)
            smoke.Play();
        else if (intensity <= 0.001f && smoke.isPlaying)
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void OnDrawGizmosSelected()
    {
        if (triggerZone != null) return;

        Vector3 center = interactPoint != null ? interactPoint.position : transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(center, interactRadius);
    }
}

public class LiftTriggerRelay : MonoBehaviour
{
    readonly HashSet<Collider> collidersInZone = new HashSet<Collider>();

    public bool IsPlayerInside
    {
        get
        {
            collidersInZone.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
            return collidersInZone.Count > 0;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<Player>() != null)
            collidersInZone.Add(other);
    }

    void OnTriggerExit(Collider other)
    {
        collidersInZone.Remove(other);
    }
}