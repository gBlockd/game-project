using System.Collections;
using UnityEngine;

/// Tutorial miniboss rematch for later in the game

public class PairedProjectileChargerEnemy : MonoBehaviour
{
    [Header("Encounter Setup")]
    public ProjectileChargerEnemy first;
    public ProjectileChargerEnemy second;
    public Transform player;

    [Header("Positioning")]
    public float initialTargetAngle = 180f;

    [Header("Encounter Door")]
    public string encounterDoorId;

    private EnemyHealth firstHealth;
    private EnemyHealth secondHealth;

    private bool firstDefeated;
    private bool secondDefeated;

    private bool encounterStarted;

    private Coroutine patternCoroutine;

    private float axisBaseAngle;
    private float axisStartTime;
    private float axisAngularSpeed;
    private float axisRotationDuration;

    public bool IsEncounterComplete =>
        firstDefeated && secondDefeated;

    private void Awake()
    {
        if (first == null ||
            second == null ||
            first == second ||
            player == null)
        {
            Debug.LogError(
                "Invalid paired encounter setup.",
                this
            );

            enabled = false;
            return;
        }

        firstHealth = first.GetComponent<EnemyHealth>();
        secondHealth = second.GetComponent<EnemyHealth>();

        if (firstHealth == null || secondHealth == null)
        {
            Debug.LogError(
                "Both chargers need EnemyHealth.",
                this
            );

            enabled = false;
            return;
        }

        first.player = player;
        second.player = player;

        axisBaseAngle = initialTargetAngle;

        second.circleRadius = first.circleRadius;

        second.orbitDuration =
            first.orbitDuration;

        second.orbitWindupDuration =
            first.orbitWindupDuration;

        second.orbitRadiusConvergenceDuration =
            first.orbitRadiusConvergenceDuration;

        second.orbitCenterFollowSpeed =
            first.orbitCenterFollowSpeed;

        second.orbitClockwise =
            first.orbitClockwise;

        first.ConfigurePairedControl(
            () => GetAxisAngle()
        );

        second.ConfigurePairedControl(
            () => GetAxisAngle() + 180f
        );

        firstHealth.Died += OnEnemyDied;
        secondHealth.Died += OnEnemyDied;
    }

    private void Start()
    {
        firstDefeated = WasAlreadyKilled(firstHealth);
        secondDefeated = WasAlreadyKilled(secondHealth);

        if (IsEncounterComplete)
        {
            OpenEncounterDoor();
        }
    }

    private bool WasAlreadyKilled(EnemyHealth health)
    {
        if (health == null || health.IsDead)
            return true;

        return GameStateManager.Instance != null &&
            GameStateManager.Instance.IsEnemyKilled(
                health.enemyId
            );
    }

    private void Update()
    {
        if (encounterStarted ||
            IsEncounterComplete ||
            player == null)
        {
            return;
        }

        bool firstInRange =
            !firstDefeated && IsPlayerInRange(first);

        bool secondInRange =
            !secondDefeated && IsPlayerInRange(second);

        if (firstInRange || secondInRange)
        {
            StartEncounter();
        }
    }

    private bool IsPlayerInRange(
        ProjectileChargerEnemy charger
    )
    {
        if (charger == null)
            return false;

        return Vector2.Distance(
            charger.transform.position,
            player.position
        ) <= charger.activationRange;
    }

    private void StartEncounter()
    {
        encounterStarted = true;

        if (firstDefeated)
        {
            second.BeginEnrage();
            return;
        }

        if (secondDefeated)
        {
            first.BeginEnrage();
            return;
        }

        first.ActivateExternally();
        second.ActivateExternally();

        patternCoroutine = StartCoroutine(PatternLoop());
    }

    private IEnumerator PatternLoop()
    {
        while (!firstDefeated &&
               !secondDefeated &&
               first != null &&
               second != null &&
               player != null)
        {
            for (int i = 0; i < 3; i++)
            {
                yield return RunRound(
                    ProjectileChargerEnemy.PairedAttack.Charge,
                    ProjectileChargerEnemy.PairedAttack.Charge
                );
            }

            yield return RunRound(
                ProjectileChargerEnemy.PairedAttack.Orbit,
                ProjectileChargerEnemy.PairedAttack.Orbit
            );

            yield return RunRound(
                ProjectileChargerEnemy.PairedAttack.Charge,
                ProjectileChargerEnemy.PairedAttack.Orbit
            );

            yield return RunRound(
                ProjectileChargerEnemy.PairedAttack.Orbit,
                ProjectileChargerEnemy.PairedAttack.Charge
            );

            yield return RunRound(
                ProjectileChargerEnemy.PairedAttack.Orbit,
                ProjectileChargerEnemy.PairedAttack.Orbit
            );
        }

        patternCoroutine = null;
    }

    private IEnumerator RunRound(
        ProjectileChargerEnemy.PairedAttack firstAttack,
        ProjectileChargerEnemy.PairedAttack secondAttack
    )
    {
        if (first == null ||
            second == null ||
            player == null)
        {
            yield break;
        }

        if (firstAttack ==
            ProjectileChargerEnemy.PairedAttack.Orbit)
        {
            BeginAxisRotation(first);
        }
        else if (secondAttack ==
                 ProjectileChargerEnemy.PairedAttack.Orbit)
        {
            BeginAxisRotation(second);
        }
        else
        {
            FreezeAxis();
        }

        first.BeginPairedAttack(firstAttack);
        second.BeginPairedAttack(secondAttack);

        while (first != null &&
               second != null &&
               (first.IsCommandBusy ||
                second.IsCommandBusy))
        {
            yield return null;
        }

        FreezeAxis();
    }

    private float GetAxisAngle()
    {
        float elapsed = Mathf.Clamp(
            Time.time - axisStartTime,
            0f,
            axisRotationDuration
        );

        return Mathf.Repeat(
            axisBaseAngle + axisAngularSpeed * elapsed,
            360f
        );
    }

    private void BeginAxisRotation(
        ProjectileChargerEnemy orbitingCharger
    )
    {
        FreezeAxis();

        float firingDuration = Mathf.Max(
            0.01f,
            orbitingCharger.orbitDuration
        );

        float windupDuration = Mathf.Max(
            0.01f,
            orbitingCharger.orbitWindupDuration
        );

        axisStartTime = Time.time;

        axisRotationDuration =
            windupDuration + firingDuration;

        axisAngularSpeed =
            360f / firingDuration *
            (orbitingCharger.orbitClockwise ? -1f : 1f);
    }

    private void FreezeAxis()
    {
        axisBaseAngle = GetAxisAngle();
        axisRotationDuration = 0f;
    }

    private void OnEnemyDied(EnemyHealth defeated)
    {
        if (defeated == firstHealth)
        {
            firstDefeated = true;

            if (first != null)
                first.StopForDefeat();
        }
        else if (defeated == secondHealth)
        {
            secondDefeated = true;

            if (second != null)
                second.StopForDefeat();
        }
        else
        {
            return;
        }

        if (patternCoroutine != null)
        {
            StopCoroutine(patternCoroutine);
            patternCoroutine = null;
        }

        FreezeAxis();

        encounterStarted = true;

        if (IsEncounterComplete)
        {
            OpenEncounterDoor();
            return;
        }

        ProjectileChargerEnemy survivor =
            firstDefeated ? second : first;

        if (survivor != null)
        {
            survivor.BeginEnrage();
        }
    }

    private void OpenEncounterDoor()
    {
        if (string.IsNullOrWhiteSpace(encounterDoorId))
            return;

        EncounterDoor[] doors =
            FindObjectsByType<EncounterDoor>();

        foreach (EncounterDoor door in doors)
        {
            if (door.encounterId == encounterDoorId)
            {
                door.OpenDoor();
            }
        }
    }

    private void OnDestroy()
    {
        if (firstHealth != null)
        {
            firstHealth.Died -= OnEnemyDied;
        }

        if (secondHealth != null)
        {
            secondHealth.Died -= OnEnemyDied;
        }
    }
}
