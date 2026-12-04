
using UnityEngine;

public class EncounterDoorTriggerZone : MonoBehaviour
{
    [SerializeField] private EncounterController encounter;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (encounter == null)
            return;

        PlayerMovement player =
            other.GetComponent<PlayerMovement>();

        if (player == null)
            return;

        encounter.BeginEncounter();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;

        Collider2D col = GetComponent<Collider2D>();

        if (col is BoxCollider2D box)
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.offset, box.size);
        }
    }
}
