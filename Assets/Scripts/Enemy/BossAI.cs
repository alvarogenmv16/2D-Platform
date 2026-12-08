using System.Collections;
using UnityEngine;

// Main boss state machine. Sits Dormant until BossArenaController calls
// Activate() (entry trigger). Flies freely around the arena, but always
// descends to the floor before attacking — never attacks mid-air. Attack
// choice (spikes vs scythe) is random each cycle. Death is handled entirely
// by EnemyHealth (this script is one of its aiComponentsToDisable), reusing
// its existing "EnemyDeath" state + fallsBeforeDeath support as-is.
[RequireComponent(typeof(FlyingEnemyMovement))]
public class BossAI : MonoBehaviour
{
    // =========================
    // VARIABLES
    // =========================

    private enum BossState
    {
        Dormant,
        Summoning,
        Flying,
        Landing,
        Attacking
    }

    [SerializeField] private BossState currentState = BossState.Dormant;

    [SerializeField] private Transform player;
    [SerializeField] private Transform visuals;
    [SerializeField] private Animator animator;
    [SerializeField] private BossArenaController arena;
    [SerializeField] private GameObject spikeHazardPrefab;

    [Header("Flight")]
    [SerializeField] private float flySpeed = 8f;
    [SerializeField] private float flightHeightAboveFloor = 6f;
    // Keeps flight/landing targets from landing exactly on (or inside) the
    // solid arena walls — a target flush with the wall can never actually be
    // reached (physics blocks it), leaving the boss stuck pressed against it.
    [SerializeField] private float wallMargin = 1.5f;

    [Header("Landing")]
    [SerializeField] private float landSpeed = 5f;
    // Keeps the boss from landing exactly on top of the player. It lands this
    // far to whichever side it's already approaching from, instead of aiming
    // straight at the player's own position.
    [SerializeField] private float landingOffsetFromPlayer = 2f;
    // Optional: if assigned, landing stops as soon as this touches the Ground
    // layer, instead of relying on reaching arena.FloorY exactly. Removes the
    // need to hand-calibrate FloorY to the pixel — the boss just descends
    // until it actually finds solid ground, same idea as EnemyHealth.FallToGround.
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Attacks")]
    [SerializeField] private float attackCooldown = 1f;
    // Spike attack, same pattern as the Warden's portals: a few spikes
    // centred under the player, opening outwards one ring at a time. Kept
    // wide apart so a knockback from one spike can't throw the player
    // straight into the next.
    [SerializeField, Min(1)] private int spikeCount = 3;
    [SerializeField] private float spikeSpacing = 6f;
    [SerializeField] private float spikeStagger = 0.15f; // delay between each ring (centre first)

    [Header("New Game+ frenzy")]
    // New Game+ only: from frenzyHealthRatio of its health down it switches
    // to these values for the rest of the fight.
    [SerializeField, Range(0.05f, 0.95f)] private float frenzyHealthRatio = 0.5f;
    [SerializeField] private float frenzyFlySpeed = 12f;
    [SerializeField] private float frenzyLandSpeed = 8f;
    [SerializeField] private float frenzyAttackCooldown = 1f;
    [SerializeField] private float frenzySpikeDamage = 2f;

    [Header("Sound")]
    [SerializeField] private SfxPlayer sfxPlayer;
    [SerializeField] private AudioClip screamSound; // plays right as the spike windup begins

    private FlyingEnemyMovement movement;
    private EnemyHealth health;
    private bool inFrenzy;
    private float spikeDamage = -1f; // < 0 = the spike prefab's own damage
    private Vector2 flightTarget;
    private Vector2 landingTarget;

    // 1 = facing right, -1 = facing left.
    private float facingDirection = 1f;
    private Vector3 baseVisualsScale;

    // =========================
    // START
    // =========================
    // Health is scaled and watched from Awake (it runs even while this
    // component is disabled, and before EnemyHealth's Start fills it up).
    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        if (NewGamePlus.IsActive && health != null)
        {
            NewGamePlus.ApplyHealth(health);
            health.OnHealthChanged.AddListener(OnHealthChanged);
        }
    }

    private void OnDestroy()
    {
        if (health != null) health.OnHealthChanged.RemoveListener(OnHealthChanged);
    }

    // New Game+: frenzy from frenzyHealthRatio down.
    private void OnHealthChanged(float current, float max)
    {
        if (inFrenzy || current <= 0f || max <= 0f || current / max > frenzyHealthRatio) return;

        inFrenzy = true;
        health.StartFrenzy();
        flySpeed = frenzyFlySpeed;
        landSpeed = frenzyLandSpeed;
        attackCooldown = frenzyAttackCooldown;
        spikeDamage = frenzySpikeDamage;
    }

    private void Start()
    {
        movement = GetComponent<FlyingEnemyMovement>();

        if (visuals != null)
        {
            baseVisualsScale = visuals.localScale;
        }

        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
            {
                player = playerObject.transform;
            }
        }
    }

    // =========================
    // FIXED UPDATE
    // =========================
    private void FixedUpdate()
    {
        // Re-found if lost: the player that survives a scene change
        // replaces (and destroys) the one this scene started with.
        if (!PlayerLocator.Refresh(ref player)) return;

        switch (currentState)
        {
            case BossState.Flying: HandleFlying(); break;
            case BossState.Landing: HandleLanding(); break;
            // Dormant/Summoning/Attacking are driven by coroutines, nothing per-frame here.
        }
    }

    // =========================
    // FUNCTIONS
    // =========================

    // Called by BossArenaController when the player enters the boss area.
    public void Activate()
    {
        if (currentState != BossState.Dormant) return;

        AchievementTracker.BossFightStarted(AchievementTracker.Boss1);
        currentState = BossState.Summoning;
        StartCoroutine(SummonSequence());
    }

    private IEnumerator SummonSequence()
    {
        if (animator != null)
        {
            animator.SetTrigger("SummonTrigger");
            yield return WaitForAnimatorState("BossSummon");
        }

        EnterFlying();
    }

    private void EnterFlying()
    {
        flightTarget = PickRandomFlightPoint();
        currentState = BossState.Flying;
    }

    private void HandleFlying()
    {
        bool arrived = movement.MoveTowards(flightTarget, flySpeed);

        if (arrived)
        {
            EnterLanding();
        }
    }

    private void EnterLanding()
    {
        // Land beside the player, not on top of them — offset towards
        // whichever side the boss is currently approaching from.
        float approachDirection = Mathf.Sign(transform.position.x - player.position.x);
        if (approachDirection == 0f) approachDirection = 1f;

        float rawTargetX = player.position.x + approachDirection * landingOffsetFromPlayer;

        float targetX = arena != null
            ? Mathf.Clamp(rawTargetX, InsetLeftBoundX, InsetRightBoundX)
            : rawTargetX;

        // Aim comfortably below the floor estimate — with groundCheck assigned,
        // HandleLanding stops the instant it detects solid ground, so this exact
        // Y never actually needs to be reached, only descended towards.
        // Without groundCheck, it falls back to the old exact-Y behavior.
        float floorEstimate = arena != null ? arena.FloorY : transform.position.y;
        float targetY = groundCheck != null ? floorEstimate - 5f : floorEstimate;

        // Captured once on entry, not continuously homing — same reasoning
        // as FlyingEnemyAI's dive target: high enough speed makes it read
        // as a deliberate landing, not a slow tracking shot.
        landingTarget = new Vector2(targetX, targetY);
        currentState = BossState.Landing;
    }

    private void HandleLanding()
    {
        UpdateFacing();

        if (groundCheck != null)
        {
            bool grounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

            if (grounded)
            {
                movement.Stop();
                currentState = BossState.Attacking;
                StartCoroutine(AttackSequence());
                return;
            }

            movement.MoveTowards(landingTarget, landSpeed);
            return;
        }

        bool arrived = movement.MoveTowards(landingTarget, landSpeed);

        if (arrived)
        {
            currentState = BossState.Attacking;
            StartCoroutine(AttackSequence());
        }
    }

    private IEnumerator AttackSequence()
    {
        UpdateFacing();

        bool useSpikeAttack = Random.Range(0, 2) == 0;
        string trigger = useSpikeAttack ? "SpikeAttackTrigger" : "ScytheAttackTrigger";
        string stateName = useSpikeAttack ? "BossSpikeAttack" : "BossScytheAttack";

        if (useSpikeAttack)
        {
            sfxPlayer?.Play(screamSound);
        }

        if (animator != null)
        {
            animator.SetTrigger(trigger);
            yield return WaitForAnimatorState(stateName);
        }

        yield return new WaitForSeconds(attackCooldown);

        EnterFlying();
    }

    // Called via BossAttackRelay on the release frame of the spike attack clip.
    public void SpawnSpikeRow()
    {
        if (spikeHazardPrefab == null || arena == null) return;

        StartCoroutine(SpikeRings());
    }

    private IEnumerator SpikeRings()
    {
        int perSide = (spikeCount - 1) / 2;
        bool extraRight = (spikeCount - 1) % 2 == 1; // even count: one more to the right
        int rightSide = perSide + (extraRight ? 1 : 0);

        // Centred under the player, but shifted inwards near a wall so the
        // whole pattern still fits inside the arena.
        float centreX = player != null ? player.position.x : transform.position.x;
        float minX = arena.LeftBoundX + perSide * spikeSpacing;
        float maxX = arena.RightBoundX - rightSide * spikeSpacing;
        centreX = minX <= maxX ? Mathf.Clamp(centreX, minX, maxX) : (arena.LeftBoundX + arena.RightBoundX) * 0.5f;

        for (int ring = 0; ring <= rightSide; ring++)
        {
            if (ring == 0)
            {
                SpawnSpike(centreX);
            }
            else
            {
                if (ring <= perSide) SpawnSpike(centreX - ring * spikeSpacing);
                SpawnSpike(centreX + ring * spikeSpacing);
            }

            if (spikeStagger > 0f) yield return new WaitForSeconds(spikeStagger);
        }
    }

    private void SpawnSpike(float x)
    {
        GameObject spike = Instantiate(spikeHazardPrefab, new Vector2(x, arena.FloorY), Quaternion.identity);
        if (spikeDamage >= 0f && spike.TryGetComponent(out BossSpikeHazard hazard)) hazard.SetDamage(spikeDamage);
    }

    private Vector2 PickRandomFlightPoint()
    {
        if (arena == null) return transform.position;

        float x = Random.Range(InsetLeftBoundX, InsetRightBoundX);
        float y = arena.FloorY + flightHeightAboveFloor;
        return new Vector2(x, y);
    }

    // Arena bounds pulled inward by wallMargin, so flight/landing targets
    // never sit flush against a solid wall. Ordered with Min/Max so a
    // margin larger than half the arena width can't invert the range.
    private float InsetLeftBoundX => Mathf.Min(arena.LeftBoundX + wallMargin, arena.RightBoundX - wallMargin);
    private float InsetRightBoundX => Mathf.Max(arena.RightBoundX - wallMargin, arena.LeftBoundX + wallMargin);

    private void UpdateFacing()
    {
        if (player == null) return;

        float newFacingDirection = Mathf.Sign(player.position.x - transform.position.x);

        if (newFacingDirection != 0f && newFacingDirection != facingDirection)
        {
            facingDirection = newFacingDirection;

            if (visuals != null)
            {
                visuals.localScale = new Vector3(
                    Mathf.Abs(baseVisualsScale.x) * facingDirection,
                    baseVisualsScale.y,
                    baseVisualsScale.z
                );
            }
        }
    }

    // Same "wait for the animator to actually reach this state, then wait its
    // length" pattern already used by EnemyHealth.DeathSequence, so attack/summon
    // timing always matches the real clip length instead of a hardcoded duration.
    private IEnumerator WaitForAnimatorState(string stateName)
    {
        int safetyFrameLimit = 90;
        int framesWaited = 0;

        while (!animator.GetCurrentAnimatorStateInfo(0).IsName(stateName) && framesWaited < safetyFrameLimit)
        {
            framesWaited++;
            yield return null;
        }

        float stateLength = animator.GetCurrentAnimatorStateInfo(0).length;
        yield return new WaitForSeconds(stateLength);
    }
}
