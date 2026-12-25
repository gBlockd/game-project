
using System.Collections.Generic;
using UnityEngine;

public class AttackHitbox : MonoBehaviour
{
    [Header("Damage")]
    [Min(0)]
    public int damage = 10;
    [Min(0)]
    public int markedBonusDamage = 30;

    private readonly HashSet<EnemyHealth> enemiesHit =
        new HashSet<EnemyHealth>();

    private readonly HashSet<Checkpoint> checkpointsHit =
        new HashSet<Checkpoint>();

    private readonly HashSet<DoorButton> buttonsHit =
        new HashSet<DoorButton>();

    private readonly List<Collider2D> overlapResults =
        new List<Collider2D>();

    private Collider2D hitboxCollider;
    private PlayerCombat ownerCombat;

    private void Awake()
    {
        hitboxCollider = GetComponent<Collider2D>();
    }

    public void ConfigureOwner(PlayerCombat combat)
    {
        ownerCombat = combat;
    }

    private PlayerCombat GetOwnerCombat()
    {
        if (ownerCombat != null)
            return ownerCombat;

        return GetComponentInParent<PlayerCombat>();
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

    public void CheckForOverlappingObjects()
    {
        if (hitboxCollider == null)
            hitboxCollider = GetComponent<Collider2D>();

        if (hitboxCollider == null)
            return;

        Physics2D.SyncTransforms();

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = true;

        overlapResults.Clear();

        int count = hitboxCollider.Overlap(
            filter,
            overlapResults
        );

        for (int i = 0; i < count; i++)
        {
            TryInteract(overlapResults[i]);
        }
    }

    public void ReportSweptContact(Collider2D other)
    {
        TryInteract(other);
    }

    private void TryInteract(Collider2D other)
    {
        if (other == null)
            return;

        PlayerCombat combat = GetOwnerCombat();

        if (combat == null ||
            combat.Health == null ||
            combat.Health.IsDead)
        {
            return;
        }

        TryActivateCheckpoint(other, combat.Health);
        TryActivateButton(other);
        TryDamageEnemy(other, combat);
    }

    private void TryActivateCheckpoint(
        Collider2D other,
        PlayerHealth health)
    {
        Checkpoint checkpoint = other.GetComponent<Checkpoint>();

        if (checkpoint != null && checkpointsHit.Add(checkpoint))
        {
            checkpoint.Activate(health);
        }
    }

    private void TryActivateButton(Collider2D other)
    {
        DoorButton button = other.GetComponent<DoorButton>();

        if (button != null && buttonsHit.Add(button))
        {
            button.Activate();
        }
    }

    private void TryDamageEnemy(
        Collider2D other,
        PlayerCombat combat)
    {
        EnemyHealth enemy = other.GetComponent<EnemyHealth>();

        if (enemy == null || !enemiesHit.Add(enemy))
            return;

        bool accepted = combat.TryResolveHit(
            enemy,
            PlayerHitKind.Melee,
            damage,
            markedBonusDamage
        );

        if (!accepted)
            enemiesHit.Remove(enemy);
    }
}
