
using System;
using System.Collections.Generic;
using UnityEngine;

public enum PlayerHitKind
{
    Melee,
    Projectile
}

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerHealth))]
public class PlayerCombat : MonoBehaviour
{
    [Header("Energy Rewards")]
    [Min(0)] public int meleeHitEnergy = 5;
    [Min(0)] public int projectileHitEnergy = 3;
    [Min(0)] public int markedComboBonusEnergy = 3;

    private PlayerHealth health;
    private PlayerEnergy energy;
    private PlayerControlLock controlLock;

    private readonly HashSet<object> rangedMeleeOverrides =
        new HashSet<object>();

    private readonly HashSet<object> projectileBlockers =
        new HashSet<object>();

    public PlayerHealth Health => health;

    public event Action MarkedComboResolved;

    public bool HasCapability(PlayerCapability capability)
    {
        return GameStateManager.Instance != null &&
            GameStateManager.Instance.Capabilities.Has(capability);
    }

    public bool CanStartAttacks =>
        isActiveAndEnabled &&
        health != null &&
        !health.IsDead &&
        (controlLock == null || !controlLock.IsInputLocked);

    public bool IsRangedMeleeForced =>
        rangedMeleeOverrides.Count > 0;

    public bool CanUseRangedMelee =>
        IsRangedMeleeForced ||
        HasCapability(PlayerCapability.RangedMelee);

    public bool CanUseProjectile =>
        HasCapability(PlayerCapability.Projectile) &&
        projectileBlockers.Count == 0;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        energy = GetComponent<PlayerEnergy>();
        controlLock = GetComponent<PlayerControlLock>();
    }

    // =========================================
    // TEMPORARY COMBAT RESTRICTIONS
    // =========================================

    public void SetRangedMeleeForced(object source, bool forced)
    {
        SetSource(rangedMeleeOverrides, source, forced);
    }

    public void SetProjectileBlocked(object source, bool blocked)
    {
        SetSource(projectileBlockers, source, blocked);
    }

    private static void SetSource(
        HashSet<object> sources,
        object source,
        bool active)
    {
        if (source == null)
            return;

        if (active)
            sources.Add(source);
        else
            sources.Remove(source);
    }

    // =========================================
    // HIT RESOLUTION
    // =========================================

    public bool TryResolveHit(
        EnemyHealth enemy,
        PlayerHitKind kind,
        int damage,
        int markedBonusDamage = 0,
        float markDuration = 0f)
    {
        if (enemy == null ||
            health == null ||
            health.IsDead ||
            damage <= 0)
        {
            return false;
        }

        EnemyMark mark = enemy.GetComponent<EnemyMark>();

        bool markedCombo =
            kind == PlayerHitKind.Melee &&
            HasCapability(PlayerCapability.MarkCombo) &&
            mark != null &&
            mark.IsMarked;

        int totalDamage = damage;

        if (markedCombo)
        {
            totalDamage = (int)Math.Min(
                int.MaxValue,
                (long)damage + Mathf.Max(0, markedBonusDamage)
            );
        }

        if (!enemy.TryTakeDamage(totalDamage))
            return false;

        if (kind == PlayerHitKind.Melee)
        {
            ResolveMeleeEffects(enemy, mark, markedCombo);
        }
        else if (kind == PlayerHitKind.Projectile)
        {
            ResolveProjectileEffects(enemy, mark, markDuration);
        }

        return true;
    }

    private void ResolveMeleeEffects(
        EnemyHealth enemy,
        EnemyMark mark,
        bool markedCombo)
    {
        if (!enemy.IsDead)
        {
            IEnemyKnockback knockback =
                enemy.GetComponent<IEnemyKnockback>();

            knockback?.ApplyKnockback(transform.position);
        }

        if (energy != null)
            energy.AddEnergy(meleeHitEnergy);

        if (!markedCombo)
            return;

        if (mark != null)
            mark.ConsumeMark();

        if (energy != null &&
            HasCapability(PlayerCapability.MarkEnergyBonus))
        {
            energy.AddEnergy(markedComboBonusEnergy);
        }

        MarkedComboResolved?.Invoke();
    }

    private void ResolveProjectileEffects(
        EnemyHealth enemy,
        EnemyMark mark,
        float markDuration)
    {
        if (energy != null)
            energy.AddEnergy(projectileHitEnergy);

        if (!enemy.IsDead &&
            mark != null &&
            markDuration > 0f &&
            HasCapability(PlayerCapability.ProjectileMark))
        {
            mark.ApplyMark(markDuration);
        }
    }
}
