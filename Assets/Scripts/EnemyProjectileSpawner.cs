
using UnityEngine;

/// <summary>
/// Shared utility for spawning and initializing
/// enemy projectiles.
/// </summary>
public static class EnemyProjectileSpawner
{
    public static void Spawn(
        GameObject prefab,
        Transform spawnPoint,
        Vector2 direction
    )
    {
        if (prefab == null || spawnPoint == null)
            return;

        GameObject projectileObject = Object.Instantiate(
            prefab,
            spawnPoint.position,
            Quaternion.identity
        );

        IEnemyProjectile projectile =
            projectileObject.GetComponent<IEnemyProjectile>();

        if (projectile == null)
        {
            Debug.LogError(
                $"Projectile prefab '{prefab.name}' does not " +
                "implement IEnemyProjectile.",
                prefab
            );

            Object.Destroy(projectileObject);
            return;
        }

        projectile.Initialize(direction);
    }

    public static void FireAt(
        GameObject prefab,
        Transform spawnPoint,
        Vector2 target,
        Vector2 fallbackDirection
    )
    {
        if (prefab == null || spawnPoint == null)
            return;

        Vector2 direction = GetAimDirection(
            spawnPoint,
            target,
            fallbackDirection
        );

        Spawn(prefab, spawnPoint, direction);
    }

    public static void FirePairAt(
        GameObject prefab,
        Transform spawnPoint,
        Vector2 target,
        float spreadAngle,
        Vector2 fallbackDirection
    )
    {
        if (prefab == null || spawnPoint == null)
            return;

        Vector2 direction = GetAimDirection(
            spawnPoint,
            target,
            fallbackDirection
        );

        Spawn(
            prefab,
            spawnPoint,
            RotateDirection(direction, spreadAngle)
        );

        Spawn(
            prefab,
            spawnPoint,
            RotateDirection(direction, -spreadAngle)
        );
    }

    private static Vector2 GetAimDirection(
        Transform spawnPoint,
        Vector2 target,
        Vector2 fallbackDirection
    )
    {
        Vector2 direction =
            (target - (Vector2)spawnPoint.position).normalized;

        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = fallbackDirection.normalized;
        }

        return direction;
    }

    public static Vector2 RotateDirection(
        Vector2 direction,
        float degrees
    )
    {
        float radians = degrees * Mathf.Deg2Rad;

        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);

        return new Vector2(
            direction.x * cos - direction.y * sin,
            direction.x * sin + direction.y * cos
        ).normalized;
    }
}
