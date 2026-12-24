
using System.Collections;
using UnityEngine;

public class PlayerHazardRecovery : MonoBehaviour
{
    [Header("Hazard Recovery")]
    public float recoveryPauseDuration = 1f;

    private PlayerHealth playerHealth;
    private PlayerControlLock controlLock;
    private bool isRecovering;

    private Vector2 currentRecoveryPosition;

    public bool IsRecovering => isRecovering;
    public Vector2 RecoveryPosition => currentRecoveryPosition;

    public event System.Action HazardRecoveryStarted;

    private void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();
        controlLock = GetComponent<PlayerControlLock>();

        currentRecoveryPosition = transform.position;
    }

    public void SetRecoveryPosition(Vector2 position)
    {
        currentRecoveryPosition = position;
    }

    public void SetRecoveryPointById(string recoveryPointId)
    {
        if (string.IsNullOrWhiteSpace(recoveryPointId))
            return;

        HazardRecoveryPoint[] recoveryPoints =
            FindObjectsByType<HazardRecoveryPoint>();

        for (int i = 0; i < recoveryPoints.Length; i++)
        {
            if (recoveryPoints[i].recoveryPointId == recoveryPointId)
            {
                currentRecoveryPosition =
                    recoveryPoints[i].transform.position;

                return;
            }
        }

        Debug.LogWarning(
            "No HazardRecoveryPoint found with ID: "
            + recoveryPointId
        );
    }

    public void HandleHazardHit(int damage)
    {
        if (isRecovering)
            return;

        if (playerHealth == null || playerHealth.IsDead)
            return;

        if (controlLock != null && controlLock.IsFrozen)
            return;

        StartCoroutine(HazardRecoveryRoutine(damage));
    }

    private IEnumerator HazardRecoveryRoutine(int damage)
    {
        isRecovering = true;

        Vector2 returnPosition = currentRecoveryPosition;

        playerHealth.TakeDamage(damage);

        // Lethal damage is handled by the respawn system.
        if (playerHealth.IsDead)
        {
            isRecovering = false;
            yield break;
        }

        FreezePlayer();

        // Notify interested systems of nonlethal recovery.
        HazardRecoveryStarted?.Invoke();

        yield return new WaitForSeconds(recoveryPauseDuration);

        if (playerHealth.IsDead)
        {
            UnfreezePlayer();
            isRecovering = false;
            yield break;
        }

        transform.position = returnPosition;

        UnfreezePlayer();

        isRecovering = false;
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
