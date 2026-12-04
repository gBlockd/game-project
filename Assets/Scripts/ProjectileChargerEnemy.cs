using System.Collections;
using UnityEngine;

/// <summary>
/// Tutorial miniboss and paired miniboss participant.
/// Owns activation, attack selection, enrage and coroutine lifetime.
/// ChargerAttackExecutor handles movement and attack execution.
/// </summary>
public class ProjectileChargerEnemy : MonoBehaviour, IContactDamagePolicy
{
    private enum AttackPattern { DashPattern, OrbitPattern }
    public enum PairedAttack { Charge, Orbit }

    // Existing serialized field names and defaults are preserved.
    [Header("Activation")]
    public float activationRange = 10f;

    [Header("Target")]
    public Transform player;
    public float circleRadius = 4f;

    [Header("Movement")]
    public float moveSpeed = 4f;
    public float acceleration = 12f;
    public float deceleration = 14f;
    public float stoppingDistance = 0.05f;

    [Header("Dash Attack")]
    public float dashInterval = 2f;

    [Header("Dash Aiming")]
    [Min(0f)] public float dashAimDuration = 1.5f;
    [Range(0f, 1f)] public float dashAimSpeedMultiplier = 0.2f;

    [Header("Dash Recoil")]
    [Min(0f)] public float recoilDuration = 0.75f;
    [Min(0f)] public float recoilInitialSpeed = 10f;
    [Min(0.1f)] public float recoilDecayStrength = 4f;

    [Header("Dash Charge")]
    [Min(0f)] public float dashChargeDuration = 0.75f;
    [Min(0f)] public float dashTravelDistance = 20f;

    [Header("Dash Exhaustion")]
    [Min(0f)] public float exhaustionDuration = 1.5f;
    [Range(0f, 1f)] public float exhaustionSpeedMultiplier = 0.2f;
    public int minDashesBeforeOrbit = 2;
    public int maxDashesBeforeOrbit = 3;

    [Header("Dash Telegraph")]
    public GameObject telegraphLinePrefab;
    public float telegraphLineLength = 12f;
    public Color projectileTelegraphColor = Color.yellow;
    public float projectileTelegraphWidth = 0.06f;

    [Header("Post-Dash Reposition")]
    public float postDashRepositionDuration = 1f;
    public float postDashMoveSpeed = 12f;
    public float postDashAcceleration = 80f;
    public float postDashDeceleration = 80f;

    [Header("Dash Contact Check")]
    public float dashDamageCheckRadius = 0.35f;

    [Header("Orbit Attack")]
    public float orbitCenterFollowSpeed = 3f;
    public float orbitWindupDuration = 2f;
    public float orbitRadiusConvergenceDuration = 1.5f;
    public float orbitDuration = 3f;
    public float orbitProjectileInterval = 0.5f;
    public float orbitStartAngleDegrees = 90f;
    public bool orbitClockwise = true;

    [Header("Projectiles")]
    public GameObject projectilePrefab;
    public GameObject dashProjectilePrefab;
    public GameObject shiftingProjectilePrefab;
    public Transform projectileSpawnPoint;
    public float projectileSpreadAngle = 20f;

    [Header("Enrage Transition")]
    public float enragePauseDuration = 2f;

    private bool isActive;
    private bool isEnraged;
    private bool externallyControlled;
    private int completedDashCount;
    private int dashesBeforeOrbitPattern;
    private float dashTimer;
    private AttackPattern currentPattern = AttackPattern.DashPattern;
    private Vector2 currentTargetOffset;
    private System.Func<float> pairedTargetAngle;

    private Coroutine actionCoroutine;
    private bool isActionRunning;
    private bool ownsEnrageInvulnerability;
    private bool previousInvulnerability;

    private EnemyHealth enemyHealth;
    private PlayerHazardRecovery hazardRecovery;
    private ChargerAttackExecutor executor;

    public bool CanDealContactDamage => executor != null && executor.IsDashing;
    public bool IsCommandBusy => isActionRunning;

    private bool IsDefeated => enemyHealth != null && enemyHealth.IsDead;

    private void Awake()
    {
        executor = new ChargerAttackExecutor(transform,
            GetComponentInChildren<EnemyContactDamage>());
        enemyHealth = GetComponent<EnemyHealth>();
        if (enemyHealth != null)
            enemyHealth.Died += OnDefeated;
    }

    private void Start()
    {
        if (player != null)
        {
            hazardRecovery = player.GetComponent<PlayerHazardRecovery>();
            if (hazardRecovery != null)
                hazardRecovery.HazardRecoveryStarted += ResetAttackLoop;
        }
    }

    private void OnDestroy()
    {
        if (enemyHealth != null)
            enemyHealth.Died -= OnDefeated;
        if (hazardRecovery != null)
            hazardRecovery.HazardRecoveryStarted -= ResetAttackLoop;

        CancelCurrentAction();
        executor?.Dispose();
    }

    private void OnDefeated(EnemyHealth health)
    {
        StopForDefeat();
    }

    private void Update()
    {
        if (player == null || IsDefeated || isActionRunning)
            return;

        if (externallyControlled)
        {
            if (isActive)
                Chase();
            return;
        }

        if (!isActive)
        {
            TryActivate();
            return;
        }

        if (currentPattern == AttackPattern.OrbitPattern)
        {
            StartAction(RunOrbit());
            return;
        }

        Chase();
        dashTimer -= Time.deltaTime;
        if (dashTimer <= 0f)
            StartAction(RunDash());
    }

    // The controller is the sole owner of the action coroutine.
    private void StartAction(IEnumerator action)
    {
        if (isActionRunning)
            return;

        isActionRunning = true;
        Coroutine started = StartCoroutine(RunAction(action));
        if (isActionRunning)
            actionCoroutine = started;
    }

    private IEnumerator RunAction(IEnumerator action)
    {
        yield return action;
        FinishAction(false);
    }

    public void CancelCurrentAction()
    {
        if (actionCoroutine != null)
            StopCoroutine(actionCoroutine);
        FinishAction(true);
    }

    private void FinishAction(bool cancelled)
    {
        // Null-safe: paired ConfigurePairedControl can run before this Awake.
        executor?.ClearAction(cancelled);
        ReleaseEnrageInvulnerability();
        isActionRunning = false;
        actionCoroutine = null;
    }

    public void StopForDefeat()
    {
        CancelCurrentAction();
        isActive = false;
    }

    // Autonomous scheduling.
    public void ResetAttackLoop()
    {
        if (externallyControlled || isEnraged || IsDefeated)
            return;

        CancelCurrentAction();
        ResetDashPattern();
        currentPattern = AttackPattern.DashPattern;
        if (isActive)
            PickRandomCircleTarget();
    }

    private void ResetDashPattern()
    {
        completedDashCount = 0;
        dashesBeforeOrbitPattern = Random.Range(minDashesBeforeOrbit,
            maxDashesBeforeOrbit + 1);
        dashTimer = dashInterval;
    }

    private void TryActivate()
    {
        if (Vector2.Distance(transform.position, player.position) <= activationRange)
            ActivateExternally();
    }

    public void ForceOrbitPattern()
    {
        if (externallyControlled || isEnraged || IsDefeated)
            return;
        CancelCurrentAction();
        completedDashCount = dashesBeforeOrbitPattern;
        dashTimer = dashInterval;
        currentPattern = AttackPattern.OrbitPattern;
    }

    private IEnumerator RunDash()
    {
        yield return executor.Dash(player, GetDashSettings(), GetShotSettings(),
            GetCurrentCircleTarget, PickRandomCircleTarget);

        if (executor.DashCompleted && !externallyControlled)
        {
            completedDashCount++;
            if (completedDashCount >= dashesBeforeOrbitPattern)
                currentPattern = AttackPattern.OrbitPattern;
        }
        dashTimer = dashInterval;
    }

    private IEnumerator RunOrbit(bool continuous = false)
    {
        System.Func<float> sharedAngle = externallyControlled && !isEnraged
            ? pairedTargetAngle : null;

        yield return executor.Orbit(player, GetOrbitSettings(), GetShotSettings(),
            isEnraged, continuous, sharedAngle);

        if (!externallyControlled)
        {
            ResetDashPattern();
            PickRandomCircleTarget();
            currentPattern = AttackPattern.DashPattern;
        }
    }

    // Existing public API is retained for paired orchestration and compatibility.
    public void ActivateExternally()
    {
        if (isActive)
            return;
        isActive = true;
        ResetDashPattern();
        PickRandomCircleTarget();
    }

    public void ConfigurePairedControl(System.Func<float> targetAngle)
    {
        CancelCurrentAction();
        externallyControlled = true;
        pairedTargetAngle = targetAngle;
        isActive = false;
        isEnraged = false;
    }

    public void BeginPairedAttack(PairedAttack attack)
    {
        if (!externallyControlled || !isActive || isActionRunning || isEnraged ||
            player == null || IsDefeated)
            return;
        StartAction(ExecutePairedAttack(attack));
    }

    private IEnumerator ExecutePairedAttack(PairedAttack attack)
    {
        if (attack == PairedAttack.Charge)
        {
            // The paired charge includes the original pursuit interval.
            float elapsed = 0f;
            while (elapsed < dashInterval && player != null)
            {
                Chase();
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (player != null)
                yield return RunDash();
        }
        else if (player != null)
        {
            yield return RunOrbit();
        }
    }

    public void SetEnraged(bool enraged) => isEnraged = enraged;
    public void SetOrbitStartAngleDegrees(float angleDegrees) => orbitStartAngleDegrees = angleDegrees;
    public void SetOrbitClockwise(bool clockwise) => orbitClockwise = clockwise;

    public void SetCircleTargetOffset(Vector2 offset)
    {
        if (offset.sqrMagnitude >= 0.0001f)
            currentTargetOffset = offset.normalized * circleRadius;
    }

    // Enrage is a decision and health transition, not an orbit implementation.
    public void BeginEnrage()
    {
        if (isEnraged || enemyHealth == null || enemyHealth.IsDead)
            return;

        CancelCurrentAction();
        externallyControlled = true;
        isActive = true;
        isEnraged = true;
        previousInvulnerability = enemyHealth.IsInvulnerable;
        ownsEnrageInvulnerability = true;
        enemyHealth.SetInvulnerable(true);
        StartAction(EnrageSequence(enemyHealth));
    }

    private IEnumerator EnrageSequence(EnemyHealth health)
    {
        executor.StopMovement();
        yield return new WaitForSeconds(enragePauseDuration);
        health.Heal(health.MaxHealth);
        ReleaseEnrageInvulnerability();

        if (player != null)
            yield return RunOrbit(continuous: true);
    }

    private void ReleaseEnrageInvulnerability()
    {
        if (!ownsEnrageInvulnerability)
            return;
        if (enemyHealth != null)
            enemyHealth.SetInvulnerable(previousInvulnerability);
        ownsEnrageInvulnerability = false;
    }

    // Target choice belongs to the AI; movement execution belongs to the helper.
    private void Chase()
    {
        executor.MoveTowards(GetCurrentCircleTarget(), GetChaseSettings());
    }

    private Vector2 GetCurrentCircleTarget()
    {
        if (externallyControlled && pairedTargetAngle != null)
            return (Vector2)player.position + GetOrbitOffset(pairedTargetAngle());
        return (Vector2)player.position + currentTargetOffset;
    }

    private void PickRandomCircleTarget()
    {
        if (externallyControlled)
            return;
        float randomAngle = Random.Range(0f, Mathf.PI * 2f);
        currentTargetOffset = new Vector2(Mathf.Cos(randomAngle), Mathf.Sin(randomAngle))
            * circleRadius;
    }

    private Vector2 GetOrbitOffset(float angleDegrees)
    {
        float radians = angleDegrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * circleRadius;
    }

    // Translate the existing Inspector fields into explicit attack inputs.
    // Settings are captured when the attack begins, after paired Awake setup.
    private ChargerAttackExecutor.MovementSettings GetChaseSettings()
    {
        return new ChargerAttackExecutor.MovementSettings
        {
            Speed = moveSpeed,
            Acceleration = acceleration,
            Deceleration = deceleration,
            StoppingDistance = stoppingDistance
        };
    }

    private ChargerAttackExecutor.DashSettings GetDashSettings()
    {
        return new ChargerAttackExecutor.DashSettings
        {
            Chase = GetChaseSettings(),
            Reposition = new ChargerAttackExecutor.MovementSettings
            {
                Speed = postDashMoveSpeed,
                Acceleration = postDashAcceleration,
                Deceleration = postDashDeceleration,
                StoppingDistance = stoppingDistance
            },
            AimDuration = dashAimDuration,
            AimSpeedMultiplier = dashAimSpeedMultiplier,
            RecoilDuration = recoilDuration,
            RecoilInitialSpeed = recoilInitialSpeed,
            RecoilDecayStrength = recoilDecayStrength,
            ChargeDuration = dashChargeDuration,
            TravelDistance = dashTravelDistance,
            DamageCheckRadius = dashDamageCheckRadius,
            RepositionDuration = postDashRepositionDuration,
            ExhaustionDuration = exhaustionDuration,
            ExhaustionSpeedMultiplier = exhaustionSpeedMultiplier
        };
    }

    private ChargerAttackExecutor.OrbitSettings GetOrbitSettings()
    {
        return new ChargerAttackExecutor.OrbitSettings
        {
            Radius = circleRadius,
            CenterFollowSpeed = orbitCenterFollowSpeed,
            WindupDuration = orbitWindupDuration,
            RadiusConvergenceDuration = orbitRadiusConvergenceDuration,
            FiringDuration = orbitDuration,
            ProjectileInterval = orbitProjectileInterval,
            StartAngleDegrees = orbitStartAngleDegrees,
            Clockwise = orbitClockwise
        };
    }

    private ChargerAttackExecutor.ShotSettings GetShotSettings()
    {
        return new ChargerAttackExecutor.ShotSettings
        {
            NormalPrefab = projectilePrefab,
            FastPrefab = dashProjectilePrefab,
            TelegraphPrefab = telegraphLinePrefab,
            SpawnPoint = projectileSpawnPoint,
            SpreadAngle = projectileSpreadAngle,
            TelegraphLength = telegraphLineLength,
            DashTelegraphWidth = projectileTelegraphWidth,
            DashTelegraphColor = projectileTelegraphColor
        };
    }

    private void OnDrawGizmosSelected()
    {
        if (player == null)
            return;

        bool running = Application.isPlaying && executor != null;
        Vector2 circleCenter = running && executor.IsOrbiting && executor.OrbitCenter != null
            ? (Vector2)executor.OrbitCenter.position : (Vector2)player.position;
        Vector2 currentTarget = Application.isPlaying ? GetCurrentCircleTarget()
            : circleCenter + Vector2.right * circleRadius;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, activationRange);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(circleCenter, circleRadius);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(currentTarget, 0.25f);
        Gizmos.color = Color.white;
        Gizmos.DrawLine(transform.position, currentTarget);

        Vector2 orbitStartPoint = circleCenter + GetOrbitOffset(orbitStartAngleDegrees);
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(orbitStartPoint, 0.3f);
        Gizmos.DrawLine(circleCenter, orbitStartPoint);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dashDamageCheckRadius);

        if (projectileSpawnPoint == null)
            return;
        Gizmos.color = Color.magenta;
        Vector2 previewDirection = running && executor.DashDirection.sqrMagnitude > 0.0001f
            ? executor.DashDirection : ((Vector2)player.position - (Vector2)transform.position).normalized;
        if (previewDirection.sqrMagnitude < 0.0001f)
            previewDirection = Vector2.right;

        Vector2 previewUp = EnemyProjectileSpawner.RotateDirection(previewDirection, projectileSpreadAngle);
        Vector2 previewDown = EnemyProjectileSpawner.RotateDirection(previewDirection, -projectileSpreadAngle);
        Gizmos.DrawLine(projectileSpawnPoint.position, projectileSpawnPoint.position + (Vector3)(previewUp * 1.5f));
        Gizmos.DrawLine(projectileSpawnPoint.position, projectileSpawnPoint.position + (Vector3)(previewDown * 1.5f));
    }
}