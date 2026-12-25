using UnityEngine;

/// <summary>
/// Simple spike hazard.
/// 
/// On contact with the player:
/// - deals damage,
/// - triggers hazard recovery,
/// </summary>
public class SpikeHazard : MonoBehaviour
{
    [Header("Spike Damage")]
    [Min(0)]
    public int damage = 10;

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerHazardRecovery hazardRecovery = other.GetComponent<PlayerHazardRecovery>();
        if (hazardRecovery == null)
            return;

        hazardRecovery.HandleHazardHit(damage);
    }
}