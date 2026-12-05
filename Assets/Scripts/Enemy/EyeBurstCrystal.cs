using UnityEngine;

// One crystal cluster of the Eye's Phase 2 burst (Level 2's crystal spikes,
// eye_spikes0), purely visual - EyeAI works out the damage. Created from
// code by EyeAI.SpawnBurstCrystals; animates itself and is destroyed after:
//   peek    - just the tips show and tremble (warning, leadTime)
//   erupt   - shoots up out of the ground with a small overshoot
//   hold    - stays up a moment
//   retract - sinks back into the ground and fades
// The sprite is pivoted at its centre, so it sits on a child raised by half
// its height: scaling this object's Y then grows it from its base.
public class EyeBurstCrystal : MonoBehaviour
{
    private const float PeekHeight = 0.14f;
    // Warning tremble: sideways shake (units, growing from start to end),
    // the tips jolting up out of the ground (fraction of the full height)
    // and a slight wobble (degrees).
    private const float ShakeStart = 0.05f;
    private const float ShakeEnd = 0.16f;
    private const float PeekJolt = 0.1f;
    private const float WobbleDegrees = 4f;
    private const float EruptTime = 0.12f;
    private const float SettleTime = 0.08f;
    private const float RetractTime = 0.35f;

    private SpriteRenderer body;
    private float scale;
    private float leadTime;
    private float holdTime;
    private float startTime;
    private float baseX;

    public static EyeBurstCrystal Spawn(Sprite sprite, Vector2 basePosition, float scale, float leadTime, float holdTime,
                                        Material material, int sortingLayerId, int sortingOrder)
    {
        GameObject root = new GameObject("BurstCrystal");
        root.transform.position = basePosition;

        GameObject spriteObject = new GameObject("Sprite");
        spriteObject.transform.SetParent(root.transform, false);
        spriteObject.transform.localPosition = new Vector3(0f, sprite.bounds.size.y * 0.5f - sprite.bounds.center.y, 0f);

        SpriteRenderer body = spriteObject.AddComponent<SpriteRenderer>();
        body.sprite = sprite;
        if (material != null) body.sharedMaterial = material;
        body.sortingLayerID = sortingLayerId;
        body.sortingOrder = sortingOrder;
        body.flipX = Random.value < 0.5f; // a bit of variety along a row

        EyeBurstCrystal crystal = root.AddComponent<EyeBurstCrystal>();
        crystal.body = body;
        crystal.scale = scale;
        crystal.leadTime = leadTime;
        crystal.holdTime = holdTime;
        crystal.startTime = Time.time;
        crystal.baseX = basePosition.x;
        crystal.Apply(PeekHeight, 1f, 0f);
        return crystal;
    }

    private void Update()
    {
        float t = Time.time - startTime;

        if (t < leadTime)
        {
            // Tips showing and trembling harder and harder until they burst:
            // side-to-side shake, a slight wobble, and the tips jolting up
            // and down out of the ground.
            float k = leadTime > 0f ? t / leadTime : 1f;
            float strength = Mathf.Lerp(ShakeStart, ShakeEnd, k * k);
            float shake = (Mathf.Sin(t * 75f) + Mathf.Sin(t * 131f) * 0.5f) * strength;
            float jolt = Mathf.Abs(Mathf.Sin(t * 47f)) * PeekJolt * (0.4f + 0.6f * k);
            Apply(PeekHeight + jolt, 1f, shake);
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 60f) * WobbleDegrees * (0.3f + 0.7f * k));
            return;
        }

        transform.rotation = Quaternion.identity;

        t -= leadTime;
        if (t < EruptTime) { Apply(Mathf.Lerp(PeekHeight, 1.12f, t / EruptTime), 1f, 0f); return; }

        t -= EruptTime;
        if (t < SettleTime) { Apply(Mathf.Lerp(1.12f, 1f, t / SettleTime), 1f, 0f); return; }

        t -= SettleTime;
        if (t < holdTime) { Apply(1f, 1f, 0f); return; }

        t -= holdTime;
        if (t < RetractTime)
        {
            float k = t / RetractTime;
            Apply(Mathf.Lerp(1f, 0f, k * k), 1f - k, 0f);
            return;
        }

        Destroy(gameObject);
    }

    private void Apply(float height, float alpha, float shakeX)
    {
        transform.position = new Vector3(baseX + shakeX, transform.position.y, transform.position.z);
        transform.localScale = new Vector3(scale, scale * Mathf.Max(0.001f, height), 1f);

        Color c = body.color;
        c.a = alpha;
        body.color = c;
    }
}
