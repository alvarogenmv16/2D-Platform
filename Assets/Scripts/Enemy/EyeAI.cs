using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Eye boss state machine. Sits Dormant until something (EyeArenaController)
// calls Activate(). Phase 1 (portal/rock barrage, plus wandering between
// spots in the arena) plays out in the upper room; once its floor crumbles,
// Phase 2 (in the room below: it wanders within reach, and every so often
// rises out of reach behind a shield and runs the safe-platform crystal
// bursts - see the Phase 2 headers below)
// takes over as the only other attack the fight has, on purpose — each
// phase reads as a distinct kind of danger instead of a reskin of the other.
[RequireComponent(typeof(FlyingEnemyMovement))]
public class EyeAI : MonoBehaviour
{
    // =========================
    // VARIABLES
    // =========================

    private enum EyeState
    {
        Dormant,
        Summoning,
        Phase1,
        TransitioningToPhase2,
        Phase2
    }

    [SerializeField] private EyeState currentState = EyeState.Dormant;

    [SerializeField] private Animator animator;
    [SerializeField] private EnemyHealth health;
    [SerializeField] private EyeArenaController arena;
    [SerializeField] private EyeFloorCrumble arenaFloor;
    [SerializeField] private EyePhase2FloorTrigger phase2FloorTrigger;
    // Hidden until the summon actually starts — otherwise the Animator's
    // default Idle state (holding the fully-grown sprite) is visible from
    // the moment the scene loads, well before Activate() is ever called.
    [SerializeField] private SpriteRenderer visualsRenderer;

    [Header("Phase transition")]
    // Fraction of max health (0-1) at which Phase 1 ends and Phase 2 begins.
    [SerializeField] private float phase2HealthThreshold = 0.5f;

    [Header("Phase 1 - portal barrage")]
    [SerializeField] private GameObject portalPrefab;
    [SerializeField] private float portalInterval = 0.5f; // one new portal per tick, at a random ceiling X
    [SerializeField] private float barrageDuration = 10f; // how long a single barrage keeps spawning portals
    [SerializeField] private float barrageCooldown = 1.5f; // pause between barrages, before the next one starts

    [Header("Phase 1 - wandering")]
    [SerializeField] private float wanderSpeed = 15f;
    [SerializeField] private float minWanderPause = 0.5f; // how long it sits still at each spot before moving again
    [SerializeField] private float maxWanderPause = 1.5f;
    // Keeps wander targets off the walls, same reasoning as BossAI's wallMargin.
    [SerializeField] private float wanderMarginX = 3.5f;
    // No upward attack exists yet, so it's kept low enough that a double jump
    // can still reach it — this is a rough estimate from the player's jump
    // physics (jumpForces 5/4, gravityScale 1), not a measured value. Tune
    // both after playtesting the actual double-jump apex.
    [SerializeField] private float minHeightAboveFloor = 4f;
    [SerializeField] private float maxHeightAboveFloor = 6f;

    [Header("Phase 2 - wandering")]
    // Same drift-pause-drift idea as Phase 1's wandering, just slower and
    // with longer pauses to suit the smaller Phase 2 room — and using
    // Phase2FloorY/Phase2CeilingY directly instead of an estimated height
    // band, since Phase 2 has both markers already (Phase 1 only has a floor).
    [SerializeField] private float phase2WanderSpeed = 10f;
    [SerializeField] private float phase2MinWanderPause = 1f;
    [SerializeField] private float phase2MaxWanderPause = 3f;
    [SerializeField] private float phase2WanderMarginX = 2f;
    [SerializeField] private float phase2WanderMarginY = 1.5f;

    [Header("Phase 2 - platforms")]
    // Kept inactive (and therefore collision-free) until the player actually
    // reaches phase2FloorTrigger — see the comment on that class for why.
    [SerializeField] private GameObject[] phase2Platforms;

    [Header("Phase 2 - ascension")]
    // Every ascendEvery seconds the Eye rises to the top of the room, out of
    // reach and protected by a purple aura (EyeShieldAura) - hits do nothing.
    // Up there it runs the safe-platform sequence (below), then comes back
    // down and can be hit again.
    [SerializeField] private bool useAscension = true;
    // From the moment the player lands on the Phase 2 floor: 0 = the first
    // attack starts right away (its first round's longer warning gives
    // time to react).
    [SerializeField] private float firstAscendDelay = 0f;
    [SerializeField] private float ascendEvery = 10f;      // from the end of one ascension to the next
    [SerializeField] private float ascendSpeed = 6f;
    // Where it hovers: this far below Phase2CeilingY, drifting side to side.
    [SerializeField] private float ascendHeightBelowCeiling = 1f;
    [SerializeField] private float ascendDriftSpeed = 2.5f;

    [Header("Phase 2 - safe platforms")]
    // Each round, safePerRound of these (random, a new pair every round and
    // every ascension) glow like the Warden's spears; after the warning the
    // whole room bursts with crystals - from the floor and from every other
    // platform - and the player takes one hit unless they're standing in a
    // glowing platform's safe zone (EyeSafePlatform).
    [SerializeField] private EyeSafePlatform[] safePlatforms;
    [SerializeField] private int safePerRound = 2;
    [SerializeField] private int roundsPerAscension = 5;
    [SerializeField] private float firstWarningTime = 2.5f;  // glow -> burst, first round
    [SerializeField] private float laterWarningTime = 2f;    // the following rounds
    [SerializeField] private float pauseBetweenRounds = 0.6f;
    [SerializeField] private float burstDamage = 1f;
    [SerializeField] private Color safeGlowColor = new Color(0.6f, 1f, 0.95f); // same as the Warden's spear glow
    [SerializeField] private float safeGlowLight = 4f;
    [SerializeField] private float safeGlowRadius = 2.5f;

    [Header("New Game+ frenzy")]
    // New Game+ only: each phase turns frantic halfway through its own share
    // of health (frenzyPhaseFraction of the way): with phase 2 at 50%, phase
    // 1 at 75% of the total and phase 2 at 25%.
    [SerializeField, Range(0.05f, 0.95f)] private float frenzyPhaseFraction = 0.5f;
    [SerializeField] private float frenzyWanderSpeed = 18f;
    [SerializeField] private float frenzyMinWanderPause = 1f;
    [SerializeField] private float frenzyMaxWanderPause = 3f;
    [SerializeField] private float frenzyRockDamage = 2f;
    [SerializeField] private float frenzyPhase2WanderSpeed = 10f;
    [SerializeField] private float frenzyAscendEvery = 8f;
    [SerializeField] private float frenzyBurstDamage = 2f;

    private bool phase1Frenzy;
    private bool phase2Frenzy;
    private float rockDamage = -1f; // < 0 = the rock prefab's own damage

    [Header("Phase 2 - crystal burst (looks)")]
    // Level 2's crystal spikes (eye_extras 1 > eye_spikes0), animated in code
    // by EyeBurstCrystal - purely visual, the damage is Burst()'s check.
    [SerializeField] private Sprite burstCrystalSprite;
    [SerializeField] private float burstCrystalScale = 0.9f;    // eye_spikes0 is 4.3 x 2.9 units at 1
    [SerializeField] private float burstCrystalSpacing = 2.8f;  // along the floor and the platforms
    // How long the tips show and tremble before they shoot up on the burst.
    [SerializeField] private float burstCrystalLead = 0.6f;
    [SerializeField] private float burstCrystalHold = 0.45f;
    // Drawn just behind the floor/platform tiles, so they come out of them.
    [SerializeField] private int burstCrystalOrderOffset = -2;
    [SerializeField] private float burstCrystalSink = 0.2f;     // base this far below the surface
    [SerializeField] private Color burstFlashColor = new Color(0.72f, 0.3f, 1f);
    [SerializeField] private float burstFlashIntensity = 2.5f;
    [SerializeField] private AudioClip burstSound;

    [Header("Phase 2 - ascension aura")]
    [SerializeField] private Color auraColor = new Color(0.72f, 0.3f, 1f);
    [SerializeField] private float auraSize = 1.5f;       // aura diameter vs the Eye's sprite
    [SerializeField] private float auraLightIntensity = 1.4f;
    [SerializeField] private Material auraMaterial;        // Sprite-Unlit-Default, so it glows in the dark
    [SerializeField] private AudioClip ascendSound;

    [Header("Sound")]
    [SerializeField] private SfxPlayer sfxPlayer;
    [SerializeField] private AudioClip summonSound;

    // Fires once the summon animation actually finishes (fully grown), not
    // when it starts — lets EyeArenaController hold the battle music until
    // the Eye is fully "loaded" instead of starting it on the reveal cut.
    public UnityEvent OnSummonComplete;

    private bool hasEnteredPhase2 = false;
    private bool phase2FloorReached = false;
    private bool isAscended = false;
    private EyeShieldAura shieldAura;
    private bool sequenceRunning;
    private readonly System.Collections.Generic.List<int> lastSafe = new System.Collections.Generic.List<int>();
    private FlyingEnemyMovement movement;

    // =========================
    // START
    // =========================
    private void Start()
    {
        movement = GetComponent<FlyingEnemyMovement>();
        SetPhase2PlatformsActive(false);
    }

    // Subscribed for the Eye's whole life (Awake/OnDestroy), NOT in
    // OnEnable/OnDisable: EnemyHealth disables this component for the
    // knockback after every hit (aiComponentsToDisable), and listeners
    // removed in OnDisable would miss whatever fires during those 0.5 s -
    // the hit that crosses the Phase 2 threshold, or the player landing on
    // the Phase 2 floor, which only fires once and would leave Phase 2
    // waiting for it forever.
    private void Awake()
    {
        NewGamePlus.ApplyHealth(health);
        if (health != null)
        {
            health.OnHealthChanged.AddListener(HandleHealthChanged);
            health.OnDied.AddListener(HandleDied);
        }

        if (phase2FloorTrigger != null)
        {
            phase2FloorTrigger.OnPlayerReachedFloor.AddListener(HandlePlayerReachedPhase2Floor);
        }
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnHealthChanged.RemoveListener(HandleHealthChanged);
            health.OnDied.RemoveListener(HandleDied);
        }

        if (phase2FloorTrigger != null)
        {
            phase2FloorTrigger.OnPlayerReachedFloor.RemoveListener(HandlePlayerReachedPhase2Floor);
        }
    }

    // =========================
    // FUNCTIONS
    // =========================

    // Called by EyeArenaController when the player enters the boss arena.
    public void Activate()
    {
        if (currentState != EyeState.Dormant) return;

        AchievementTracker.BossFightStarted(AchievementTracker.Eye);
        currentState = EyeState.Summoning;
        StartCoroutine(SummonSequence());
    }

    private IEnumerator SummonSequence()
    {
        if (visualsRenderer != null) visualsRenderer.enabled = true;

        sfxPlayer?.Play(summonSound);

        if (animator != null)
        {
            animator.SetTrigger("SummonTrigger");
            yield return WaitForAnimatorState("EyeSummon");
        }

        currentState = EyeState.Phase1;
        OnSummonComplete?.Invoke();
        StartCoroutine(Phase1Loop());
        StartCoroutine(WanderLoop());
    }

    // Drifts to a random spot in the arena, sits there a while, then picks a
    // new one — runs alongside Phase1Loop so the Eye isn't just a static
    // target sitting wherever it landed after the summon.
    private IEnumerator WanderLoop()
    {
        while (currentState == EyeState.Phase1)
        {
            Vector2 target = PickWanderTarget();

            bool arrived = false;
            while (currentState == EyeState.Phase1 && !arrived)
            {
                arrived = movement.MoveTowards(target, wanderSpeed);
                yield return new WaitForFixedUpdate();
            }

            if (currentState != EyeState.Phase1) yield break;

            yield return new WaitForSeconds(Random.Range(minWanderPause, maxWanderPause));
        }
    }

    private Vector2 PickWanderTarget()
    {
        if (arena == null) return transform.position;

        float minX = Mathf.Min(arena.LeftBoundX + wanderMarginX, arena.RightBoundX - wanderMarginX);
        float maxX = Mathf.Max(arena.RightBoundX - wanderMarginX, arena.LeftBoundX + wanderMarginX);

        float x = Random.Range(minX, maxX);
        float y = arena.FloorY + Random.Range(minHeightAboveFloor, maxHeightAboveFloor);
        return new Vector2(x, y);
    }

    // Repeats barrage -> cooldown -> barrage for as long as Phase1 stays
    // current; HandleHealthChanged switching currentState away from Phase1
    // is what ends this loop, no extra flag needed.
    private IEnumerator Phase1Loop()
    {
        while (currentState == EyeState.Phase1)
        {
            yield return StartCoroutine(PortalBarrage());

            if (currentState != EyeState.Phase1) yield break;

            yield return new WaitForSeconds(barrageCooldown);
        }
    }

    private IEnumerator PortalBarrage()
    {
        float elapsed = 0f;

        while (elapsed < barrageDuration && currentState == EyeState.Phase1)
        {
            SpawnPortal();

            yield return new WaitForSeconds(portalInterval);
            elapsed += portalInterval;
        }
    }

    private void SpawnPortal()
    {
        if (portalPrefab == null || arena == null) return;

        float x = Random.Range(arena.LeftBoundX, arena.RightBoundX);
        Vector2 spawnPosition = new Vector2(x, arena.CeilingY);

        GameObject portalObject = Instantiate(portalPrefab, spawnPosition, Quaternion.identity);
        EyePortal portal = portalObject.GetComponent<EyePortal>();

        if (portal != null)
        {
            portal.SetFloorY(arena.FloorY);
            if (rockDamage >= 0f) portal.SetRockDamage(rockDamage);
        }
    }

    // EnemyHealth disables this component on death (aiComponentsToDisable),
    // but disabling a MonoBehaviour does NOT stop coroutines already running
    // on it — the ascension / safe-platform sequence would otherwise keep
    // going after the Eye is dead. Stop everything explicitly instead.
    private void HandleDied()
    {
        AchievementTracker.BossDefeated(AchievementTracker.Eye);
        StopAllCoroutines();
        isAscended = false;
        if (health != null) health.Invulnerable = false;
        if (shieldAura != null) shieldAura.HideNow();
        sequenceRunning = false;
        StopAllGlows();
    }

    // Fires on every hit (EnemyHealth.OnHealthChanged), not just the one that
    // crosses the threshold — hasEnteredPhase2 keeps this a one-shot switch.
    private void HandleHealthChanged(float currentHealth, float maxHealth)
    {
        if (NewGamePlus.IsActive) CheckFrenzy(currentHealth, maxHealth);

        if (hasEnteredPhase2) return;
        if (currentState != EyeState.Phase1) return;
        if (currentHealth > maxHealth * phase2HealthThreshold) return;

        hasEnteredPhase2 = true;
        // Phase 1's frenzy ends with it; phase 2 has its own, further down.
        if (!phase2Frenzy && health != null) health.EndFrenzy();
        currentState = EyeState.TransitioningToPhase2;
        StartCoroutine(Phase2TransitionSequence());
    }

    // New Game+: frenzy halfway through each phase.
    private void CheckFrenzy(float currentHealth, float maxHealth)
    {
        if (currentHealth <= 0f || maxHealth <= 0f) return;
        float ratio = currentHealth / maxHealth;

        float phase1At = 1f - (1f - phase2HealthThreshold) * frenzyPhaseFraction;
        if (!phase1Frenzy && ratio <= phase1At)
        {
            phase1Frenzy = true;
            if (health != null) health.StartFrenzy();
            wanderSpeed = frenzyWanderSpeed;
            minWanderPause = frenzyMinWanderPause;
            maxWanderPause = frenzyMaxWanderPause;
            rockDamage = frenzyRockDamage;
        }

        float phase2At = phase2HealthThreshold * (1f - frenzyPhaseFraction);
        if (!phase2Frenzy && ratio <= phase2At)
        {
            phase2Frenzy = true;
            if (health != null) health.StartFrenzy();
            phase2WanderSpeed = frenzyPhase2WanderSpeed;
            ascendEvery = frenzyAscendEvery;
            burstDamage = frenzyBurstDamage;
        }
    }

    private IEnumerator Phase2TransitionSequence()
    {
        // Phase1Loop/WanderLoop stop on their own next iteration (both check
        // currentState == Phase1, already false by the time this runs).
        // No scene change: the arena floor just drops out from under the
        // player (and, later, the Eye) into the room below, within this
        // same scene.
        if (arenaFloor != null)
        {
            yield return StartCoroutine(arenaFloor.Crumble());
        }

        // Set before waiting on the floor trigger, not after — Phase2WanderLoop
        // reads this state, so the Eye starts drifting around the room below
        // as soon as it exists, instead of sitting still until the player lands.
        currentState = EyeState.Phase2;
        StartCoroutine(Phase2WanderLoop());

        // Platforms/attacks only start once the player has actually landed on
        // the Phase 2 floor, not the moment they fall through — otherwise
        // they'd exist in time to catch the player mid-fall instead of the floor.
        if (phase2FloorTrigger != null)
        {
            yield return new WaitUntil(() => phase2FloorReached || phase2FloorTrigger.HasTriggered);
        }

        SetPhase2PlatformsActive(true);
        if (useAscension) StartCoroutine(Phase2AscensionLoop());
    }

    private void HandlePlayerReachedPhase2Floor()
    {
        phase2FloorReached = true;
    }

    // Drifts to a random spot in the Phase 2 room, sits there a while, then
    // picks a new one — same pattern as WanderLoop, kept as its own loop
    // (rather than reused) since it runs on different speed/pause/bounds.
    private IEnumerator Phase2WanderLoop()
    {
        while (currentState == EyeState.Phase2)
        {
            // The ascension moves it on its own meanwhile.
            if (isAscended)
            {
                yield return new WaitForFixedUpdate();
                continue;
            }

            Vector2 target = PickPhase2WanderTarget();

            bool arrived = false;
            while (currentState == EyeState.Phase2 && !arrived && !isAscended)
            {
                arrived = movement.MoveTowards(target, phase2WanderSpeed);
                yield return new WaitForFixedUpdate();
            }

            if (currentState != EyeState.Phase2) yield break;
            if (isAscended) continue;

            yield return new WaitForSeconds(Random.Range(phase2MinWanderPause, phase2MaxWanderPause));
        }
    }

    // =========================
    // PHASE 2 - ASCENSION
    // =========================

    private IEnumerator Phase2AscensionLoop()
    {
        float wait = firstAscendDelay;

        while (currentState == EyeState.Phase2)
        {
            yield return new WaitForSeconds(wait);
            if (currentState != EyeState.Phase2) yield break;

            yield return StartCoroutine(Ascension());
            wait = ascendEvery;
        }
    }

    private IEnumerator Ascension()
    {
        isAscended = true;
        if (health != null) health.Invulnerable = true;
        SetShield(true);
        sfxPlayer?.Play(ascendSound);

        float hoverY = arena.Phase2CeilingY - ascendHeightBelowCeiling;
        float leftX = arena.Phase2LeftBoundX + phase2WanderMarginX;
        float rightX = arena.Phase2RightBoundX - phase2WanderMarginX;

        // Straight up first.
        Vector2 top = new Vector2(Mathf.Clamp(transform.position.x, leftX, rightX), hoverY);
        while (currentState == EyeState.Phase2 && !movement.MoveTowards(top, ascendSpeed))
        {
            yield return new WaitForFixedUpdate();
        }

        // Hovers side to side along the top for as long as the safe-platform
        // sequence runs.
        StartCoroutine(SafePlatformSequence());
        bool goingRight = Random.value < 0.5f;
        while (currentState == EyeState.Phase2 && sequenceRunning)
        {
            Vector2 side = new Vector2(goingRight ? rightX : leftX, hoverY);
            if (movement.MoveTowards(side, ascendDriftSpeed)) goingRight = !goingRight;
            yield return new WaitForFixedUpdate();
        }

        // Back within reach: the normal wander picks it up from here.
        isAscended = false;
        if (health != null) health.Invulnerable = false;
        SetShield(false);
    }

    private void SetShield(bool on)
    {
        if (shieldAura == null && on && visualsRenderer != null)
        {
            shieldAura = gameObject.AddComponent<EyeShieldAura>();
            shieldAura.Init(visualsRenderer, auraMaterial, auraColor, auraSize, auraLightIntensity);
        }

        if (shieldAura == null) return;
        if (on) shieldAura.Show();
        else shieldAura.Hide();
    }

    private Vector2 PickPhase2WanderTarget()
    {
        if (arena == null) return transform.position;

        float minX = Mathf.Min(arena.Phase2LeftBoundX + phase2WanderMarginX, arena.Phase2RightBoundX - phase2WanderMarginX);
        float maxX = Mathf.Max(arena.Phase2RightBoundX - phase2WanderMarginX, arena.Phase2LeftBoundX + phase2WanderMarginX);

        float minY = Mathf.Min(arena.Phase2FloorY + phase2WanderMarginY, arena.Phase2CeilingY - phase2WanderMarginY);
        float maxY = Mathf.Max(arena.Phase2CeilingY - phase2WanderMarginY, arena.Phase2FloorY + phase2WanderMarginY);

        float x = Random.Range(minX, maxX);
        float y = Random.Range(minY, maxY);
        return new Vector2(x, y);
    }

    private void SetPhase2PlatformsActive(bool active)
    {
        foreach (GameObject platform in phase2Platforms)
        {
            if (platform != null)
            {
                platform.SetActive(active);
            }
        }
    }

    // =========================
    // PHASE 2 - SAFE PLATFORMS
    // =========================

    private IEnumerator SafePlatformSequence()
    {
        sequenceRunning = true;

        int count = safePlatforms != null ? safePlatforms.Length : 0;
        int perRound = Mathf.Clamp(safePerRound, 1, Mathf.Max(1, count - 1));

        for (int round = 0; round < roundsPerAscension && count > 1; round++)
        {
            if (currentState != EyeState.Phase2) break;

            System.Collections.Generic.List<int> safe = PickSafePlatforms(count, perRound);
            foreach (int i in safe)
            {
                if (safePlatforms[i] != null) safePlatforms[i].StartGlow(safeGlowColor, safeGlowLight, safeGlowRadius);
            }

            float warning = round == 0 ? firstWarningTime : laterWarningTime;
            float spikesAt = Mathf.Max(0f, warning - burstCrystalLead);
            yield return new WaitForSeconds(spikesAt);
            if (currentState != EyeState.Phase2) { StopAllGlows(); break; }

            SpawnBurstCrystals(safe, warning - spikesAt);
            yield return new WaitForSeconds(warning - spikesAt);
            if (currentState != EyeState.Phase2) { StopAllGlows(); break; }

            Burst(safe);
            StopAllGlows();

            if (round < roundsPerAscension - 1) yield return new WaitForSeconds(pauseBetweenRounds);
        }

        sequenceRunning = false;
    }

    // perRound random platforms - fully random, only never the exact same
    // set twice in a row (so every round asks for a move).
    private System.Collections.Generic.List<int> PickSafePlatforms(int count, int perRound)
    {
        System.Collections.Generic.List<int> picked = new System.Collections.Generic.List<int>();
        for (int attempt = 0; attempt < 20; attempt++)
        {
            picked.Clear();
            System.Collections.Generic.List<int> pool = new System.Collections.Generic.List<int>();
            for (int i = 0; i < count; i++) pool.Add(i);
            for (int n = 0; n < perRound; n++)
            {
                int k = Random.Range(0, pool.Count);
                picked.Add(pool[k]);
                pool.RemoveAt(k);
            }
            picked.Sort();

            bool same = picked.Count == lastSafe.Count;
            for (int i = 0; same && i < picked.Count; i++) same = picked[i] == lastSafe[i];
            if (!same) break;
        }

        lastSafe.Clear();
        lastSafe.AddRange(picked);
        return picked;
    }

    private void StopAllGlows()
    {
        if (safePlatforms == null) return;
        foreach (EyeSafePlatform platform in safePlatforms)
        {
            if (platform != null) platform.StopGlow();
        }
    }

    // Purely visual: crystal clusters along the whole floor and on every
    // platform that isn't safe this round. Under a safe platform the floor
    // ones are kept short enough not to poke through it.
    private void SpawnBurstCrystals(System.Collections.Generic.List<int> safe, float lead)
    {
        if (burstCrystalSprite == null || arena == null) return;

        // Same sorting layer/material as the platform tiles, just behind them.
        Material material = null;
        int layerId = 0, order = 0;
        foreach (EyeSafePlatform platform in safePlatforms)
        {
            if (platform == null || platform.Tilemap == null) continue;
            if (platform.Tilemap.TryGetComponent(out UnityEngine.Tilemaps.TilemapRenderer tiles))
            {
                material = tiles.sharedMaterial;
                layerId = tiles.sortingLayerID;
                order = tiles.sortingOrder + burstCrystalOrderOffset;
            }
            break;
        }

        float spriteHeight = burstCrystalSprite.bounds.size.y;
        float fullHeight = spriteHeight * burstCrystalScale;

        for (float x = arena.Phase2LeftBoundX + burstCrystalSpacing * 0.5f; x < arena.Phase2RightBoundX; x += burstCrystalSpacing)
        {
            float scale = burstCrystalScale;
            for (int i = 0; i < safePlatforms.Length; i++)
            {
                EyeSafePlatform platform = safePlatforms[i];
                if (platform == null || !safe.Contains(i)) continue;
                if (x < platform.MinX - 1f || x > platform.MaxX + 1f) continue;

                float room = platform.BottomY - arena.Phase2FloorY + burstCrystalSink - 0.1f;
                if (room < fullHeight) scale = Mathf.Min(scale, Mathf.Max(0f, room) / spriteHeight);
            }

            if (scale > 0.05f)
            {
                EyeBurstCrystal.Spawn(burstCrystalSprite, new Vector2(x, arena.Phase2FloorY - burstCrystalSink), scale,
                                      lead, burstCrystalHold, material, layerId, order);
            }
        }

        for (int i = 0; i < safePlatforms.Length; i++)
        {
            EyeSafePlatform platform = safePlatforms[i];
            if (platform == null || safe.Contains(i)) continue;

            float width = platform.MaxX - platform.MinX;
            int count = Mathf.Max(1, Mathf.RoundToInt(width / burstCrystalSpacing));
            for (int c = 0; c < count; c++)
            {
                float x = platform.MinX + width * (c + 0.5f) / count;
                EyeBurstCrystal.Spawn(burstCrystalSprite, new Vector2(x, platform.SurfaceY - burstCrystalSink), burstCrystalScale,
                                      lead, burstCrystalHold, material, layerId, order);
            }
        }
    }

    // The hit itself: one, only if the player is outside every safe zone.
    private void Burst(System.Collections.Generic.List<int> safe)
    {
        sfxPlayer?.Play(burstSound);
        StartCoroutine(BurstFlash());

        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject == null) return;
        if (!playerObject.TryGetComponent(out PlayerHealth playerHealth)) return;

        Collider2D body = playerObject.GetComponent<Collider2D>();
        Bounds bounds = body != null ? body.bounds : new Bounds(playerObject.transform.position, Vector3.one);

        foreach (int i in safe)
        {
            if (safePlatforms[i] != null && safePlatforms[i].Contains(bounds)) return;
        }

        // From below, slightly to one side, so the knockback throws them up.
        float side = Random.value < 0.5f ? -0.5f : 0.5f;
        playerHealth.TakeDamage(burstDamage, new Vector2(bounds.center.x + side, bounds.min.y - 1f), "Boss");
    }

    // A purple flash over the whole room as the crystals erupt.
    private IEnumerator BurstFlash()
    {
        if (arena == null) yield break;

        GameObject flashObject = new GameObject("CrystalBurstFlash");
        flashObject.transform.position = new Vector3(
            (arena.Phase2LeftBoundX + arena.Phase2RightBoundX) * 0.5f,
            (arena.Phase2FloorY + arena.Phase2CeilingY) * 0.5f, 0f);

        UnityEngine.Rendering.Universal.Light2D flash = flashObject.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
        flash.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
        flash.color = burstFlashColor;
        flash.pointLightInnerRadius = 0f;
        flash.pointLightOuterRadius = Mathf.Max(arena.Phase2RightBoundX - arena.Phase2LeftBoundX, arena.Phase2CeilingY - arena.Phase2FloorY);

        const float duration = 0.5f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            flash.intensity = burstFlashIntensity * (k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f);
            yield return null;
        }

        Destroy(flashObject);
    }

    // Same "wait for the animator to actually reach this state, then wait its
    // length" pattern used by BossAI/EnemyHealth, so summon timing always
    // matches the real clip length instead of a hardcoded duration.
    private IEnumerator WaitForAnimatorState(string stateName)
    {
        int safetyFrameLimit = 180;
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
