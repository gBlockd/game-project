using System;
using System.Collections.Generic;
using UnityEngine;
public sealed class RunLifeState
{
    private readonly HashSet<string> killedEnemyIds =
        new HashSet<string>(StringComparer.Ordinal);

    public int CurrentHealth { get; private set; } = 100;

    public void SetHealth(int health, int maxHealth)
    {
        CurrentHealth = Mathf.Clamp(health, 0, Mathf.Max(1, maxHealth));
    }

    public void Reset(int maxHealth)
    {
        SetHealth(maxHealth, maxHealth);
        ClearKilledEnemies();
    }

    public void RegisterKilledEnemy(string id)
    {
        if (!string.IsNullOrWhiteSpace(id))
            killedEnemyIds.Add(id);
    }

    public bool IsEnemyKilled(string id)
    {
        return !string.IsNullOrWhiteSpace(id) && killedEnemyIds.Contains(id);
    }

    public void ClearKilledEnemies()
    {
        killedEnemyIds.Clear();
    }
}
