using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

// One of the Eye's Phase 2 platforms (SceneBoss2 > EyeSafePlatforms). The
// platforms themselves are tiles of PlatformsPhase2 (that's what gives the
// collision); this marker just sits on top of one of them and:
// - finds that platform's tiles (within searchSize of this object) and
//   builds a copy of each one with the white-flash shader, used for the
//   Warden-style glow that marks it as safe for the next crystal burst;
// - defines the safe zone: the platform's width, from its top surface up
//   to safeHeight above it. EyeAI's burst hurts the player unless they're
//   inside the zone of a glowing platform.
public class EyeSafePlatform : MonoBehaviour
{
    [SerializeField] private Tilemap platformTilemap; // PlatformsPhase2
    // Area searched for this platform's tiles, centred on this object.
    [SerializeField] private Vector2 searchSize = new Vector2(8f, 2f);
    // How high above the platform's surface still counts as "on it" (jumps
    // included).
    [SerializeField] private float safeHeight = 4f;

    private readonly List<SpriteRenderer> overlays = new List<SpriteRenderer>();
    private Light2D glowLight;
    private Bounds platformBounds;
    private bool hasBounds;

    // Glow state, driven by EyeAI.
    private bool glowing;
    private float glowStartTime;
    private Color glowColor;
    private float glowLightIntensity;

    public Tilemap Tilemap => platformTilemap;
    public float SurfaceY => Built().hasBounds ? platformBounds.max.y : transform.position.y;
    public float BottomY => Built().hasBounds ? platformBounds.min.y : transform.position.y - 0.5f;
    public float MinX => Built().hasBounds ? platformBounds.min.x : transform.position.x - searchSize.x * 0.5f;
    public float MaxX => Built().hasBounds ? platformBounds.max.x : transform.position.x + searchSize.x * 0.5f;

    // Built the first time it's needed, not in Start: PlatformsPhase2 stays
    // inactive until the player reaches the Phase 2 floor.
    private bool built;

    private void EnsureBuilt()
    {
        if (built) return;
        built = true;
        BuildOverlays();
    }

    private EyeSafePlatform Built()
    {
        EnsureBuilt();
        return this;
    }

    // True if the player's collider overlaps this platform's safe zone.
    public bool Contains(Bounds playerBounds)
    {
        EnsureBuilt();
        Rect zone = new Rect(MinX, SurfaceY - 0.3f, MaxX - MinX, safeHeight + 0.3f);
        Rect player = new Rect(playerBounds.min.x, playerBounds.min.y, playerBounds.size.x, playerBounds.size.y);
        return zone.Overlaps(player);
    }

    public void StartGlow(Color color, float lightIntensity, float lightRadius)
    {
        EnsureBuilt();
        glowing = true;
        glowStartTime = Time.time;
        glowColor = color;
        glowLightIntensity = lightIntensity;

        if (glowLight != null)
        {
            glowLight.color = color;
            glowLight.pointLightOuterRadius = Mathf.Max(lightRadius, (MaxX - MinX) * 0.75f);
        }
    }

    public void StopGlow()
    {
        glowing = false;
        Apply(0f);
    }

    private void Update()
    {
        if (!glowing) return;

        // Same profile as the Warden's spear glow to start with (a quick
        // flash that swells, 0.4 s), then it stays lit and pulses until
        // the burst.
        float t = Time.time - glowStartTime;
        float strength;
        if (t < 0.1f) strength = t / 0.1f;
        else if (t < 0.4f) strength = Mathf.Lerp(1f, 0.55f, (t - 0.1f) / 0.3f);
        else strength = 0.55f + 0.2f * Mathf.Sin((t - 0.4f) * 8f);

        Apply(strength);
    }

    private void Apply(float strength)
    {
        foreach (SpriteRenderer overlay in overlays)
        {
            if (overlay == null) continue;
            overlay.enabled = strength > 0f;
            overlay.color = new Color(glowColor.r, glowColor.g, glowColor.b, 0.9f * strength);
        }

        if (glowLight != null)
        {
            glowLight.enabled = strength > 0f;
            glowLight.intensity = glowLightIntensity * strength;
        }
    }

    private void BuildOverlays()
    {
        if (platformTilemap == null) return;

        Shader flashShader = Shader.Find("Custom/2D/Sprite-WhiteFlash");
        TilemapRenderer tilemapRenderer = platformTilemap.GetComponent<TilemapRenderer>();

        Vector2 centre = transform.position;
        Vector3Int min = platformTilemap.WorldToCell(centre - searchSize * 0.5f);
        Vector3Int max = platformTilemap.WorldToCell(centre + searchSize * 0.5f);

        for (int x = min.x; x <= max.x; x++)
        {
            for (int y = min.y; y <= max.y; y++)
            {
                Vector3Int cell = new Vector3Int(x, y, 0);
                Sprite sprite = platformTilemap.GetSprite(cell);
                if (sprite == null) continue;

                Vector3 position = platformTilemap.GetCellCenterWorld(cell);
                Matrix4x4 tileMatrix = platformTilemap.GetTransformMatrix(cell);

                GameObject overlayObject = new GameObject("Glow");
                overlayObject.transform.SetParent(transform, false);
                overlayObject.transform.position = position + (Vector3)tileMatrix.GetColumn(3);
                overlayObject.transform.rotation = tileMatrix.rotation;
                overlayObject.transform.localScale = tileMatrix.lossyScale;

                SpriteRenderer overlay = overlayObject.AddComponent<SpriteRenderer>();
                overlay.sprite = sprite;
                if (flashShader != null) overlay.material = new Material(flashShader);
                if (tilemapRenderer != null)
                {
                    overlay.sortingLayerID = tilemapRenderer.sortingLayerID;
                    overlay.sortingOrder = tilemapRenderer.sortingOrder + 1;
                }
                // Read before disabling it (a disabled renderer has no bounds).
                if (!hasBounds) { platformBounds = overlay.bounds; hasBounds = true; }
                else platformBounds.Encapsulate(overlay.bounds);

                overlay.enabled = false;
                overlays.Add(overlay);
            }
        }

        GameObject lightObject = new GameObject("GlowLight");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.position = hasBounds ? platformBounds.center : transform.position;
        glowLight = lightObject.AddComponent<Light2D>();
        glowLight.lightType = Light2D.LightType.Point;
        glowLight.pointLightInnerRadius = 0f;
        glowLight.enabled = false;

        if (!hasBounds)
        {
            Debug.LogWarning($"EyeSafePlatform '{name}': no tiles of {platformTilemap.name} within {searchSize} of it.");
        }
    }

    // =========================
    // DEBUG
    // =========================
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.6f, 1f, 0.95f, 0.8f);
        if (hasBounds)
        {
            Vector3 zoneCentre = new Vector3((MinX + MaxX) * 0.5f, SurfaceY + safeHeight * 0.5f, 0f);
            Gizmos.DrawWireCube(zoneCentre, new Vector3(MaxX - MinX, safeHeight, 0f));
        }
        else
        {
            Gizmos.DrawWireCube(transform.position, searchSize);
        }
    }
}
