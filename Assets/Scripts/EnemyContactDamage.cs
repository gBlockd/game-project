
using UnityEngine;

public class EnemyContactDamage : MonoBehaviour
{
    [Header("Contact Damage")]
    public int contactDamage = 10;
    public float damageCooldown = 0.5f;

    private float lastDamageTime = -999f;

    private IContactDamagePolicy damagePolicy;

    private void Awake()
    {
        damagePolicy =
            GetComponentInParent<IContactDamagePolicy>();
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        PlayerHealth playerHealth =
            other.GetComponent<PlayerHealth>();

        TryDamagePlayer(playerHealth);
    }

    public void TryDamagePlayer(PlayerHealth playerHealth)
    {
        if (playerHealth == null)
            return;

        if (damagePolicy != null &&
            !damagePolicy.CanDealContactDamage)
            return;

        if (Time.time < lastDamageTime + damageCooldown)
            return;

        playerHealth.TakeDamage(contactDamage);

        lastDamageTime = Time.time;
    }
}
