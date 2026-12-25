
using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(
    typeof(PlayerHealth),
    typeof(PlayerControlLock)
)]
public class PlayerHazardRecovery : MonoBehaviour
{
    [Header("Hazard Recovery")]
    public float recoveryPauseDuration = 1f;

    private PlayerHealth playerHealth;
    private PlayerControlLock controlLock;
    private bool isRecovering;
    private Coroutine recoveryRoutine;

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
        if (!isActiveAndEnabled || isRecovering)
            return;

        if (playerHealth == null || playerHealth.IsDead)
            return;

        if (controlLock == null || controlLock.IsFrozen)
            return;

        Coroutine started = StartCoroutine(
            HazardRecoveryRoutine(damage)
        );

        if (isRecovering)
            recoveryRoutine = started;
    }

    private IEnumerator HazardRecoveryRoutine(int damage)
    {
        isRecovering = true;

        Vector2 returnPosition = currentRecoveryPosition;

        playerHealth.TakeDamage(damage);

        if (playerHealth.IsDead || !isActiveAndEnabled)
        {
            FinishRecovery();
            yield break;
        }

        controlLock.Acquire(
            PlayerControlLock.Reason.HazardRecovery
        );

        HazardRecoveryStarted?.Invoke();

        if (!isRecovering)
            yield break;

        yield return new WaitForSeconds(
            recoveryPauseDuration
        );

        if (playerHealth != null && !playerHealth.IsDead)
        {
            transform.position = returnPosition;
        }

        FinishRecovery();
    }

    private void FinishRecovery()
    {
        recoveryRoutine = null;

        if (!isRecovering)
            return;

        isRecovering = false;

        if (controlLock != null)
        {
            controlLock.Release(
                PlayerControlLock.Reason.HazardRecovery
            );
        }
    }

    private void OnDisable()
    {
        if (recoveryRoutine != null)
        {
            StopCoroutine(recoveryRoutine);
        }

        FinishRecovery();
    }
}
