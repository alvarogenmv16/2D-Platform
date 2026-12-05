using UnityEngine;
using UnityEngine.Rendering.Universal;

// Purple protective aura shown around the Eye while it can't be hurt (its
// Phase 2 ascension). Built entirely from code - no art, no scene setup:
// EyeAI adds it at runtime and calls Show()/Hide().
//
// Three layers, all centred on the Eye's sprite:
// - Glow: soft purple halo drawn behind the Eye.
// - Bubble: a ring with a faint fill drawn in front, the "shield".
// - Light2D: tints the surroundings so it reads in the dark room.
// It fades in/out and keeps pulsing gently while shown.
public class EyeShieldAura : MonoBehaviour
{
    private static Sprite glowSprite;
    private static Sprite bubbleSprite;
    private const int TextureSize = 128;

    private SpriteRenderer target;
    private SpriteRenderer glow;
    private SpriteRenderer bubble;
    private Light2D auraLight;

    private Color color = new Color(0.72f, 0.3f, 1f);
    private float sizeMultiplier = 1.5f; // aura diameter vs the Eye's sprite
    private float lightIntensity = 1.4f;
    private float fadeTime = 0.35f;
    private float pulseSpeed = 3f;
    private float pulseAmount = 0.06f;

    private float visibility; // 0 hidden .. 1 fully shown
    private bool shown;
    private float diameter;

    // target: the Eye's SpriteRenderer, to size and sort against.
    public void Init(SpriteRenderer targetRenderer, Material material, Color auraColor, float size, float intensity)
    {
        target = targetRenderer;
        color = auraColor;
        sizeMultiplier = size;
        lightIntensity = intensity;

        BuildSprites();

        if (material == null)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (unlit != null) material = new Material(unlit);
            else if (target != null) material = target.sharedMaterial;
        }

        glow = CreateLayer("ShieldGlow", glowSprite, material, -1);
        bubble = CreateLayer("ShieldBubble", bubbleSprite, material, 1);

        GameObject lightObject = new GameObject("ShieldLight");
        lightObject.transform.SetParent(transform, false);
        auraLight = lightObject.AddComponent<Light2D>();
        auraLight.lightType = Light2D.LightType.Point;
        auraLight.color = color;
        auraLight.pointLightInnerRadius = 0f;

        Apply();
    }

    public void Show() => shown = true;
    public void Hide() => shown = false;

    // Gone straight away (e.g. the Eye died while protected).
    public void HideNow()
    {
        shown = false;
        visibility = 0f;
        Apply();
    }

    private void LateUpdate()
    {
        float goal = shown ? 1f : 0f;
        if (visibility != goal || visibility > 0f)
        {
            visibility = Mathf.MoveTowards(visibility, goal, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
            Apply();
        }
    }

    private void Apply()
    {
        if (target == null) return;

        // Follows the sprite's visible centre (the Eye bobs and animates).
        Bounds bounds = target.bounds;
        if (visibility > 0f || diameter <= 0f)
        {
            diameter = Mathf.Max(bounds.size.x, bounds.size.y) * sizeMultiplier;
        }

        float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
        float grow = Mathf.Lerp(0.8f, 1f, visibility); // pops out slightly as it appears
        float size = diameter * pulse * grow;

        foreach (SpriteRenderer layer in new[] { glow, bubble })
        {
            if (layer == null) continue;

            layer.enabled = visibility > 0f;
            layer.transform.position = new Vector3(bounds.center.x, bounds.center.y, layer.transform.position.z);
            Vector3 parentScale = layer.transform.parent.lossyScale;
            layer.transform.localScale = new Vector3(size / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)), size / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);
            layer.sortingLayerID = target.sortingLayerID;
        }

        if (glow != null) glow.color = new Color(color.r, color.g, color.b, 0.75f * visibility);
        if (bubble != null) bubble.color = new Color(Mathf.Lerp(color.r, 1f, 0.35f), Mathf.Lerp(color.g, 1f, 0.35f), color.b, visibility * (0.85f + Mathf.Sin(Time.time * pulseSpeed * 1.7f) * 0.15f));

        if (auraLight != null)
        {
            auraLight.enabled = visibility > 0f;
            auraLight.transform.position = new Vector3(bounds.center.x, bounds.center.y, auraLight.transform.position.z);
            auraLight.pointLightOuterRadius = Mathf.Max(0.5f, size * 0.9f);
            auraLight.intensity = lightIntensity * visibility * pulse;
        }
    }

    private SpriteRenderer CreateLayer(string layerName, Sprite sprite, Material material, int orderOffset)
    {
        GameObject layerObject = new GameObject(layerName);
        layerObject.transform.SetParent(transform, false);

        SpriteRenderer layer = layerObject.AddComponent<SpriteRenderer>();
        layer.sprite = sprite;
        if (material != null) layer.sharedMaterial = material;
        if (target != null)
        {
            layer.sortingLayerID = target.sortingLayerID;
            layer.sortingOrder = target.sortingOrder + orderOffset;
        }
        layer.enabled = false;
        return layer;
    }

    // Both sprites are white, 1 unit wide (pixels per unit = texture size),
    // and coloured through SpriteRenderer.color.
    private static void BuildSprites()
    {
        if (glowSprite != null && bubbleSprite != null) return;

        Texture2D glowTexture = NewTexture();
        Texture2D bubbleTexture = NewTexture();
        float half = TextureSize * 0.5f;

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy); // 0 centre .. 1 edge

                // Glow: soft falloff to nothing at the edge.
                float g = Mathf.Clamp01(1f - r);
                glowTexture.SetPixel(x, y, new Color(1f, 1f, 1f, g * g));

                // Bubble: bright thin rim near the edge + faint inner fill.
                float rim = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.05f, 2f));
                float fill = r < 0.86f ? 0.12f + 0.1f * r : 0f;
                float a = r > 1f ? 0f : Mathf.Clamp01(rim + fill);
                bubbleTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        glowTexture.Apply();
        bubbleTexture.Apply();

        Rect rect = new Rect(0, 0, TextureSize, TextureSize);
        Vector2 pivot = new Vector2(0.5f, 0.5f);
        glowSprite = Sprite.Create(glowTexture, rect, pivot, TextureSize);
        bubbleSprite = Sprite.Create(bubbleTexture, rect, pivot, TextureSize);
    }

    private static Texture2D NewTexture()
    {
        Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        return texture;
    }
}
