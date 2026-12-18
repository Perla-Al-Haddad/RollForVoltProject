using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public class LevelExit : MonoBehaviour
{
    [Tooltip("Leave empty to load next scene")]
    public string targetSceneName = "";

    [Header("Exit VFX")]
    [Tooltip("Custom/URP/MatrixDissolve shader")]
    public Shader matrixDissolveShader;
    [ColorUsage(false, true)]
    public Color matrixColor = new Color(0.08f, 3.8f, 0.35f, 1f);
    [ColorUsage(false, true)]
    public Color edgeCoreColor = new Color(0.75f, 5.0f, 0.85f, 1f);
    public float digitizeDuration = 0.45f;
    public float dissolveDuration = 0.80f;
    public float postVanishDelay = 0.20f;
    [Tooltip("Number of rising green data cubes")]
    public int dataMoteCount = 18;

    static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int MatrixColorId = Shader.PropertyToID("_MatrixColor");
    static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    static readonly int MatrixBlendId = Shader.PropertyToID("_MatrixBlend");
    static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    static readonly int BoundsMinId = Shader.PropertyToID("_BoundsMin");
    static readonly int BoundsSizeId = Shader.PropertyToID("_BoundsSize");
    static readonly int RootWorldToLocalId = Shader.PropertyToID("_RootWorldToLocal");

    readonly List<Material> runtimeMaterials = new List<Material>();
    bool triggered;

    void OnDestroy()
    {
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null)
                Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials.Clear();
    }

    void OnTriggerEnter(Collider other)
    {
        if (triggered) return;

        Player player = other.GetComponentInParent<Player>();
        if (player == null || player.IsDead) return;

        triggered = true;
        Time.timeScale = 1f;
        StartCoroutine(ExitSequence(player));
    }

    Shader ResolveShader()
    {
        if (matrixDissolveShader != null) return matrixDissolveShader;
        matrixDissolveShader = Shader.Find("Custom/URP/MatrixDissolve");
        return matrixDissolveShader;
    }

    IEnumerator ExitSequence(Player player)
    {
        player.enabled = false;
        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        Transform playerRoot = player.transform;
        Renderer[] renderers = playerRoot.GetComponentsInChildren<Renderer>(true);

        Bounds rootBounds = new Bounds(Vector3.zero, Vector3.one * 0.5f);
        bool hasBounds = false;
        foreach (Renderer r in renderers)
        {
            if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
            Bounds wb = r.bounds;
            Vector3 localCenter = playerRoot.InverseTransformPoint(wb.center);
            Vector3 localSize = new Vector3(
                wb.size.x / Mathf.Max(Mathf.Abs(playerRoot.lossyScale.x), 0.001f),
                wb.size.y / Mathf.Max(Mathf.Abs(playerRoot.lossyScale.y), 0.001f),
                wb.size.z / Mathf.Max(Mathf.Abs(playerRoot.lossyScale.z), 0.001f)
            );
            Bounds lb = new Bounds(localCenter, localSize);
            if (!hasBounds)
            {
                rootBounds = lb;
                hasBounds = true;
            }
            else
            {
                rootBounds.Encapsulate(lb);
            }
        }

        Shader shader = ResolveShader();
        Matrix4x4 rootW2L = playerRoot.worldToLocalMatrix;

        foreach (Renderer r in renderers)
        {
            if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;

            r.SetPropertyBlock(null);
            r.shadowCastingMode = ShadowCastingMode.Off;

            Material[] originals = r.sharedMaterials;
            Material[] replacements = new Material[originals.Length];

            for (int i = 0; i < originals.Length; i++)
            {
                Material orig = originals[i];
                if (orig == null) continue;

                Material swap = new Material(shader);
                if (orig.HasProperty(BaseMapId))
                    swap.SetTexture(BaseMapId, orig.GetTexture(BaseMapId));
                if (orig.HasProperty(BaseColorId))
                    swap.SetColor(BaseColorId, orig.GetColor(BaseColorId));

                swap.SetColor(MatrixColorId, matrixColor);
                swap.SetColor(CoreColorId, edgeCoreColor);
                swap.SetFloat(MatrixBlendId, 0f);
                swap.SetFloat(DissolveId, 0f);
                swap.SetVector(BoundsMinId, rootBounds.min);
                swap.SetVector(BoundsSizeId, rootBounds.size);
                swap.SetMatrix(RootWorldToLocalId, rootW2L);

                runtimeMaterials.Add(swap);
                replacements[i] = swap;
            }

            r.sharedMaterials = replacements;
        }

        Light exitLight = GetComponentInChildren<Light>();
        float startLightIntensity = exitLight != null ? exitLight.intensity : 0f;

        float t = 0f;
        while (t < digitizeDuration)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / Mathf.Max(digitizeDuration, 0.001f));
            float eased = u * u * (3f - 2f * u);

            for (int i = 0; i < runtimeMaterials.Count; i++)
            {
                runtimeMaterials[i].SetFloat(MatrixBlendId, eased);
                runtimeMaterials[i].SetMatrix(RootWorldToLocalId, playerRoot.worldToLocalMatrix);
            }

            if (exitLight != null)
                exitLight.intensity = Mathf.Lerp(startLightIntensity, startLightIntensity + 4f, eased);

            yield return null;
        }

        Material moteMat = new Material(shader);
        moteMat.SetColor(MatrixColorId, edgeCoreColor);
        moteMat.SetColor(CoreColorId, edgeCoreColor);
        moteMat.SetFloat(MatrixBlendId, 1f);
        moteMat.SetFloat(DissolveId, 0f);
        runtimeMaterials.Add(moteMat);

        List<Transform> motes = new List<Transform>(dataMoteCount);
        List<float> moteSpeeds = new List<float>(dataMoteCount);
        List<float> moteScales = new List<float>(dataMoteCount);

        Vector3 worldCenter = playerRoot.TransformPoint(rootBounds.center);
        for (int i = 0; i < dataMoteCount; i++)
        {
            GameObject mote = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mote.name = "MatrixMote";
            Destroy(mote.GetComponent<Collider>());

            MeshRenderer mr = mote.GetComponent<MeshRenderer>();
            mr.sharedMaterial = moteMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Vector2 circle = Random.insideUnitCircle * 0.65f;
            float startY = worldCenter.y + Random.Range(-0.35f, 0.55f);
            mote.transform.position = new Vector3(worldCenter.x + circle.x, startY, worldCenter.z + circle.y);

            float size = Random.Range(0.04f, 0.09f);
            mote.transform.localScale = new Vector3(size, size * Random.Range(1.5f, 3.2f), size);

            motes.Add(mote.transform);
            moteSpeeds.Add(Random.Range(1.6f, 3.4f));
            moteScales.Add(size);
        }

        t = 0f;
        while (t < dissolveDuration)
        {
            float dt = Time.deltaTime;
            t += dt;
            float u = Mathf.Clamp01(t / Mathf.Max(dissolveDuration, 0.001f));

            for (int i = 0; i < runtimeMaterials.Count - 1; i++)
            {
                runtimeMaterials[i].SetFloat(DissolveId, u);
                runtimeMaterials[i].SetMatrix(RootWorldToLocalId, playerRoot.worldToLocalMatrix);
            }

            if (exitLight != null)
                exitLight.intensity = Mathf.Lerp(startLightIntensity + 4f, startLightIntensity, u);

            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] == null) continue;
                motes[i].position += Vector3.up * (moteSpeeds[i] * dt);
                float fade = 1f - Mathf.SmoothStep(0.55f, 1f, u);
                Vector3 s = motes[i].localScale;
                motes[i].localScale = new Vector3(moteScales[i] * fade, s.y * fade, moteScales[i] * fade);
            }

            yield return null;
        }

        foreach (Renderer r in renderers)
        {
            if (r != null) r.enabled = false;
        }

        for (int i = 0; i < motes.Count; i++)
        {
            if (motes[i] != null) Destroy(motes[i].gameObject);
        }

        if (postVanishDelay > 0f)
            yield return new WaitForSeconds(postVanishDelay);

        LoadNextLevel();
    }

    void LoadNextLevel()
    {
        if (!string.IsNullOrWhiteSpace(targetSceneName))
        {
            SceneManager.LoadScene(targetSceneName);
            return;
        }

        int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;
        if (nextIndex < SceneManager.sceneCountInBuildSettings)
        {
            SceneManager.LoadScene(nextIndex);
        }
        else
        {
            SceneManager.LoadScene(0);
        }
    }
}