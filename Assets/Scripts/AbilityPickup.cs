
using UnityEngine;

/// <summary>
/// Temporary world-based progression unlock.
/// Will eventually be replaced by faith allocation.
/// </summary>
public class AbilityPickup : MonoBehaviour
{
    [Header("Ability")]
    public PlayerAbilityType abilityType;

    [Header("Pickup")]
    public string pickupId;

    private void Start()
    {
        GameStateManager state = GameStateManager.Instance;

        if (state != null &&
            state.IsAbilityUnlocked(abilityType))
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerHealth player = other.GetComponent<PlayerHealth>();

        if (player == null || player.IsDead)
            return;

        GameStateManager state = GameStateManager.Instance;

        if (state == null)
            return;

        if (state.IsAbilityUnlocked(abilityType))
        {
            Destroy(gameObject);
            return;
        }

        state.UnlockAbility(abilityType);

        PlayerUpgradeFeedback feedback =
            other.GetComponent<PlayerUpgradeFeedback>();

        if (feedback != null)
            feedback.PlayUpgradeFeedback();

        Destroy(gameObject);
    }
}
