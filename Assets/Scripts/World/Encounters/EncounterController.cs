
using System.Collections.Generic;
using UnityEngine;

public class EncounterController : MonoBehaviour
{
    [Header("Encounter Participants")]
    [SerializeField] private EnemyHealth[] enemies;

    [Header("Encounter Doors")]
    [SerializeField] private EncounterDoor[] doors;

    private readonly HashSet<EnemyHealth> remainingEnemies =
        new HashSet<EnemyHealth>();

    private bool configured;

    public bool HasStarted { get; private set; }
    public bool IsComplete { get; private set; }

    public int RemainingEnemyCount => remainingEnemies.Count;

    private void Awake()
    {
        if (enemies == null || enemies.Length == 0)
        {
            Debug.LogError(
                "Encounter has no assigned enemies.", this
            );

            enabled = false;
            return;
        }

        foreach (EnemyHealth enemy in enemies)
        {
            if (enemy == null)
            {
                Debug.LogError(
                    "Encounter has a missing enemy reference.",
                    this
                );

                enabled = false;
                return;
            }
        }

        foreach (EnemyHealth enemy in enemies)
        {
            if (remainingEnemies.Add(enemy))
            {
                enemy.Died += OnEnemyDied;
            }
        }

        configured = true;
    }

    private void Start()
    {
        RefreshDefeatedEnemies();
    }

    private void RefreshDefeatedEnemies()
    {
        if (!configured)
            return;

        remainingEnemies.RemoveWhere(enemy =>
            enemy == null ||
            enemy.IsDead ||
            (GameStateManager.Instance != null &&
             GameStateManager.Instance.IsEnemyKilled(enemy.enemyId))
        );

        CheckCompletion();
    }

    public void BeginEncounter()
    {
        if (!configured || !isActiveAndEnabled || HasStarted)
            return;

        RefreshDefeatedEnemies();

        if (IsComplete)
            return;

        HasStarted = true;

        SetDoorsClosed(true);
    }

    private void OnEnemyDied(EnemyHealth enemy)
    {
        if (!remainingEnemies.Remove(enemy))
            return;

        CheckCompletion();
    }

    private void CheckCompletion()
    {
        if (IsComplete || remainingEnemies.Count > 0)
            return;

        IsComplete = true;

        SetDoorsClosed(false);
    }

    private void SetDoorsClosed(bool closed)
    {
        if (doors == null)
            return;

        foreach (EncounterDoor door in doors)
        {
            if (door == null)
                continue;

            if (closed)
            {
                door.CloseDoor();
            }
            else
            {
                door.OpenDoor();
            }
        }
    }

    private void OnDestroy()
    {
        if (enemies == null)
            return;

        foreach (EnemyHealth enemy in enemies)
        {
            if (enemy != null)
            {
                enemy.Died -= OnEnemyDied;
            }
        }
    }
}
