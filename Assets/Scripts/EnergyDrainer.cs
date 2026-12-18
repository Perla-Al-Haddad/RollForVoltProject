using System.Collections.Generic;
using UnityEngine;

public class EnergyDrainer : MonoBehaviour
{
    [Header("Drain")]
    [Tooltip("Percentage drained per second")]
    public float drainPercentPerSecond = 35f;

    [Header("Glow")]
    public Renderer glowRenderer;
    public int materialIndex = 0;
    [ColorUsage(false, true)]
    public Color idleGlowColor = new Color(3.5f, 0.12f, 0.12f, 1f);
    [ColorUsage(false, true)]
    public Color activeGlowColor = new Color(6.0f, 0.2f, 0.2f, 1f);
    public float idlePulseFrequency = 1.2f;
    public float activePulseFrequency = 5.0f;

    public Light hazardLight;
    public float idleLightIntensity = 1.5f;
    public float activeLightIntensity = 4.0f;
    public bool tintPlayerRed = true;

    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    readonly HashSet<Collider> playerColliders = new HashSet<Collider>();
    MaterialPropertyBlock block;
    Player activePlayer;
    PlayerEnergyGlow playerGlow;
    float tintTimer;

    void Awake()
    {
        if (glowRenderer == null)
            glowRenderer = GetComponentInChildren<Renderer>();

        block = new MaterialPropertyBlock();

        if (glowRenderer != null)
        {
            Material mat = glowRenderer.sharedMaterials[materialIndex];
            if (mat != null)
                mat.EnableKeyword("_EMISSION");
        }
    }

    void OnTriggerEnter(Collider other)
    {
        Player player = other.GetComponentInParent<Player>();
        if (player == null) return;

        playerColliders.Add(other);
        activePlayer = player;
        if (playerGlow == null)
            playerGlow = player.GetComponent<PlayerEnergyGlow>();
    }

    void OnTriggerExit(Collider other)
    {
        playerColliders.Remove(other);
        if (playerColliders.Count == 0)
            activePlayer = null;
    }

    void Update()
    {
        playerColliders.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
        if (playerColliders.Count == 0)
            activePlayer = null;

        bool draining = activePlayer != null && !activePlayer.IsDead;

        if (draining)
        {
            activePlayer.DrainLifeForce(drainPercentPerSecond * Time.deltaTime);

            if (tintPlayerRed && playerGlow != null)
            {
                tintTimer -= Time.deltaTime;
                if (tintTimer <= 0f)
                {
                    playerGlow.AddOrbPulse(new Color(1f, 0.12f, 0.12f, 1f));
                    tintTimer = 0.12f;
                }
            }
        }

        float freq = draining ? activePulseFrequency : idlePulseFrequency;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * freq * Mathf.PI * 2f);
        Color baseHDR = draining ? activeGlowColor : idleGlowColor;
        Color currentHDR = baseHDR * Mathf.Lerp(0.65f, 1.25f, pulse);

        if (glowRenderer != null)
        {
            glowRenderer.GetPropertyBlock(block, materialIndex);
            block.SetColor(EmissionColorId, currentHDR);
            glowRenderer.SetPropertyBlock(block, materialIndex);
        }

        if (hazardLight != null)
        {
            float targetLight = draining ? activeLightIntensity : idleLightIntensity;
            hazardLight.intensity = targetLight * Mathf.Lerp(0.75f, 1.25f, pulse);
        }
    }
}