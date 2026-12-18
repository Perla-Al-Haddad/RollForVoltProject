using UnityEngine;
using UnityEngine.UI;

public class LifeBarUI : MonoBehaviour
{
    public Player player;

    [Header("UI")]
    public RectTransform solidRect;
    public RectTransform previewRect;
    public Image solidImage;
    public Image previewImage;
    public Image glowImage;

    [Header("Colors")]
    public Color fillColor = new Color(0.2f, 0.75f, 1f, 1f);
    public Color lowColor = new Color(1f, 0.3f, 0.2f, 1f);
    [Range(0f, 1f)] public float lowThreshold = 0.25f;
    [Tooltip("Charge cost preview opacity")]
    [Range(0f, 1f)] public float previewOpacity = 0.4f;

    [Header("Glow")]
    [Range(0f, 1f)] public float glowMaxAlpha = 0.65f;
    [Tooltip("Fill brightness boost while draining")]
    [Range(0f, 1f)] public float fillBrighten = 0.35f;
    public float glowFadeInSpeed = 10f;
    public float glowFadeOutSpeed = 4f;

    [Header("Animation")]
    [Tooltip("Fill speed")]
    public float fillSpeed = 2f;

    Texture2D glowTexture;
    Sprite generatedGlowSprite;

    float shownLife;
    float prevLife = -1f;
    float drainHoldTimer;
    float glowAmount;

    void Awake()
    {
        if (solidImage == null && solidRect != null)
            solidImage = solidRect.GetComponent<Image>();

        if (previewImage == null && previewRect != null)
            previewImage = previewRect.GetComponent<Image>();

        if (glowImage != null)
        {
            if (glowImage.sprite == null)
            {
                generatedGlowSprite = CreateGlowSprite();
                glowImage.sprite = generatedGlowSprite;
                glowImage.type = Image.Type.Sliced;
            }
            glowImage.color = new Color(fillColor.r, fillColor.g, fillColor.b, 0f);
        }
    }

    void OnDestroy()
    {
        if (generatedGlowSprite != null) Destroy(generatedGlowSprite);
        if (glowTexture != null) Destroy(glowTexture);
    }

    Sprite CreateGlowSprite()
    {
        const int size = 64;
        const int borderPx = 16;
        const int innerMax = size - borderPx - 1;

        glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float dy = Mathf.Max(0f, Mathf.Max(borderPx - y, y - innerMax));
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(borderPx - x, x - innerMax));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = 0f;
                if (dx > 0f || dy > 0f)
                {
                    float t = Mathf.Clamp01(dist / borderPx);
                    alpha = (1f - t) * (1f - t);
                }

                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        glowTexture.SetPixels(pixels);
        glowTexture.Apply(false, true);

        return Sprite.Create(
            glowTexture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(borderPx, borderPx, borderPx, borderPx)
        );
    }

    static void SetRange(RectTransform rt, float from, float to)
    {
        if (rt == null) return;
        rt.anchorMin = new Vector2(0f, from);
        rt.anchorMax = new Vector2(1f, Mathf.Max(from, to));
    }

    void LateUpdate()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<Player>();
            if (player == null) return;
        }

        float max = Mathf.Max(player.maxLifeForce, 0.0001f);
        float life = Mathf.Clamp01(player.LifeForce / max);
        float cost = Mathf.Min(player.PendingChargeCost / max, life);

        if (prevLife < 0f) prevLife = life;

        if (life < prevLife - 0.0001f)
            drainHoldTimer = 0.2f;
        prevLife = life;

        if (drainHoldTimer > 0f)
            drainHoldTimer -= Time.deltaTime;

        float targetGlow = drainHoldTimer > 0f ? 1f : 0f;
        float glowSpeed = targetGlow > glowAmount ? glowFadeInSpeed : glowFadeOutSpeed;
        glowAmount = Mathf.MoveTowards(glowAmount, targetGlow, glowSpeed * Time.deltaTime);

        shownLife = life > shownLife
            ? Mathf.MoveTowards(shownLife, life, fillSpeed * Time.deltaTime)
            : life;

        float solidEnd = Mathf.Max(0f, shownLife - cost);

        SetRange(solidRect, 0f, solidEnd);
        SetRange(previewRect, solidEnd, shownLife);

        Color baseColor = shownLife <= lowThreshold ? lowColor : fillColor;
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 18f);
        float activeGlow = glowAmount * pulse;

        if (solidImage != null)
            solidImage.color = Color.Lerp(baseColor, Color.white, fillBrighten * activeGlow);

        if (previewImage != null)
            previewImage.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * previewOpacity);

        if (glowImage != null)
            glowImage.color = new Color(baseColor.r, baseColor.g, baseColor.b, glowMaxAlpha * activeGlow);
    }
}