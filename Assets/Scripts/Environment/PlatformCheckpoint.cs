using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Mid-level checkpoint for platforming sections (Prefabs/PlatformCheckpoint).
// Walking through it lights its rune - no button, no prompt - and from then
// on, in this scene:
// - a hazard hit (spikes...) bumps the player back here instead of to the
//   last ground they stood on, so a respawn can never land next to the
//   spike that just hit them;
// - dying reloads this scene and brings the player back here, instead of
//   to the last SavePoint.
//
// It is NOT a game save: nothing is written to disk, Continue from the menu
// still goes to the last SavePoint. It's forgotten when the player leaves
// the scene, rests at a SavePoint, or starts/continues/quits a game.
//
// order: checkpoints of a scene are numbered along the route (1, 2...). One
// only takes over if its order is >= the active one's, so dropping back down
// past an earlier checkpoint doesn't throw away the progress.
//
// Hierarchy:
// A PlatformCheckpointZoneEnd placed after the section switches the hazard
// bump-back back to normal (last ground stood on), so spikes further on in
// the level don't send the player all the way back here.
//
//   PlatformCheckpoint (root, pivot on the floor) - BoxCollider2D (trigger)
//     Visuals - SpriteRenderer (checkpoint_rune), floats above the floor
public class PlatformCheckpoint : MonoBehaviour
{
    [SerializeField] private int order = 1;
    // Where the player reappears, relative to this object (the floor).
    [SerializeField] private Vector2 spawnOffset = new Vector2(0f, 0.1f);

    [Header("Look")]
    [SerializeField] private SpriteRenderer rune;
    [SerializeField] private Color inactiveColor = new Color(0.45f, 0.4f, 0.55f, 0.6f);
    [SerializeField] private Color activeColor = Color.white;
    [SerializeField] private float bobHeight = 0.12f;
    [SerializeField] private float bobSpeed = 2f;
    [SerializeField] private float activatePulse = 0.35f; // extra scale right after lighting up

    [Header("Glow")]
    [SerializeField] private Color glowColor = new Color(0.75f, 0.35f, 1f);
    [SerializeField] private float inactiveIntensity = 0.15f;
    [SerializeField] private float activeIntensity = 1.2f;
    [SerializeField] private float glowRadius = 2.5f;

    [Header("Sound")]
    [SerializeField] private AudioClip activateSound;
    [SerializeField, Range(0f, 1f)] private float activateVolume = 0.8f;

    // ---- the active checkpoint (one for the whole game) ----
    private static string activeScene;
    private static int activeOrder;
    private static string activeKey;
    private static Vector3 activePosition;
    private static bool bumpBackHere; // off once a PlatformCheckpointZoneEnd is passed

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Any scene other than the checkpoint's own (reloading it after a death
    // keeps it) means the player has moved on.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || activeScene == null) return;

        if (scene.name != activeScene) Clear();
        else bumpBackHere = true; // died and back at the checkpoint: inside its section again
    }

    public static void Clear()
    {
        activeScene = null;
        activeOrder = int.MinValue;
        activeKey = null;
        bumpBackHere = false;
    }

    // Called by PlatformCheckpointZoneEnd. forgetForDeath: dying stops
    // coming back here too (back to the last SavePoint instead).
    public static void EndZone(bool forgetForDeath)
    {
        if (activeScene != SceneManager.GetActiveScene().name) return;

        if (forgetForDeath) Clear();
        else bumpBackHere = false;
    }

    // Where a hazard hit should send the player, if a checkpoint handles it.
    public static bool TryGetBumpBack(out Vector3 position)
    {
        return TryGetActive(out position) && bumpBackHere;
    }

    // True if a checkpoint of the scene being played is active.
    public static bool TryGetActive(out Vector3 position)
    {
        position = activePosition;
        return activeScene != null && activeScene == SceneManager.GetActiveScene().name;
    }

    // ---- this checkpoint ----
    private Transform visuals;
    private Vector3 visualsBase;
    private Vector3 runeScale = Vector3.one;
    private Light2D glow;
    private float pulse;

    private string Key => $"{gameObject.scene.name}/{transform.position.x:F2},{transform.position.y:F2}";
    private bool IsActive => activeKey == Key;

    private void Awake()
    {
        if (rune == null) rune = GetComponentInChildren<SpriteRenderer>();
        if (rune != null)
        {
            visuals = rune.transform;
            visualsBase = visuals.localPosition;
            runeScale = visuals.localScale;

            glow = rune.gameObject.AddComponent<Light2D>();
            glow.lightType = Light2D.LightType.Point;
            glow.color = glowColor;
            glow.pointLightInnerRadius = 0f;
            glow.pointLightOuterRadius = glowRadius;
        }

        ApplyLook(1f);
    }

    private void Update()
    {
        if (visuals != null)
        {
            float bob = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            visuals.localPosition = visualsBase + new Vector3(0f, bob, 0f);
        }

        if (pulse > 0f)
        {
            pulse = Mathf.Max(0f, pulse - Time.deltaTime * 2f);
            ApplyLook(1f - pulse);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        // Back at the active one (e.g. returned past a zone end): it covers
        // the hazards again.
        if (IsActive)
        {
            bumpBackHere = true;
            return;
        }

        bool sameScene = activeScene == gameObject.scene.name;
        if (sameScene && order < activeOrder) return; // an earlier one: keep the progress

        PlatformCheckpoint previous = null;
        if (sameScene)
        {
            foreach (PlatformCheckpoint point in FindObjectsByType<PlatformCheckpoint>(FindObjectsSortMode.None))
            {
                if (point.IsActive) previous = point;
            }
        }

        activeScene = gameObject.scene.name;
        activeOrder = order;
        activeKey = Key;
        activePosition = transform.position + (Vector3)spawnOffset;
        bumpBackHere = true;

        if (previous != null) previous.ApplyLook(1f);

        // The bump-back's "last safe ground" restarts from here too.
        if (other.TryGetComponent(out PlayerRespawnPoint respawnPoint))
        {
            respawnPoint.ResetSafePosition(activePosition);
        }

        pulse = 1f;
        ApplyLook(0f);
        if (activateSound != null) AudioSource.PlayClipAtPoint(activateSound, transform.position, activateVolume);
    }

    // t: 0 = just lit (full pulse), 1 = settled.
    private void ApplyLook(float t)
    {
        bool active = IsActive;
        float extra = active ? (1f - t) * activatePulse : 0f;

        if (rune != null)
        {
            rune.color = active ? activeColor : inactiveColor;
            rune.transform.localScale = runeScale * (1f + extra);
        }

        if (glow != null)
        {
            glow.intensity = active ? activeIntensity + extra * 3f : inactiveIntensity;
        }
    }

    // =========================
    // DEBUG
    // =========================
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.75f, 0.35f, 1f);
        Gizmos.DrawWireSphere(transform.position + (Vector3)spawnOffset, 0.25f);
    }
}
