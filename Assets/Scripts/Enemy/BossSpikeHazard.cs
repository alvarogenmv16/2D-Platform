using System.Collections.Generic;
using UnityEngine;

// Lives on a standalone prefab, instantiated by BossAI's spike attack —
// not part of the boss hierarchy. Its own Animator handles the telegraph
// timing (Telegraph -> Has Exit Time -> Erupt -> retract); this script
// reacts to the Animation Events for sound and damages the player
// continuously for as long as it's actually up (erupted through retracting),
// not just on the single erupt frame.
public class BossSpikeHazard : MonoBehaviour
{
    // =========================
    // VARIABLES
    // =========================

    [SerializeField] private float damage = 1f;
    [SerializeField] private float hitRadius = 0.4f;
    [SerializeField] private LayerMask playerLayer;
    [SerializeField] private float lifetimeSeconds = 2f; // safety net; destroys itself even if the Animation Event never fires

    // Off (default, Level 1 spikes) = circle of hitRadius at the pivot.
    // On = a box (hitBoxSize, centred hitBoxOffset above the pivot), for a
    // tall hazard like the Warden's spears.
    [SerializeField] private bool useHitBox = false;
    [SerializeField] private Vector2 hitBoxSize = new Vector2(1f, 2f);
    [SerializeField] private Vector2 hitBoxOffset = new Vector2(0f, 1f);

    // On = hurts wherever the spike is actually drawn: the current animation
    // frame's physics shape (Sprite Editor > Custom Physics Shape) is copied
    // into a trigger PolygonCollider2D every time the frame changes, so the
    // damage area grows and shrinks with the spike. Overrides the two above.
    [SerializeField] private bool useSpriteShape = false;
    // Shrinks that shape around the spike's base centre (the pivot), to make
    // the hit more forgiving than the drawing: 1 = exactly the drawn shape,
    // 0.7 = 70% as wide/tall. Can be tweaked live in Play mode.
    [SerializeField, Range(0.2f, 1f)] private float shapeWidthScale = 1f;
    [SerializeField, Range(0.2f, 1f)] private float shapeHeightScale = 1f;
    // Keeps only the central spike: any point of the shape further than this
    // from the pivot (sideways, in local units) is pulled in to it, so the
    // wide crystal pile at the spike's foot doesn't hurt. 0 = no limit.
    [SerializeField, Min(0f)] private float maxHalfWidth = 0f;

    [Header("Sound")]
    [SerializeField] private SfxPlayer sfxPlayer;
    [SerializeField] private AudioClip startSound; // plays on spawn, telegraph begins
    [SerializeField] private AudioClip emergeSound; // plays on the erupt frame
    [SerializeField] private AudioClip retractSound; // plays as it starts sinking back down

    // True from the erupt frame until this object is destroyed — covers
    // erupting, sitting fully up, and retracting, all as one continuous
    // damage window instead of a single instant.
    private bool isDangerous = false;

    // useSpriteShape
    private SpriteRenderer spriteRenderer;
    private PolygonCollider2D shapeCollider;
    private Sprite shapeSprite;
    private Vector2 shapeScale;
    private ContactFilter2D playerFilter;
    private readonly List<Vector2> shapePoints = new List<Vector2>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();

    // =========================
    // START
    // =========================
    private void Awake()
    {
        if (!useSpriteShape) return;

        spriteRenderer = GetComponent<SpriteRenderer>();
        shapeCollider = gameObject.AddComponent<PolygonCollider2D>();
        shapeCollider.isTrigger = true;
        shapeCollider.pathCount = 0;

        playerFilter = new ContactFilter2D();
        playerFilter.SetLayerMask(playerLayer);
        playerFilter.useTriggers = false; // the player's body, not its hitboxes
    }

    private void Start()
    {
        sfxPlayer?.Play(startSound);
        Destroy(gameObject, lifetimeSeconds);
    }

    // =========================
    // FIXED UPDATE
    // =========================
    private void FixedUpdate()
    {
        if (!isDangerous) return;

        if (useSpriteShape && shapeCollider != null)
        {
            SyncShapeToSprite();

            int count = shapeCollider.Overlap(playerFilter, overlaps);
            for (int i = 0; i < count; i++)
            {
                PlayerHealth health = overlaps[i].GetComponentInParent<PlayerHealth>();
                if (health != null)
                {
                    health.TakeDamage(damage, transform.position, "Boss");
                    return;
                }
            }
            return;
        }

        Collider2D hit = useHitBox
            ? Physics2D.OverlapBox(HitBoxCenter, HitBoxSize, 0f, playerLayer)
            : Physics2D.OverlapCircle(transform.position, hitRadius, playerLayer);

        if (hit == null) return;

        PlayerHealth playerHealth = hit.GetComponent<PlayerHealth>();

        if (playerHealth != null)
        {
            // PlayerHealth's own invulnerability window (not a timer here)
            // is what stops this from re-hitting every single physics step —
            // it just lands again the instant that window expires, as long
            // as the player is still standing in it.
            playerHealth.TakeDamage(damage, transform.position, "Boss");
        }
    }

    // =========================
    // FUNCTIONS
    // =========================

    // BossAI's New Game+ frenzy: harder-hitting spikes.
    public void SetDamage(float value) => damage = value;

    // Called via an Animation Event on the Erupt frame of this prefab's own clip.
    public void OnSpikeErupt()
    {
        sfxPlayer?.Play(emergeSound);
        isDangerous = true;
    }

    // Called via an Animation Event on the first retract keyframe of this prefab's own clip.
    public void OnSpikeRetract()
    {
        sfxPlayer?.Play(retractSound);
    }

    // Optional Animation Event: the hazard stops hurting before it's gone
    // (e.g. the spear has sunk back and only the portal is left, or the
    // Level 1 spike is back to its floor marker).
    public void OnSpikeEnd()
    {
        isDangerous = false;
        if (shapeCollider != null) shapeCollider.pathCount = 0;
        shapeSprite = null;
    }

    // Rebuilds the trigger from the frame currently shown, only when the
    // Animator has actually switched sprites.
    private void SyncShapeToSprite()
    {
        Sprite sprite = spriteRenderer != null ? spriteRenderer.sprite : null;
        Vector2 scale = new Vector2(shapeWidthScale, shapeHeightScale);
        if (sprite == shapeSprite && scale == shapeScale) return;
        shapeSprite = sprite;
        shapeScale = scale;

        int paths = sprite != null ? sprite.GetPhysicsShapeCount() : 0;
        shapeCollider.pathCount = paths;
        for (int i = 0; i < paths; i++)
        {
            sprite.GetPhysicsShape(i, shapePoints);
            for (int p = 0; p < shapePoints.Count; p++)
            {
                Vector2 point = Vector2.Scale(shapePoints[p], scale);
                if (maxHalfWidth > 0f) point.x = Mathf.Clamp(point.x, -maxHalfWidth, maxHalfWidth);
                shapePoints[p] = point;
            }
            shapeCollider.SetPath(i, shapePoints);
        }
    }

    // Box scaled with the object, so a smaller/bigger instance stays right.
    private Vector2 HitBoxCenter => (Vector2)transform.position + Vector2.Scale(hitBoxOffset, transform.lossyScale);
    private Vector2 HitBoxSize => Vector2.Scale(hitBoxSize, new Vector2(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y)));

    // =========================
    // DEBUG
    // =========================
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        if (useHitBox) Gizmos.DrawWireCube(HitBoxCenter, HitBoxSize);
        else Gizmos.DrawWireSphere(transform.position, hitRadius);
    }
}
