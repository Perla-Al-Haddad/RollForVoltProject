using System.Collections.Generic;
using UnityEngine;

public class PlayerEnergyGlow : MonoBehaviour
{
    [Header("Glow")]
    [ColorUsage(false, true)]
    public Color glowColor = new Color(0.1f, 0.7f, 1f, 1f);
    [Tooltip("Peak HDR glow intensity")]
    public float maxEmissionIntensity = 3.2f;
    [Tooltip("Glow added per orb (0-1)")]
    [Range(0.05f, 1f)] public float pulsePerOrb = 0.35f;
    public float fadeOutSpeed = 2.4f;

    [Header("Light Flash")]
    [Tooltip("Emit point light on pickup")]
    public bool useLightFlash = true;
    public float maxLightIntensity = 3.5f;
    public float lightRange = 4.5f;

    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    struct RendererSlot
    {
        public Renderer renderer;
        public int materialIndex;
        public Color baseEmission;
    }

    readonly List<RendererSlot> slots = new List<RendererSlot>();
    MaterialPropertyBlock block;
    Light flashLight;
    float currentGlow;

    void Awake()
    {
        block = new MaterialPropertyBlock();

        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r == null || r is ParticleSystemRenderer || r is TrailRenderer)
                continue;

            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || !m.HasProperty(EmissionColorId))
                    continue;

                Color origEmission = m.IsKeywordEnabled("_EMISSION")
                    ? m.GetColor(EmissionColorId)
                    : Color.black;
                m.EnableKeyword("_EMISSION");

                slots.Add(new RendererSlot
                {
                    renderer = r,
                    materialIndex = i,
                    baseEmission = origEmission
                });
            }
        }

        if (useLightFlash)
        {
            flashLight = new GameObject("PickupFlashLight").AddComponent<Light>();
            flashLight.transform.SetParent(transform, false);
            flashLight.transform.localPosition = Vector3.up * 0.5f;
            flashLight.type = LightType.Point;
            flashLight.color = GetNormalizedColor();
            flashLight.range = lightRange;
            flashLight.intensity = 0f;
            flashLight.shadows = LightShadows.None;
        }
    }

    Color GetNormalizedColor()
    {
        float peak = Mathf.Max(glowColor.r, glowColor.g, glowColor.b);
        return peak > 0.0001f ? glowColor / peak : new Color(0.1f, 0.7f, 1f, 1f);
    }

    public void AddOrbPulse(Color color)
    {
        glowColor = color;
        currentGlow = Mathf.Clamp01(currentGlow + pulsePerOrb);
        if (flashLight != null)
            flashLight.color = GetNormalizedColor();
    }

    void Update()
    {
        if (currentGlow <= 0f) return;

        currentGlow = Mathf.MoveTowards(currentGlow, 0f, fadeOutSpeed * Time.deltaTime);

        float eased = Mathf.SmoothStep(0f, 1f, currentGlow);
        Color hdrBoost = GetNormalizedColor() * (maxEmissionIntensity * eased);

        foreach (RendererSlot s in slots)
        {
            if (s.renderer == null) continue;

            s.renderer.GetPropertyBlock(block, s.materialIndex);
            block.SetColor(EmissionColorId, s.baseEmission + hdrBoost);
            s.renderer.SetPropertyBlock(block, s.materialIndex);
        }

        if (flashLight != null)
            flashLight.intensity = maxLightIntensity * eased;
    }
}