using UnityEngine;

// Trigger placed where a platforming section ends (Prefabs/
// PlatformCheckpointZoneEnd). Passing through it stops the active
// PlatformCheckpoint from catching hazard hits: from here on, spikes bump
// the player back to the last ground they stood on, as usual, instead of
// all the way back to the checkpoint.
//
// Dying still brings the player back to the checkpoint (so the section
// isn't lost), unless forgetCheckpointForDeath is on - then death goes back
// to the last SavePoint.
//
// Invisible in game; the box is drawn in the Scene view.
[RequireComponent(typeof(BoxCollider2D))]
public class PlatformCheckpointZoneEnd : MonoBehaviour
{
    [SerializeField] private bool forgetCheckpointForDeath = false;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        PlatformCheckpoint.EndZone(forgetCheckpointForDeath);
    }

    // =========================
    // DEBUG
    // =========================
    private void OnDrawGizmos()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (box == null) return;

        Gizmos.color = new Color(0.75f, 0.35f, 1f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.offset, box.size);
    }
}
