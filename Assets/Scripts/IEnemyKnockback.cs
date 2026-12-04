using UnityEngine;

/// enemy's ability to respond to knockback

public interface IEnemyKnockback
{
    void ApplyKnockback(Vector2 attackerPosition);
}