using UnityEngine;

public class FogFollower : MonoBehaviour
{
    [Header("Target")]
    public Transform target;
    public float heightOffset = 1.5f;

    [Header("Fog of War")]
    public Color smokeColor = new Color(0.55f, 0.58f, 0.62f, 1f);
    public float clearRadius = 7f;
    public float sightEdgeRadius = 18f;

    ParticleSystem ps;

    void Awake()
    {
        ps = GetComponent<ParticleSystem>();

        if (target == null)
        {
            Player player = FindFirstObjectByType<Player>();
            if (player != null) target = player.transform;
        }

        ApplyFogSettings();
    }

    void OnValidate()
    {
        clearRadius = Mathf.Max(1f, clearRadius);
        sightEdgeRadius = Mathf.Max(clearRadius + 1f, sightEdgeRadius);
        ApplyFogSettings();
    }

    void LateUpdate()
    {
        if (target == null) return;
        transform.position = target.position + Vector3.up * heightOffset;
    }

    public void ApplyFogSettings()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = smokeColor;
        RenderSettings.fogStartDistance = clearRadius;
        RenderSettings.fogEndDistance = sightEdgeRadius;

        if (ps == null) ps = GetComponent<ParticleSystem>();
        if (ps != null)
        {
            var main = ps.main;
            main.startColor = new Color(smokeColor.r, smokeColor.g, smokeColor.b, 0.7f);

            var shape = ps.shape;
            shape.radius = Mathf.Lerp(clearRadius, sightEdgeRadius, 0.45f);
        }
    }
}
