using UnityEngine;
using UnityEngine.Events;

// Marks the floor of the room below the arena, where the player lands after
// EyeFloorCrumble drops them through. EyeAI waits for this to fire before
// spawning Phase 2's platforms — doing it any earlier (e.g. right when the
// crumble finishes) would mean the platforms already exist while the player
// is still mid-fall, so they'd land on one instead of reaching the floor.
[RequireComponent(typeof(Collider2D))]
public class EyePhase2FloorTrigger : MonoBehaviour
{
    // =========================
    // VARIABLES
    // =========================

    public UnityEvent OnPlayerReachedFloor;

    private bool hasTriggered = false;

    // Lets EyeAI check after the fact too, not only through the event.
    public bool HasTriggered => hasTriggered;

    // =========================
    // START
    // =========================
    private void Start()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    // =========================
    // FUNCTIONS
    // =========================
    // The trigger must stick out ABOVE the floor surface (it used to sit
    // just below it, so it only fired on landings fast enough to sink into
    // the floor for a physics step - a slower landing, e.g. after hitting
    // the Eye in mid-air, never set it off and Phase 2 never started).
    // Stay as well as Enter: a player already standing inside it counts too.
    private void OnTriggerEnter2D(Collider2D other) => Check(other);
    private void OnTriggerStay2D(Collider2D other) => Check(other);

    private void Check(Collider2D other)
    {
        if (hasTriggered) return;
        if (!other.CompareTag("Player")) return;

        hasTriggered = true;
        OnPlayerReachedFloor?.Invoke();
    }
}
