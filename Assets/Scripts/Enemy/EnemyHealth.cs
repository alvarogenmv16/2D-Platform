using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class EnemyHealth : MonoBehaviour
{
    // =========================
    // VARIABLES
    // =========================

    [SerializeField] private float maxHealth = 40f;
    [SerializeField] private Animator animator;
    [SerializeField] private MonoBehaviour[] aiComponentsToDisable;

    // Optional listeners (e.g. a boss health bar, arena controller). Walker/Flyer
    // leave these unused — same opt-in pattern as PlayerHealth's events.
    public UnityEvent<float, float> OnHealthChanged; // (currentHealth, maxHealth)
    public UnityEvent OnDied;

    [Header("Knockback")]
    [SerializeField] private float knockbackForceX = 8f;
    [SerializeField] private float knockbackForceY = 4f;
    [SerializeField] private float knockbackDuration = 0.5f;

    [Header("Fall before death (flying enemies)")]
    [SerializeField] private bool fallsBeforeDeath = false;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float fallGravityScale = 3f;

    [Header("Hit sound (optional)")]
    // Plays on every non-lethal hit - e.g. Hound1's laugh, telling the
    // player their sword does nothing. Empty = silent, as before.
    [SerializeField] private SfxPlayer sfxPlayer;
    [SerializeField] private AudioClip hitSound;
    // Minimum time between two hit sounds, so a combo doesn't stack them.
    [SerializeField] private float hitSoundCooldown = 0.8f;

    private float currentHealth;
    private bool started;
    private bool hasBaseMaxHealth;
    private float baseMaxHealth;
    private float lastHitSoundTime = float.NegativeInfinity;
    private bool isDead = false;
    private Rigidbody2D rb;
    private Collider2D col;

    // =========================
    // START
    // =========================
    private void Start()
    {
        currentHealth = maxHealth;
        started = true;
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
    }

    // =========================
    // FUNCTIONS
    // =========================

    // Re-fires OnHealthChanged with the current values, unprompted by any
    // actual damage. Used when a health bar binds to this EnemyHealth after
    // the fact (e.g. the Eye's Phase 2 UI, bound once it arrives in a scene
    // it wasn't originally part of) so it shows the real value immediately
    // instead of a stale default until the next hit lands.
    // New Game+ (NewGamePlus.ApplyHealth): more health. Meant for Awake,
    // before Start fills it up; later on it scales the current health too.
    public void MultiplyMaxHealth(float multiplier)
    {
        if (!hasBaseMaxHealth) { baseMaxHealth = maxHealth; hasBaseMaxHealth = true; }
        maxHealth *= multiplier;
        if (started) currentHealth *= multiplier;
    }

    // Back to the max health it had before any MultiplyMaxHealth (the
    // Warden's New Game+ revive). The current health is left as it is.
    public void RestoreBaseMaxHealth()
    {
        if (hasBaseMaxHealth) maxHealth = baseMaxHealth;
    }

    // New Game+ frenzy, set by the boss's AI. BossHealthUI shakes the bar
    // while it's on.
    public bool InFrenzy { get; private set; }
    public event System.Action<bool> OnFrenzyChanged;

    public void StartFrenzy()
    {
        if (InFrenzy) return;
        InFrenzy = true;
        OnFrenzyChanged?.Invoke(true);
    }

    public void EndFrenzy()
    {
        if (!InFrenzy) return;
        InFrenzy = false;
        OnFrenzyChanged?.Invoke(false);
    }

    public void RepublishHealth()
    {
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    // Dead but not gone yet (falling, playing its death animation): attacks
    // shouldn't count against it any more - PlayerAttackHitbox skips it, so
    // it can't be farmed for heal power either.
    public bool IsDead => isDead;

    // Set from code while an enemy is out of the fight for a moment (the
    // Eye's ascension in Phase 2): hits are ignored, and PlayerAttackHitbox
    // doesn't give heal power for them either.
    public bool Invulnerable { get; set; }

    public void TakeDamage(float amount, Vector2 hitSourcePosition)
    {
        if (isDead || Invulnerable) return;

        currentHealth -= amount;
        Debug.Log($"Enemy took {amount} damage. Current health: {currentHealth}/{maxHealth}");

        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0f)
        {
            Die();
        }
        else
        {
            PlayHitSound();
            StartCoroutine(KnockbackRoutine(hitSourcePosition));
        }
    }

    // Instant death regardless of remaining health - for deaths that don't
    // come from damage (e.g. HoundAI slamming into a HoundBreakableWall).
    public void Kill()
    {
        if (isDead) return;

        currentHealth = 0f;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        Die();
    }

    private void PlayHitSound()
    {
        if (sfxPlayer == null || hitSound == null) return;
        if (Time.time - lastHitSoundTime < hitSoundCooldown) return;

        lastHitSoundTime = Time.time;
        sfxPlayer.Play(hitSound);
    }

    private IEnumerator KnockbackRoutine(Vector2 hitSourcePosition)
    {
        float direction = Mathf.Sign(transform.position.x - hitSourcePosition.x);
        if (direction == 0f) direction = -1f;

        SetAiComponentsEnabled(false);

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(direction * knockbackForceX, knockbackForceY);
        }

        yield return new WaitForSeconds(knockbackDuration);

        if (!isDead)
        {
            SetAiComponentsEnabled(true);
        }
    }

    // Set from code by an enemy that can come back from its "death" (the
    // Warden's third phase). Called when health reaches 0: returning true
    // means it handles that itself - nothing of the real death happens (no
    // OnDied, no death animation, not destroyed, not counted). It stays
    // "dead" (can't be hit) until it calls Revive.
    public System.Func<bool> InterceptDeath;

    // Back from an intercepted death: health refills from 0 to max over
    // refillTime (the boss bar fills up with it), and it can be hit again
    // once it's full.
    public void Revive(float refillTime)
    {
        StartCoroutine(ReviveRoutine(refillTime));
    }

    private IEnumerator ReviveRoutine(float refillTime)
    {
        for (float t = 0f; t < refillTime; t += Time.deltaTime)
        {
            currentHealth = maxHealth * (t / refillTime);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            yield return null;
        }

        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        isDead = false;
    }

    private void Die()
    {
        isDead = true;
        if (InterceptDeath != null && InterceptDeath()) return;

        Debug.Log("Enemy died!");
        AchievementTracker.EnemyKilled();
        RunStats.EnemyDefeated();

        OnDied?.Invoke();
        StartCoroutine(DeathSequence());
    }

    private IEnumerator DeathSequence()
    {
        SetAiComponentsEnabled(false);

        // Flying enemies need to fall to the ground FIRST, so the death
        // animation plays on the floor, not floating mid-air. Ground
        // enemies skip this entirely (fallsBeforeDeath is false for them).
        if (fallsBeforeDeath)
        {
            yield return StartCoroutine(FallToGround());
        }

        if (rb != null) rb.simulated = false;
        if (col != null) col.enabled = false;

        if (animator != null)
        {
            // Clear persistent bool parameters (e.g. IsAttacking) so an Any State
            // transition gated by one of them can't fire again and override EnemyDeath.
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.type == AnimatorControllerParameterType.Bool)
                {
                    animator.SetBool(param.name, false);
                }
            }

            animator.SetTrigger("DieTrigger");

            int safetyFrameLimit = 60;
            int framesWaited = 0;

            while (!animator.GetCurrentAnimatorStateInfo(0).IsName("EnemyDeath") && framesWaited < safetyFrameLimit)
            {
                framesWaited++;
                yield return null;
            }

            float deathAnimationLength = animator.GetCurrentAnimatorStateInfo(0).length;
            yield return new WaitForSeconds(deathAnimationLength);
        }

        Destroy(gameObject);
    }

    private IEnumerator FallToGround()
    {
        if (rb == null) yield break;

        if (col != null) col.isTrigger = false;

        rb.gravityScale = fallGravityScale;

        bool grounded = false;
        float fallSafetyTimer = 0f;
        float maxFallWaitTime = 2f; // safety fallback

        while (!grounded && fallSafetyTimer < maxFallWaitTime)
        {
            grounded = groundCheck != null &&
                    Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

            fallSafetyTimer += Time.deltaTime;
            yield return null;
        }

        rb.linearVelocity = Vector2.zero;
    }

    private void SetAiComponentsEnabled(bool enabled)
    {
        foreach (MonoBehaviour component in aiComponentsToDisable)
        {
            if (component != null)
            {
                component.enabled = enabled;
            }
        }
    }
}