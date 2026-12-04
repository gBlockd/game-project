using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Handles melee hit detection for the player's attack hitbox.
/// 
/// This script:
/// - damages enemies that overlap the hitbox,
/// - prevents the same enemy from being hit multiple times during one attack,
/// - applies knockback to eligible enemies,
/// - consumes enemy marks when present,
/// - applies bonus damage and bonus energy for consuming a mark,
/// - refreshes projectile cooldown when a marked enemy is hit by melee,
/// - activates checkpoints hit by the player's melee attack,
/// - activates buttons hit by the player's melee attack.
/// </summary>
public class AttackHitbox : MonoBehaviour
{
    [Header("Damage")]
    public int damage = 10;
    public int markedBonusDamage = 30;

    [Header("References")]
    public PlayerProjectileAttack playerProjectileAttack;

    private readonly HashSet<EnemyHealth> enemiesHit = new HashSet<EnemyHealth>();
    private readonly HashSet<Checkpoint> checkpointsHit = new HashSet<Checkpoint>();
    private readonly HashSet<DoorButton> buttonsHit = new HashSet<DoorButton>();

    private Collider2D hitboxCollider;
    private Transform ownerTransform;
    private PlayerHealth ownerHealth;
    private PlayerEnergy ownerEnergy;

    private void Awake()
    {
        hitboxCollider = GetComponent<Collider2D>();
    }

    /// <summary>
    /// Assigns the player references used by detached hitboxes, such as ranged melee attacks.
    /// Regular child hitboxes can still fall back to GetComponentInParent.
    /// </summary>
    public void ConfigureOwner(Transform newOwnerTransform, PlayerHealth newOwnerHealth, PlayerProjectileAttack newPlayerProjectileAttack, PlayerEnergy newOwnerEnergy = null)
    {
        ownerTransform = newOwnerTransform;
        ownerHealth = newOwnerHealth;
        ownerEnergy = newOwnerEnergy;

        if (newPlayerProjectileAttack != null)
        {
            playerProjectileAttack = newPlayerProjectileAttack;
        }
    }

    private void OnEnable()
    {
        enemiesHit.Clear();
        checkpointsHit.Clear();
        buttonsHit.Clear();
        CheckForOverlappingObjects();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryInteract(other);
    }

    /// <summary>
    /// Checks all colliders currently overlapping this hitbox and applies hit behavior.
    ///
    /// This is public so moving hitboxes can scan after they move, instead of relying
    /// only on trigger-enter events that may miss fast transform-based movement.
    /// </summary>
    public void CheckForOverlappingObjects()
    {
        if (hitboxCollider == null)
        {
            hitboxCollider = GetComponent<Collider2D>();
        }

        if (hitboxCollider == null)
            return;

        Physics2D.SyncTransforms();

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = true;

        Collider2D[] results = new Collider2D[10];
        int count = hitboxCollider.Overlap(filter, results);

        for (int i = 0; i < count; i++)
        {
            TryInteract(results[i]);
        }
    }

    private void TryInteract(Collider2D other)
    {
        TryActivateCheckpoint(other);
        TryActivateButton(other);
        TryDamageEnemy(other);
    }

    private void TryActivateCheckpoint(Collider2D other)
    {
        Checkpoint checkpoint = other.GetComponent<Checkpoint>();
        if (checkpoint == null)
            return;

        if (checkpointsHit.Contains(checkpoint))
            return;

        PlayerHealth playerHealth = GetOwnerHealth();
        if (playerHealth == null)
            return;

        checkpoint.Activate(playerHealth);
        checkpointsHit.Add(checkpoint);
    }

    private void TryActivateButton(Collider2D other)
    {
        DoorButton button = other.GetComponent<DoorButton>();
        if (button == null)
            return;

        if (buttonsHit.Contains(button))
            return;

        button.Activate();
        buttonsHit.Add(button);
    }

    
    private void TryDamageEnemy(Collider2D other)
    {
        EnemyHealth enemy = other.GetComponent<EnemyHealth>();
    
        if (enemy == null || enemiesHit.Contains(enemy))
            return;
    
        EnemyMark enemyMark = other.GetComponent<EnemyMark>();
    
        bool markedCombo = enemyMark != null && enemyMark.IsMarked;
    
        int totalDamage = damage;
    
        if (markedCombo)
        {
            totalDamage += markedBonusDamage;
        }
    
        // Resolve the entire attack as one damage operation.
        if (!enemy.TryTakeDamage(totalDamage))
            return;
    
        enemiesHit.Add(enemy);
    
        // Knockback only applies to surviving enemies.
        if (!enemy.IsDead)
        {
            Vector2 playerPosition = GetOwnerPosition();
    
            FlyingEnemyKnockback flyingKnockback =
                other.GetComponent<FlyingEnemyKnockback>();
    
            if (flyingKnockback != null)
            {
                flyingKnockback.ApplyKnockback(playerPosition);
            }
    
            CrawlerEnemyKnockback crawlerKnockback =
                other.GetComponent<CrawlerEnemyKnockback>();
    
            if (crawlerKnockback != null)
            {
                crawlerKnockback.ApplyKnockback(playerPosition);
            }
        }
    
        PlayerEnergy playerEnergy = GetOwnerEnergy();
    
        if (playerEnergy != null)
        {
            playerEnergy.AddEnergy(playerEnergy.meleeHitEnergy);
        }
    
        if (markedCombo)
        {
            enemyMark.ConsumeMark();
    
            if (playerProjectileAttack != null)
            {
                playerProjectileAttack.RefreshProjectileCooldown();
            }
    
            if (playerEnergy != null)
            {
                playerEnergy.AddEnergy(
                    playerEnergy.markedComboBonusEnergy
                );
            }
        }
    }


    private PlayerHealth GetOwnerHealth()
    {
        if (ownerHealth != null)
            return ownerHealth;

        return GetComponentInParent<PlayerHealth>();
    }

    private PlayerEnergy GetOwnerEnergy()
    {
        if (ownerEnergy != null)
            return ownerEnergy;

        return GetComponentInParent<PlayerEnergy>();
    }

    private Vector2 GetOwnerPosition()
    {
        if (ownerTransform != null)
            return ownerTransform.position;

        if (transform.parent != null)
            return transform.parent.position;

        return transform.position;
    }
}
