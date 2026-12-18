using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class EnergyCell : MonoBehaviour
{
    [Header("Charge")]
    [Tooltip("percentage")]
    [Range(0f, 100f)]
    public float chargePercent = 100f;

    [Header("Audio")]
    public AudioClip pickupSound;
    [Range(0f, 1f)] public float pickupVolume = 1f;

    [Header("Inner fill")]
    [Tooltip("The blue mesh object")]
    public Transform inner;
    public float minFillScale = 0.001f;

    [Header("Behaviour (per instance)")]
    public bool levitate = true;
    public bool rotate = true;
    [Tooltip("Used when levitate and rotate are off")]
    public float physicsMass = 1f;

    [Header("Levitation")]
    public float bobAmplitude = 0.25f;
    public float bobFrequency = 0.5f;

    [Header("Rotation")]
    public float spinSpeed = 30f;

    [Header("Glow")]
    [Tooltip("Blue glass renderer")]
    public Renderer glowRenderer;
    public int materialIndex = 0;
    [ColorUsage(false, true)]
    public Color glowColor = new Color(0.1f, 0.6f, 1f);
    public float minIntensity = 1.5f;
    public float maxIntensity = 4f;
    public float pulseFrequency = 0.8f;

    [Header("Pickup VFX")]
    [Tooltip("Custom/URP/EnergyPickup shader")]
    public Shader pickupDissolveShader;
    public float glowSurgeDuration = 0.14f;
    [Tooltip("Seconds for the cell to dissolve")]
    public float dissolveDuration = 0.24f;
    public float dissolveDetail = 10f;
    [Tooltip("Peak blue HDR glow intensity")]
    public float surgeIntensity = 4.2f;
    [Tooltip("Number of flying energy orbs")]
    public int orbCount = 12;
    public float orbSize = 0.15f;
    public float burstSpeed = 15f;
    public float burstDrag = 3.2f;
    public float burstDuration = 0.32f;
    public float homingRampTime = 0.45f;
    [Tooltip("Extra closing speed so fast rolls never outrun orbs")]
    public float maxClosingSpeed = 45f;
    public float absorbEaseDuration = 0.16f;

    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    static readonly int GlowAmountId = Shader.PropertyToID("_GlowAmount");
    static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
    static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    static Material sharedOrbMaterial;

    class OrbInstance
    {
        public GameObject go;
        public Transform transform;
        public MeshRenderer meshRenderer;
        public TrailRenderer trail;
        public Vector3 velocity;
        public Vector3 swirlAxis;
        public float baseScale;
        public bool absorbing;
        public float absorbTimer;
        public Vector3 absorbStartOffset;
    }

    [SerializeField, HideInInspector] Vector3 fullLocalPos;
    [SerializeField, HideInInspector] Vector3 fullLocalScale = Vector3.one;
    [SerializeField, HideInInspector] bool fullCaptured;

    Vector3 startLocalPos;
    float phase;
    Rigidbody rb;
    MaterialPropertyBlock block;
    Renderer[] allRenderers;
    readonly List<Material> runtimeMaterials = new List<Material>();
    bool collected;

    public float ChargePercent => chargePercent;

    void Awake()
    {
        startLocalPos = transform.localPosition;
        phase = Random.value * Mathf.PI * 2f;

        allRenderers = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
        ApplyFill();
        SetupPhysics();
    }

    void OnDestroy()
    {
        foreach (Material m in runtimeMaterials)
            if (m != null) Destroy(m);
        runtimeMaterials.Clear();
    }

    void SetupPhysics()
    {
        rb = GetComponent<Rigidbody>();

        if (!levitate && !rotate)
        {
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.mass = physicsMass;
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
        else if (rb != null)
        {
            rb.isKinematic = true;
        }
    }

    void OnValidate()
    {
        ApplyFill();
    }

    void ApplyFill()
    {
        if (inner == null) return;

        if (!fullCaptured)
        {
            fullLocalPos = inner.localPosition;
            fullLocalScale = inner.localScale;
            fullCaptured = true;
        }

        float fill = Mathf.Clamp01(chargePercent / 100f);
        Vector3 s = fullLocalScale;
        s.z *= Mathf.Max(fill, minFillScale);
        inner.localScale = s;

        Vector3 pos = fullLocalPos;
        if (inner.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
        {
            float shift = mf.sharedMesh.bounds.min.z * (fullLocalScale.z - s.z);
            pos += inner.localRotation * new Vector3(0f, 0f, shift);
        }
        inner.localPosition = pos;

        if (glowRenderer != null)
            glowRenderer.enabled = fill > 0f;
    }

    public float Collect()
    {
        if (collected) return 0f;
        collected = true;

        if (pickupSound != null)
        {
            SoundFX.Play(pickupSound, pickupVolume);
        }

        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        Player player = FindFirstObjectByType<Player>();
        StartCoroutine(CollectSequence(player != null ? player.transform : null));
        return chargePercent;
    }

    Color GetSaturatedHdrBlue()
    {
        float peak = Mathf.Max(glowColor.r, glowColor.g, glowColor.b);
        Color normalized = peak > 0.0001f ? glowColor / peak : new Color(0.1f, 0.6f, 1f);
        return normalized * surgeIntensity;
    }

    void SwapToPickupMaterials()
    {
        Color hdrBlue = GetSaturatedHdrBlue();

        foreach (Renderer r in allRenderers)
        {
            if (r == null) continue;
            r.SetPropertyBlock(null);

            float noiseScale = dissolveDetail / Mathf.Max(r.localBounds.size.magnitude, 0.001f);
            Material[] originals = r.sharedMaterials;
            Material[] replacements = new Material[originals.Length];

            for (int i = 0; i < originals.Length; i++)
            {
                Material orig = originals[i];
                if (orig == null) continue;

                Material swap = new Material(pickupDissolveShader);
                if (orig.HasProperty(BaseMapId)) swap.SetTexture(BaseMapId, orig.GetTexture(BaseMapId));
                if (orig.HasProperty(BaseColorId)) swap.SetColor(BaseColorId, orig.GetColor(BaseColorId));

                swap.SetColor(GlowColorId, hdrBlue);
                swap.SetFloat(GlowAmountId, 0f);
                swap.SetFloat(DissolveId, 0f);
                swap.SetFloat(NoiseScaleId, noiseScale);

                runtimeMaterials.Add(swap);
                replacements[i] = swap;
            }

            r.sharedMaterials = replacements;
        }
    }

    List<OrbInstance> SpawnOrbs(Vector3 origin, float trailDuration)
    {
        List<OrbInstance> orbs = new List<OrbInstance>(orbCount);
        Material orbMat = GetOrbMaterial();
        float goldenAngle = Mathf.PI * (3f - Mathf.Sqrt(5f));
        float spinOffset = Random.Range(0f, Mathf.PI * 2f);

        for (int i = 0; i < orbCount; i++)
        {
            float y = 1f - (2f * (i + 0.5f) / Mathf.Max(orbCount, 1));
            float radiusAtY = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            float theta = i * goldenAngle + spinOffset;

            Vector3 dir = new Vector3(Mathf.Cos(theta) * radiusAtY, y, Mathf.Sin(theta) * radiusAtY);
            dir = (dir + Random.insideUnitSphere * 0.22f).normalized;

            GameObject orbGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orbGO.name = "EnergyOrb";
            Destroy(orbGO.GetComponent<Collider>());

            MeshRenderer mr = orbGO.GetComponent<MeshRenderer>();
            mr.sharedMaterial = orbMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            TrailRenderer trail = orbGO.AddComponent<TrailRenderer>();
            trail.sharedMaterial = orbMat;
            trail.time = trailDuration;
            trail.startWidth = orbSize * 0.85f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.04f;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;

            float scale = orbSize * Random.Range(0.8f, 1.2f);
            orbGO.transform.position = origin + dir * 0.2f;
            orbGO.transform.localScale = Vector3.one * scale;

            orbs.Add(new OrbInstance
            {
                go = orbGO,
                transform = orbGO.transform,
                meshRenderer = mr,
                trail = trail,
                velocity = dir * burstSpeed * Random.Range(0.85f, 1.15f),
                swirlAxis = Random.onUnitSphere,
                baseScale = scale
            });
        }

        return orbs;
    }

    IEnumerator CollectSequence(Transform target)
    {
        SwapToPickupMaterials();

        Rigidbody targetRb = target != null ? target.GetComponent<Rigidbody>() : null;
        PlayerEnergyGlow playerGlow = null;
        if (target != null && !target.TryGetComponent(out playerGlow))
            playerGlow = target.gameObject.AddComponent<PlayerEnergyGlow>();

        Vector3 baseScale = transform.localScale;
        Vector3 origin = transform.position;

        float minOrbY = origin.y - 0.4f;
        if (Physics.Raycast(origin + Vector3.up * 0.2f, Vector3.down, out RaycastHit floorHit, 3f))
            minOrbY = floorHit.point.y + orbSize * 0.5f;

        float t = 0f;
        while (t < glowSurgeDuration)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / Mathf.Max(glowSurgeDuration, 0.001f));
            float eased = 1f - (1f - u) * (1f - u);

            UpdatePickupMaterials(eased, 0f);
            transform.localScale = Vector3.Lerp(baseScale, baseScale * 1.18f, eased);

            yield return null;
        }
        UpdatePickupMaterials(1f, 0f);

        const float trailDuration = 0.18f;
        const float maxSafetyTime = 5f;
        List<OrbInstance> orbs = SpawnOrbs(origin, trailDuration);
        float elapsed = 0f;

        while (elapsed < maxSafetyTime && (orbs.Count > 0 || elapsed < dissolveDuration))
        {
            float dt = Time.deltaTime;
            elapsed += dt;

            if (elapsed <= dissolveDuration + dt)
            {
                float d = Mathf.Clamp01(elapsed / Mathf.Max(dissolveDuration, 0.001f));
                UpdatePickupMaterials(1f, d);

                if (d >= 1f)
                {
                    foreach (Renderer r in allRenderers)
                        if (r != null) r.enabled = false;
                }
            }

            Vector3 goal = target != null ? target.position + Vector3.up * 0.45f : origin;
            float playerSpeed = targetRb != null ? targetRb.linearVelocity.magnitude : 0f;
            bool inBurstPhase = elapsed < burstDuration;
            float homingU = Mathf.Clamp01((elapsed - burstDuration) / Mathf.Max(homingRampTime, 0.001f));

            for (int i = orbs.Count - 1; i >= 0; i--)
            {
                OrbInstance orb = orbs[i];
                if (orb.go == null)
                {
                    orbs.RemoveAt(i);
                    continue;
                }

                if (orb.absorbing)
                {
                    orb.absorbTimer += dt;
                    float easeU = Mathf.Clamp01(orb.absorbTimer / Mathf.Max(absorbEaseDuration, 0.001f));
                    float smooth = Mathf.SmoothStep(0f, 1f, easeU);

                    orb.transform.position = goal + Vector3.Lerp(orb.absorbStartOffset, Vector3.zero, smooth);
                    orb.transform.localScale = Vector3.one * (orb.baseScale * (1f - smooth));
                    if (orb.trail != null) orb.trail.widthMultiplier = 1f - smooth;

                    if (easeU >= 1f)
                    {
                        if (orb.meshRenderer != null) orb.meshRenderer.enabled = false;
                        if (orb.trail != null) orb.trail.emitting = false;
                    }

                    if (orb.absorbTimer >= absorbEaseDuration + trailDuration * 0.65f)
                    {
                        Destroy(orb.go);
                        orbs.RemoveAt(i);
                    }
                    continue;
                }

                if (inBurstPhase)
                {
                    orb.velocity *= Mathf.Exp(-burstDrag * dt);
                    orb.transform.position += orb.velocity * dt;

                    if (orb.transform.position.y < minOrbY && orb.velocity.y < 0f)
                    {
                        Vector3 p = orb.transform.position;
                        p.y = minOrbY;
                        orb.transform.position = p;
                        orb.velocity.y = -orb.velocity.y * 0.5f;
                    }
                }
                else
                {
                    Vector3 prevPos = orb.transform.position;
                    Vector3 toGoal = goal - prevPos;
                    float dist = toGoal.magnitude;
                    Vector3 dirToGoal = dist > 0.001f ? toGoal / dist : Vector3.up;

                    float targetSpeed = playerSpeed + Mathf.Lerp(10f, maxClosingSpeed, homingU * homingU);
                    Vector3 swirl = Vector3.Cross(dirToGoal, orb.swirlAxis) * (1f - homingU) * 6f;
                    Vector3 desiredVel = dirToGoal * targetSpeed + swirl;

                    float steerRate = Mathf.Lerp(6f, 28f, homingU * homingU);
                    orb.velocity = Vector3.Lerp(orb.velocity, desiredVel, 1f - Mathf.Exp(-steerRate * dt));
                    orb.transform.position = prevPos + orb.velocity * dt;

                    Vector3 step = orb.transform.position - prevPos;
                    float stepLenSq = step.sqrMagnitude;
                    float proj = stepLenSq > 0.000001f ? Mathf.Clamp01(Vector3.Dot(goal - prevPos, step) / stepLenSq) : 0f;
                    Vector3 closestPoint = prevPos + step * proj;

                    if (Vector3.Distance(closestPoint, goal) <= 0.55f)
                    {
                        orb.absorbing = true;
                        orb.absorbTimer = 0f;
                        orb.absorbStartOffset = closestPoint - goal;

                        if (playerGlow != null)
                            playerGlow.AddOrbPulse(glowColor);
                    }
                }
            }

            yield return null;
        }

        foreach (OrbInstance orb in orbs)
            if (orb.go != null) Destroy(orb.go);

        Destroy(gameObject);
    }

    void UpdatePickupMaterials(float glowAmount, float dissolveAmount)
    {
        foreach (Material m in runtimeMaterials)
        {
            if (m == null) continue;
            m.SetFloat(GlowAmountId, glowAmount);
            m.SetFloat(DissolveId, dissolveAmount);
        }
    }

    Material GetOrbMaterial()
    {
        if (sharedOrbMaterial == null)
        {
            sharedOrbMaterial = new Material(pickupDissolveShader);
            Color hdrBlue = GetSaturatedHdrBlue();
            sharedOrbMaterial.SetColor(BaseColorId, hdrBlue);
            sharedOrbMaterial.SetColor(GlowColorId, hdrBlue);
            sharedOrbMaterial.SetFloat(GlowAmountId, 1f);
            sharedOrbMaterial.SetFloat(DissolveId, 0f);
        }
        return sharedOrbMaterial;
    }

    public void SetChargePercent(float percent)
    {
        chargePercent = Mathf.Clamp(percent, 0f, 100f);
        ApplyFill();
    }

    void Update()
    {
        if (collected) return;

        float t = Time.time;

        if (levitate)
        {
            float offset = 0.5f + Mathf.Sin(t * bobFrequency * Mathf.PI * 2f + phase) * bobAmplitude;
            transform.localPosition = startLocalPos + Vector3.up * offset;
        }

        if (rotate)
            transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f);

        float pulse = 0.5f + 0.5f * Mathf.Sin(t * pulseFrequency * Mathf.PI * 2f + phase);

        if (glowRenderer != null && materialIndex >= 0 && materialIndex < glowRenderer.sharedMaterials.Length)
        {
            block ??= new MaterialPropertyBlock();
            float intensity = Mathf.Lerp(minIntensity, maxIntensity, pulse);
            glowRenderer.GetPropertyBlock(block, materialIndex);
            block.SetColor(EmissionColorId, glowColor * intensity);
            glowRenderer.SetPropertyBlock(block, materialIndex);
        }
    }
}