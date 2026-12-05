using UnityEngine;
using UnityEngine.UI;

// Fixed HUD boss health bar. Hidden until the fight starts (BossArenaController
// calls Show() on trigger enter), fills down as the boss takes damage, hides
// again once the boss dies. Same OnHealthChanged subscription pattern as
// PlayerHealthUI, just a single fill bar instead of per-mask icons.
public class BossHealthUI : MonoBehaviour
{
    // =========================
    // VARIABLES
    // =========================

    [SerializeField] private EnemyHealth bossHealth;
    [SerializeField] private GameObject barRoot;
    [SerializeField] private Image fillImage; // Image.Type = Filled
    // Off (default) = hidden until someone calls Show() (arena controllers).
    // On = visible from the start, for a scene with no fight trigger yet.
    [SerializeField] private bool showOnStart = false;

    [Header("Frenzy shake (New Game+)")]
    // While the boss is in its frenzy the bar trembles: a strong jolt when
    // it starts, settling into a steady tremble (UI pixels).
    [SerializeField] private float frenzyShake = 3f;
    [SerializeField] private float frenzyJoltShake = 10f;
    [SerializeField] private float frenzyJoltTime = 0.6f;

    private RectTransform shakeTarget;
    private Vector2 shakeBasePosition;
    private bool shaking;
    private float frenzyStartTime;

    // =========================
    // START
    // =========================
    private void Awake()
    {
        if (barRoot != null)
        {
            barRoot.SetActive(showOnStart);
        }
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    // =========================
    // FUNCTIONS
    // =========================

    // Points this bar at a different EnemyHealth after the fact — needed
    // when the target (e.g. the Eye, arriving via a mid-fight scene
    // transition) isn't part of this scene's saved data, so it can't be
    // wired through the Inspector like the normal Boss fight can.
    public void Bind(EnemyHealth health)
    {
        Unsubscribe();
        bossHealth = health;
        Subscribe();
        bossHealth?.RepublishHealth();
    }

    private void Subscribe()
    {
        if (bossHealth != null)
        {
            bossHealth.OnHealthChanged.AddListener(UpdateFill);
            bossHealth.OnDied.AddListener(Hide);
            bossHealth.OnFrenzyChanged += SetShaking;
        }
        SetShaking(bossHealth != null && bossHealth.InFrenzy);
    }

    private void Unsubscribe()
    {
        if (bossHealth != null)
        {
            bossHealth.OnHealthChanged.RemoveListener(UpdateFill);
            bossHealth.OnDied.RemoveListener(Hide);
            bossHealth.OnFrenzyChanged -= SetShaking;
        }
        SetShaking(false);
    }

    private void SetShaking(bool on)
    {
        if (shakeTarget == null && barRoot != null)
        {
            shakeTarget = barRoot.transform as RectTransform;
            if (shakeTarget != null) shakeBasePosition = shakeTarget.anchoredPosition;
        }
        if (shakeTarget == null || on == shaking) return;

        shaking = on;
        frenzyStartTime = Time.time;
        if (!on) shakeTarget.anchoredPosition = shakeBasePosition;
    }

    private void LateUpdate()
    {
        if (!shaking || shakeTarget == null) return;

        float t = Time.time - frenzyStartTime;
        float jolt = frenzyJoltTime > 0f ? Mathf.Clamp01(1f - t / frenzyJoltTime) : 0f;
        float strength = Mathf.Lerp(frenzyShake, frenzyJoltShake, jolt * jolt);
        Vector2 offset = new Vector2(
            Mathf.Sin(Time.time * 53f) + Mathf.Sin(Time.time * 97f) * 0.5f,
            Mathf.Sin(Time.time * 71f + 1.3f) * 0.6f) * strength;
        shakeTarget.anchoredPosition = shakeBasePosition + offset;
    }

    public void Show()
    {
        if (barRoot != null)
        {
            barRoot.SetActive(true);
        }
    }

    public void Hide()
    {
        SetShaking(false);
        if (barRoot != null)
        {
            barRoot.SetActive(false);
        }
    }

    private void UpdateFill(float currentHealth, float maxHealth)
    {
        if (fillImage == null) return;

        fillImage.fillAmount = maxHealth > 0f ? currentHealth / maxHealth : 0f;
    }
}
