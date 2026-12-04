using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerHazardRecovery : MonoBehaviour
{
    [Header("Hazard Recovery")]
    public float recoveryPauseDuration = 1f;

    private PlayerHealth playerHealth;
    private PlayerMovement playerMovement;
    private PlayerControlLock controlLock;
    private bool isRecovering;

    private Vector2 currentRecoveryPosition;

    public bool IsRecovering => isRecovering;

    private void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();
        playerMovement = GetComponent<PlayerMovement>();
        controlLock = GetComponent<PlayerControlLock>();
        currentRecoveryPosition = transform.position;
    }

    /// <summary>
    /// Sets the current recovery position using a matching HazardRecoveryPoint ID.
    /// </summary>
    public void SetRecoveryPointById(string recoveryPointId)
    {
        if (string.IsNullOrWhiteSpace(recoveryPointId))
            return;

        HazardRecoveryPoint[] recoveryPoints = FindObjectsByType<HazardRecoveryPoint>();

        for (int i = 0; i < recoveryPoints.Length; i++)
        {
            if (recoveryPoints[i].recoveryPointId == recoveryPointId)
            {
                currentRecoveryPosition = recoveryPoints[i].transform.position;
                return;
            }
        }

        Debug.LogWarning("No HazardRecoveryPoint found with ID: " + recoveryPointId);
    }

    public void HandleHazardHit(int damage)
    {
        if (isRecovering)
            return;

        if (playerHealth == null || playerHealth.IsDead)
            return;

        StartCoroutine(HazardRecoveryRoutine(damage));
    }

    private IEnumerator HazardRecoveryRoutine(int damage)
    {
        isRecovering = true;

        ResetProjectileChargers();

        Vector2 returnPosition = currentRecoveryPosition;

        playerHealth.TakeDamage(damage);

        // If the hit killed the player, let the normal death/respawn flow handle it.
        if (playerHealth.IsDead)
        {
            isRecovering = false;
            yield break;
        }

        FreezePlayer();

        yield return new WaitForSeconds(recoveryPauseDuration);

        if (playerHealth.IsDead)
        {
            UnfreezePlayer();
            isRecovering = false;
            yield break;
        }

        transform.position = returnPosition;

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        if (playerMovement != null)
        {
            playerMovement.ResetMomentum();
        }

        UnfreezePlayer();

        isRecovering = false;
    }

    private void ResetProjectileChargers()
    {
        ProjectileChargerEnemy[] projectileChargers = FindObjectsByType<ProjectileChargerEnemy>();

        for (int i = 0; i < projectileChargers.Length; i++)
        {
            projectileChargers[i].ResetAttackLoop();
        }
    }

    private void FreezePlayer()
    {
        controlLock.Acquire(
            PlayerControlLock.Reason.HazardRecovery
        );
    }

    private void UnfreezePlayer()
    {
        controlLock.Release(
            PlayerControlLock.Reason.HazardRecovery
        );
    }
}