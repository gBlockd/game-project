
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tutorial miniboss and paired miniboss participant.
/// Supports autonomous attacks, externally coordinated
/// attacks, and an enraged orbit phase.
///
/// All attack sequences share a single action lifecycle.
/// This enemy does not receive knockback.
/// Contact damage is only active while charging.
/// </summary>
public class ProjectileChargerEnemy :
    MonoBehaviour, IContactDamagePolicy
{
    private enum AttackPattern
    {
        DashPattern,
        OrbitPattern
    }

    public enum PairedAttack
    {
        Charge,
        Orbit
    }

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
    [Min(0f)]
    public float dashAimDuration = 1.5f;

    [Range(0f, 1f)]
    public float dashAimSpeedMultiplier = 0.2f;

    [Header("Dash Recoil")]
    [Min(0f)]
    public float recoilDuration = 0.75f;

    [Min(0f)]
    public float recoilInitialSpeed = 10f;

    [Min(0.1f)]
    public float recoilDecayStrength = 4f;

    [Header("Dash Charge")]
    [Min(0f)]
    public float dashChargeDuration = 0.75f;

    [Min(0f)]
    public float dashTravelDistance = 20f;

    [Header("Dash Exhaustion")]
    [Min(0f)]
    public float exhaustionDuration = 1.5f;

    [Range(0f, 1f)]
    public float exhaustionSpeedMultiplier = 0.2f;

    public int minDashesBeforeOrbit = 2;
    public int maxDashesBeforeOrbit = 3;

    private int dashesBeforeOrbitPattern;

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

    // =========================================
    // BEHAVIOR STATE
    // =========================================

    private bool isActive;
    private bool isDashing;
    private bool isOrbitPatternRunning;
    private bool useFastOrbitVariant;
    private bool isEnraged;
    private bool externallyControlled;

    private int completedDashCount;
    private float dashTimer;

    private AttackPattern currentPattern =
        AttackPattern.DashPattern;

    private Vector2 currentTargetOffset;
    private Vector2 dashDirection;
    private Vector2 currentVelocity;

    private Transform orbitCenter;

    // =========================================
    // ACTION LIFECYCLE
    // =========================================

    private Coroutine actionCoroutine;
    private bool isActionRunning;

    private bool ownsEnrageInvulnerability;
    private bool previousInvulnerability;

    // =========================================
    // REFERENCES
    // =========================================

    private EnemyContactDamage contactDamage;
    private EnemyHealth enemyHealth;
    private PlayerHazardRecovery hazardRecovery;

    private System.Func<float> pairedTargetAngle;

    private readonly List<AttackTelegraphLine> activeTelegraphs =
        new List<AttackTelegraphLine>();

    public bool CanDealContactDamage => isDashing;

    public bool IsCommandBusy => isActionRunning;

    // =========================================
    // UNITY LIFECYCLE
    // =========================================

    private void Awake()
    {
        contactDamage =
            GetComponentInChildren<EnemyContactDamage>();

        enemyHealth = GetComponent<EnemyHealth>();

        if (enemyHealth != null)
        {
            enemyHealth.Died += OnDefeated;
        }
    }

    private void Start()
    {
        if (player != null)
        {
            hazardRecovery =
                player.GetComponent<PlayerHazardRecovery>();

            if (hazardRecovery != null)
            {
                hazardRecovery.HazardRecoveryStarted
                    += ResetAttackLoop;
            }
        }
    }

    private void OnDestroy()
    {
        if (enemyHealth != null)
        {
            enemyHealth.Died -= OnDefeated;
        }

        if (hazardRecovery != null)
        {
            hazardRecovery.HazardRecoveryStarted
                -= ResetAttackLoop;
        }

        CancelCurrentAction();

        if (orbitCenter != null)
        {
            Destroy(orbitCenter.gameObject);
        }
    }

    private void OnDefeated(EnemyHealth health)
    {
        StopForDefeat();
    }

    private void Update()
    {
        if (player == null ||
            (enemyHealth != null && enemyHealth.IsDead))
        {
            return;
        }

        // An active sequence owns the enemy's behavior.
        if (isActionRunning)
            return;

        // Externally controlled chargers receive attack
        // commands from their paired controller.
        if (externallyControlled)
        {
            if (isActive)
            {
                HandleChaseMovement();
            }

            return;
        }

        if (!isActive)
        {
            TryActivate();
            return;
        }

        if (currentPattern == AttackPattern.OrbitPattern)
        {
            StartAction(OrbitPatternSequence());
            return;
        }

        HandleChaseMovement();
        UpdateDashTimer();
    }

    // =========================================
    // ACTION LIFECYCLE MANAGEMENT
    // =========================================

    private void StartAction(IEnumerator action)
    {
        if (isActionRunning)
            return;

        isActionRunning = true;

        Coroutine started =
            StartCoroutine(RunAction(action));

        if (isActionRunning)
        {
            actionCoroutine = started;
        }
    }

    private IEnumerator RunAction(IEnumerator action)
    {
        yield return action;

        isDashing = false;
        isOrbitPatternRunning = false;

        ClearActiveTelegraphs();
        ReleaseEnrageInvulnerability();

        isActionRunning = false;
        actionCoroutine = null;
    }

    public void CancelCurrentAction()
    {
        if (actionCoroutine != null)
        {
            StopCoroutine(actionCoroutine);
            actionCoroutine = null;
        }

        isActionRunning = false;
        isDashing = false;
        isOrbitPatternRunning = false;

        currentVelocity = Vector2.zero;
        dashDirection = Vector2.zero;

        ClearActiveTelegraphs();
        ReleaseEnrageInvulnerability();
    }

    private void ReleaseEnrageInvulnerability()
    {
        if (!ownsEnrageInvulnerability)
            return;

        if (enemyHealth != null)
        {
            enemyHealth.SetInvulnerable(
                previousInvulnerability
            );
        }

        ownsEnrageInvulnerability = false;
    }

    public void StopForDefeat()
    {
        CancelCurrentAction();
        isActive = false;
    }

    // =========================================
    // AUTONOMOUS BEHAVIOR
    // =========================================

    public void ResetAttackLoop()
    {
        // Paired and enraged attacks are not controlled
        // by the autonomous attack scheduler.
        if (externallyControlled || isEnraged)
            return;

        if (enemyHealth != null && enemyHealth.IsDead)
            return;

        CancelCurrentAction();

        ResetDashPattern();

        currentPattern = AttackPattern.DashPattern;

        if (isActive)
        {
            PickRandomCircleTarget();
        }
    }

    private void ResetDashPattern()
    {
        completedDashCount = 0;

        dashesBeforeOrbitPattern = Random.Range(
            minDashesBeforeOrbit,
            maxDashesBeforeOrbit + 1
        );

        dashTimer = dashInterval;
    }

    private void TryActivate()
    {
        float distanceToPlayer = Vector2.Distance(
            transform.position,
            player.position
        );

        if (distanceToPlayer <= activationRange)
        {
            isActive = true;

            ResetDashPattern();
            PickRandomCircleTarget();
        }
    }

    private void UpdateDashTimer()
    {
        dashTimer -= Time.deltaTime;

        if (dashTimer <= 0f)
        {
            StartAction(DashSequence());
        }
    }

    public void ForceOrbitPattern()
    {
        if (externallyControlled || isEnraged)
            return;

        if (enemyHealth != null && enemyHealth.IsDead)
            return;

        CancelCurrentAction();

        completedDashCount = dashesBeforeOrbitPattern;
        dashTimer = dashInterval;

        currentPattern = AttackPattern.OrbitPattern;
    }

    // =========================================
    // EXTERNAL CONTROL
    // =========================================

    public void ActivateExternally()
    {
        if (!isActive)
        {
            isActive = true;

            ResetDashPattern();
            PickRandomCircleTarget();
        }
    }

    public void SetEnraged(bool enraged)
    {
        isEnraged = enraged;
    }

    public void SetCircleTargetOffset(Vector2 offset)
    {
        if (offset.sqrMagnitude < 0.0001f)
            return;

        currentTargetOffset =
            offset.normalized * circleRadius;
    }

    public void SetOrbitStartAngleDegrees(float angleDegrees)
    {
        orbitStartAngleDegrees = angleDegrees;
    }

    public void SetOrbitClockwise(bool clockwise)
    {
        orbitClockwise = clockwise;
    }

    public void ConfigurePairedControl(
        System.Func<float> targetAngle
    )
    {
        CancelCurrentAction();

        externallyControlled = true;
        pairedTargetAngle = targetAngle;

        isActive = false;
        isEnraged = false;
    }

    public void BeginPairedAttack(PairedAttack attack)
    {
        if (!externallyControlled ||
            !isActive ||
            isActionRunning ||
            isEnraged ||
            player == null ||
            (enemyHealth != null && enemyHealth.IsDead))
        {
            return;
        }

        StartAction(ExecutePairedAttack(attack));
    }

    private IEnumerator ExecutePairedAttack(
        PairedAttack attack
    )
    {
        if (attack == PairedAttack.Charge)
        {
            // Preserve the original pursuit interval
            // before starting a charge.
            float elapsed = 0f;

            while (elapsed < dashInterval &&
                   player != null)
            {
                HandleChaseMovement();

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (player != null)
            {
                yield return DashSequence();
            }
        }
        else
        {
            if (player != null)
            {
                yield return OrbitPatternSequence();
            }
        }
    }

    // =========================================
    // MOVEMENT
    // =========================================

    private void HandleChaseMovement(
        float speedMultiplier = 1f
    )
    {
        Vector2 chosenTarget = GetCurrentCircleTarget();

        Vector2 toTarget =
            chosenTarget - (Vector2)transform.position;

        Vector2 desiredVelocity = Vector2.zero;

        if (toTarget.magnitude > stoppingDistance)
        {
            desiredVelocity =
                toTarget.normalized
                * moveSpeed
                * speedMultiplier;
        }

        float rate = desiredVelocity.sqrMagnitude > 0.001f
            ? acceleration
            : deceleration;

        // Use deceleration when entering a slower phase.
        if (speedMultiplier < 1f &&
            currentVelocity.magnitude > desiredVelocity.magnitude)
        {
            rate = deceleration;
        }

        currentVelocity = Vector2.MoveTowards(
            currentVelocity,
            desiredVelocity,
            rate * Time.deltaTime
        );

        transform.position +=
            (Vector3)(currentVelocity * Time.deltaTime);
    }

    private void HandlePostDashRepositionMovement()
    {
        Vector2 chosenTarget = GetCurrentCircleTarget();

        Vector2 toTarget =
            chosenTarget - (Vector2)transform.position;

        Vector2 desiredVelocity = Vector2.zero;

        if (toTarget.magnitude > stoppingDistance)
        {
            desiredVelocity =
                toTarget.normalized * postDashMoveSpeed;
        }

        float rate = desiredVelocity.sqrMagnitude > 0.001f
            ? postDashAcceleration
            : postDashDeceleration;

        currentVelocity = Vector2.MoveTowards(
            currentVelocity,
            desiredVelocity,
            rate * Time.deltaTime
        );

        transform.position +=
            (Vector3)(currentVelocity * Time.deltaTime);
    }

    private float GetRecoilDistance(float normalizedTime)
    {
        float t = Mathf.Clamp01(normalizedTime);

        float k = Mathf.Max(0.1f, recoilDecayStrength);

        float endValue = Mathf.Exp(-k);

        float integratedDecay =
            ((1f - Mathf.Exp(-k * t)) / k
            - t * endValue)
            / (1f - endValue);

        return recoilInitialSpeed
            * recoilDuration
            * integratedDecay;
    }

    // =========================================
    // TARGET POSITIONING
    // =========================================

    private Vector2 GetCurrentCircleTarget()
    {
        if (externallyControlled &&
            pairedTargetAngle != null)
        {
            return (Vector2)player.position
                + GetOrbitOffset(pairedTargetAngle());
        }

        return (Vector2)player.position
            + currentTargetOffset;
    }

    private void PickRandomCircleTarget()
    {
        if (externallyControlled)
            return;

        float randomAngle =
            Random.Range(0f, Mathf.PI * 2f);

        currentTargetOffset = new Vector2(
            Mathf.Cos(randomAngle),
            Mathf.Sin(randomAngle)
        ) * circleRadius;
    }

    private Vector2 GetOrbitOffset(float angleDegrees)
    {
        float radians = angleDegrees * Mathf.Deg2Rad;

        return new Vector2(
            Mathf.Cos(radians),
            Mathf.Sin(radians)
        ) * circleRadius;
    }

    private void InitializeOrbitCenter()
    {
        if (orbitCenter == null)
        {
            GameObject centerObject =
                new GameObject(
                    $"{gameObject.name} Orbit Center"
                );

            orbitCenter = centerObject.transform;
        }

        orbitCenter.position = player.position;
    }

    private void UpdateOrbitCenter()
    {
        if (player == null || orbitCenter == null)
            return;

        orbitCenter.position = Vector2.MoveTowards(
            orbitCenter.position,
            player.position,
            orbitCenterFollowSpeed * Time.deltaTime
        );
    }

    // =========================================
    // DASH ATTACK
    // =========================================

    private IEnumerator DashSequence()
    {
        // =========================================
        // PHASE 1: TRACKING AIM
        // =========================================

        ShowDashProjectileTelegraphs();

        float elapsed = 0f;

        while (elapsed < dashAimDuration &&
               player != null)
        {
            HandleChaseMovement(dashAimSpeedMultiplier);

            elapsed += Time.deltaTime;
            yield return null;
        }

        ClearActiveTelegraphs();

        // Cancel safely if the player no longer exists.
        if (player == null)
        {
            currentVelocity = Vector2.zero;
            dashTimer = dashInterval;

            yield break;
        }

        // =========================================
        // PHASE 2: LOCK TARGET AND FIRE
        // =========================================

        Vector2 lockedPlayerPosition = player.position;

        dashDirection =
            (lockedPlayerPosition -
            (Vector2)transform.position).normalized;

        if (dashDirection.sqrMagnitude < 0.0001f)
        {
            dashDirection = Vector2.right;
        }

        FireDashProjectiles(lockedPlayerPosition);

        currentVelocity = Vector2.zero;

        // =========================================
        // PHASE 3: RECOIL
        // =========================================

        Vector2 recoilStartPosition = transform.position;

        elapsed = 0f;

        while (elapsed < recoilDuration)
        {
            elapsed = Mathf.Min(
                elapsed + Time.deltaTime,
                recoilDuration
            );

            float t = elapsed / recoilDuration;

            float recoilDistance = GetRecoilDistance(t);

            transform.position =
                recoilStartPosition
                - dashDirection * recoilDistance;

            yield return null;
        }

        // =========================================
        // PHASE 4: ACCELERATING DASH
        // =========================================

        isDashing = true;

        Vector2 dashStartPosition = transform.position;

        elapsed = 0f;

        while (elapsed < dashChargeDuration)
        {
            elapsed = Mathf.Min(
                elapsed + Time.deltaTime,
                dashChargeDuration
            );

            float t = elapsed / dashChargeDuration;

            // Quadratic displacement gives constant
            // forward acceleration from rest.
            float distance =
                dashTravelDistance * t * t;

            Vector2 previousPosition = transform.position;

            Vector2 nextPosition =
                dashStartPosition + dashDirection * distance;

            CheckDashContactDamage(
                previousPosition,
                nextPosition
            );

            transform.position = nextPosition;

            yield return null;
        }

        isDashing = false;

        currentVelocity = Vector2.zero;

        // =========================================
        // PHASE 5: REPOSITION
        // =========================================

        if (player != null)
        {
            PickRandomCircleTarget();
        }

        elapsed = 0f;

        while (elapsed < postDashRepositionDuration &&
               player != null)
        {
            HandlePostDashRepositionMovement();

            elapsed += Time.deltaTime;
            yield return null;
        }

        currentVelocity = Vector2.zero;

        // =========================================
        // PHASE 6: EXHAUSTION
        // =========================================

        elapsed = 0f;

        while (elapsed < exhaustionDuration &&
               player != null)
        {
            HandleChaseMovement(exhaustionSpeedMultiplier);

            elapsed += Time.deltaTime;
            yield return null;
        }

        // =========================================
        // PHASE 7: ADVANCE ATTACK LOOP
        // =========================================

        if (!externallyControlled)
        {
            completedDashCount++;

            if (completedDashCount >= dashesBeforeOrbitPattern)
            {
                currentPattern =
                    AttackPattern.OrbitPattern;
            }
        }

        dashTimer = dashInterval;
    }

    private void CheckDashContactDamage(
        Vector2 previousPosition,
        Vector2 nextPosition
    )
    {
        if (contactDamage == null)
            return;

        Vector2 travel =
            nextPosition - previousPosition;

        float distance = travel.magnitude;

        if (distance <= 0f)
            return;

        RaycastHit2D[] hits = Physics2D.CircleCastAll(
            previousPosition,
            dashDamageCheckRadius,
            travel.normalized,
            distance
        );

        for (int i = 0; i < hits.Length; i++)
        {
            PlayerHealth playerHealth =
                hits[i].collider.GetComponent<PlayerHealth>();

            if (playerHealth == null)
                continue;

            contactDamage.TryDamagePlayer(playerHealth);
        }
    }

    // =========================================
    // ORBIT ATTACK
    // =========================================

    private IEnumerator OrbitPatternSequence(
        bool continuous = false
    )
    {
        isOrbitPatternRunning = true;
        currentVelocity = Vector2.zero;

        useFastOrbitVariant = isEnraged;

        InitializeOrbitCenter();

        Vector2 initialOffset =
            (Vector2)transform.position -
            (Vector2)orbitCenter.position;

        float initialRadius = initialOffset.magnitude;

        float initialAngle = initialRadius > 0.0001f
            ? Mathf.Atan2(
                initialOffset.y,
                initialOffset.x
              ) * Mathf.Rad2Deg
            : orbitStartAngleDegrees;

        float windupDuration =
            Mathf.Max(0.01f, orbitWindupDuration);

        float convergenceDuration = Mathf.Clamp(
            orbitRadiusConvergenceDuration,
            0.01f,
            windupDuration
        );

        float firingDuration =
            Mathf.Max(0.01f, orbitDuration);

        float totalDuration =
            windupDuration + firingDuration;

        float angularSpeed = 360f / firingDuration;

        float directionMultiplier =
            orbitClockwise ? -1f : 1f;

        bool usePairedAngle =
            externallyControlled &&
            !isEnraged &&
            pairedTargetAngle != null;

        float initialAngleCorrection = usePairedAngle
            ? Mathf.DeltaAngle(
                pairedTargetAngle(),
                initialAngle
              )
            : 0f;

        ShowOrbitTelegraphs(windupDuration);

        float elapsed = 0f;
        float projectileTimer = 0f;

        bool hasStartedFiring = false;

        while ((continuous || elapsed < totalDuration)
               && player != null)
        {
            float previousElapsed = elapsed;

            elapsed = continuous
                ? elapsed + Time.deltaTime
                : Mathf.Min(
                    elapsed + Time.deltaTime,
                    totalDuration
                  );

            UpdateOrbitCenter();

            float radiusProgress = Mathf.Clamp01(
                elapsed / convergenceDuration
            );

            float radius = Mathf.SmoothStep(
                initialRadius,
                circleRadius,
                radiusProgress
            );

            float angle;

            if (usePairedAngle)
            {
                float correction = Mathf.Lerp(
                    initialAngleCorrection,
                    0f,
                    Mathf.SmoothStep(
                        0f,
                        1f,
                        radiusProgress
                    )
                );

                angle =
                    pairedTargetAngle() + correction;
            }
            else
            {
                angle = initialAngle
                    + directionMultiplier
                    * angularSpeed
                    * elapsed;
            }

            float radians =
                Mathf.Repeat(angle, 360f) * Mathf.Deg2Rad;

            Vector2 orbitOffset = new Vector2(
                Mathf.Cos(radians),
                Mathf.Sin(radians)
            ) * radius;

            transform.position =
                (Vector2)orbitCenter.position + orbitOffset;

            if (elapsed >= windupDuration)
            {
                if (!hasStartedFiring)
                {
                    hasStartedFiring = true;

                    ClearActiveTelegraphs();
                }

                float firingDelta =
                    Mathf.Max(
                        0f,
                        elapsed - windupDuration
                    )
                    - Mathf.Max(
                        0f,
                        previousElapsed - windupDuration
                    );

                projectileTimer += firingDelta;

                float interval = Mathf.Max(
                    0.01f,
                    orbitProjectileInterval
                );

                if (projectileTimer >= interval)
                {
                    projectileTimer -= interval;

                    FireOrbitProjectilePattern();
                }
            }

            yield return null;
        }

        ClearActiveTelegraphs();

        if (!externallyControlled)
        {
            ResetDashPattern();
            PickRandomCircleTarget();

            currentPattern = AttackPattern.DashPattern;
        }

        isOrbitPatternRunning = false;
    }

    // =========================================
    // ENRAGE TRANSITION
    // =========================================

    public void BeginEnrage()
    {
        if (isEnraged ||
            enemyHealth == null ||
            enemyHealth.IsDead)
        {
            return;
        }

        CancelCurrentAction();

        externallyControlled = true;
        isActive = true;
        isEnraged = true;

        // Preserve the previous invulnerability state.
        previousInvulnerability =
            enemyHealth.IsInvulnerable;

        ownsEnrageInvulnerability = true;

        // Apply immediately, before the coroutine waits.
        enemyHealth.SetInvulnerable(true);

        StartAction(EnrageSequence(enemyHealth));
    }

    private IEnumerator EnrageSequence(EnemyHealth health)
    {
        // Phase 1: Stationary transformation.
        currentVelocity = Vector2.zero;

        yield return new WaitForSeconds(
            enragePauseDuration
        );

        // Phase 2: Restore full health.
        health.Heal(health.MaxHealth);

        // End temporary transformation invulnerability.
        ReleaseEnrageInvulnerability();

        // Phase 3: Permanent enhanced orbit.
        if (player != null)
        {
            yield return OrbitPatternSequence(
                continuous: true
            );
        }
    }

    // =========================================
    // ATTACK TELEGRAPHS
    // =========================================

    private void ShowDashProjectileTelegraphs()
    {
        if (telegraphLinePrefab == null ||
            projectileSpawnPoint == null ||
            player == null)
        {
            return;
        }

        SpawnTrackingTelegraphLine(
            projectileSpawnPoint,
            player,
            dashAimDuration,
            projectileSpreadAngle,
            projectileTelegraphColor,
            projectileTelegraphWidth
        );

        SpawnTrackingTelegraphLine(
            projectileSpawnPoint,
            player,
            dashAimDuration,
            -projectileSpreadAngle,
            projectileTelegraphColor,
            projectileTelegraphWidth
        );
    }

    private void ShowOrbitTelegraphs(float duration)
    {
        if (telegraphLinePrefab == null ||
            orbitCenter == null)
        {
            return;
        }

        if (useFastOrbitVariant)
        {
            SpawnTrackingTelegraphLine(
                transform,
                orbitCenter,
                duration,
                projectileSpreadAngle
            );

            SpawnTrackingTelegraphLine(
                transform,
                orbitCenter,
                duration,
                -projectileSpreadAngle
            );
        }
        else
        {
            SpawnTrackingTelegraphLine(
                transform,
                orbitCenter,
                duration,
                0f
            );
        }
    }

    private void SpawnTrackingTelegraphLine(
        Transform origin,
        Transform target,
        float duration,
        float angleOffsetDegrees,
        Color? color = null,
        float width = 0.08f
    )
    {
        if (telegraphLinePrefab == null ||
            origin == null ||
            target == null)
        {
            return;
        }

        GameObject telegraphObject = Instantiate(
            telegraphLinePrefab,
            origin.position,
            Quaternion.identity
        );

        AttackTelegraphLine telegraphLine =
            telegraphObject.GetComponent<AttackTelegraphLine>();

        if (telegraphLine != null)
        {
            telegraphLine.InitializeTracking(
                origin,
                target,
                telegraphLineLength,
                duration,
                angleOffsetDegrees,
                color ?? Color.white,
                width
            );

            RegisterTelegraph(telegraphLine);
        }
        else
        {
            Destroy(telegraphObject);
        }
    }

    private void RegisterTelegraph(
        AttackTelegraphLine telegraphLine
    )
    {
        activeTelegraphs.Add(telegraphLine);

        telegraphLine.SetOwner(transform);
    }

    private void ClearActiveTelegraphs()
    {
        for (int i = 0; i < activeTelegraphs.Count; i++)
        {
            if (activeTelegraphs[i] != null)
            {
                Destroy(activeTelegraphs[i].gameObject);
            }
        }

        activeTelegraphs.Clear();
    }

    // =========================================
    // PROJECTILE ATTACKS
    // =========================================

    private void FireDashProjectiles(
        Vector2 lockedTargetPosition
    )
    {
        if (projectilePrefab == null ||
            projectileSpawnPoint == null)
        {
            return;
        }

        Vector2 direction =
            (lockedTargetPosition -
            (Vector2)projectileSpawnPoint.position).normalized;

        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = Vector2.down;
        }

        Vector2 upperDirection =
            RotateVector(
                direction,
                projectileSpreadAngle
            );

        Vector2 lowerDirection =
            RotateVector(
                direction,
                -projectileSpreadAngle
            );

        SpawnProjectile(
            projectilePrefab,
            upperDirection
        );

        SpawnProjectile(
            projectilePrefab,
            lowerDirection
        );
    }

    private void FireOrbitProjectilePattern()
    {
        if (useFastOrbitVariant)
        {
            FireFastOrbitProjectilesAtCenter();
        }
        else
        {
            FireProjectileAtCenter();
        }
    }

    private void FireFastOrbitProjectilesAtCenter()
    {
        if (dashProjectilePrefab == null ||
            projectileSpawnPoint == null ||
            orbitCenter == null)
        {
            return;
        }

        Vector2 direction =
            ((Vector2)orbitCenter.position -
             (Vector2)projectileSpawnPoint.position).normalized;

        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = Vector2.right;
        }

        Vector2 upperDirection =
            RotateVector(
                direction,
                projectileSpreadAngle
            );

        Vector2 lowerDirection =
            RotateVector(
                direction,
                -projectileSpreadAngle
            );

        SpawnProjectile(
            dashProjectilePrefab,
            upperDirection
        );

        SpawnProjectile(
            dashProjectilePrefab,
            lowerDirection
        );
    }

    private void FireProjectileAtCenter()
    {
        if (projectilePrefab == null ||
            projectileSpawnPoint == null ||
            orbitCenter == null)
        {
            return;
        }

        Vector2 direction =
            ((Vector2)orbitCenter.position -
             (Vector2)projectileSpawnPoint.position).normalized;

        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = Vector2.right;
        }

        SpawnProjectile(
            projectilePrefab,
            direction
        );
    }

    private Vector2 RotateVector(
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

    private void SpawnProjectile(
        GameObject prefabToSpawn,
        Vector2 direction
    )
    {
        GameObject projectileObject = Instantiate(
            prefabToSpawn,
            projectileSpawnPoint.position,
            Quaternion.identity
        );

        EnemyProjectile regularProjectile =
            projectileObject.GetComponent<EnemyProjectile>();

        if (regularProjectile != null)
        {
            regularProjectile.Initialize(direction);
            return;
        }

        EnemySpeedShiftProjectile shiftingProjectile =
            projectileObject.GetComponent<EnemySpeedShiftProjectile>();

        if (shiftingProjectile != null)
        {
            shiftingProjectile.Initialize(direction);
        }
    }

    // =========================================
    // EDITOR VISUALIZATION
    // =========================================

    private void OnDrawGizmosSelected()
    {
        if (player == null)
            return;

        Vector2 circleCenter =
            Application.isPlaying &&
            isOrbitPatternRunning &&
            orbitCenter != null
                ? (Vector2)orbitCenter.position
                : (Vector2)player.position;

        Vector2 currentTarget = Application.isPlaying
            ? GetCurrentCircleTarget()
            : circleCenter + Vector2.right * circleRadius;

        Gizmos.color = Color.green;

        Gizmos.DrawWireSphere(
            transform.position,
            activationRange
        );

        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            circleCenter,
            circleRadius
        );

        Gizmos.color = Color.cyan;

        Gizmos.DrawWireSphere(
            currentTarget,
            0.25f
        );

        Gizmos.color = Color.white;

        Gizmos.DrawLine(
            transform.position,
            currentTarget
        );

        Vector2 orbitStartPoint =
            circleCenter +
            GetOrbitOffset(orbitStartAngleDegrees);

        Gizmos.color = Color.blue;

        Gizmos.DrawWireSphere(
            orbitStartPoint,
            0.3f
        );

        Gizmos.DrawLine(
            circleCenter,
            orbitStartPoint
        );

        Gizmos.color = Color.red;

        Gizmos.DrawWireSphere(
            transform.position,
            dashDamageCheckRadius
        );

        if (projectileSpawnPoint != null)
        {
            Gizmos.color = Color.magenta;

            Vector2 previewDirection =
                Application.isPlaying &&
                dashDirection.sqrMagnitude > 0.0001f
                    ? dashDirection
                    : ((Vector2)player.position -
                       (Vector2)transform.position).normalized;

            if (previewDirection.sqrMagnitude < 0.0001f)
            {
                previewDirection = Vector2.right;
            }

            Vector2 previewUp = RotateVector(
                previewDirection,
                projectileSpreadAngle
            );

            Vector2 previewDown = RotateVector(
                previewDirection,
                -projectileSpreadAngle
            );

            Gizmos.DrawLine(
                projectileSpawnPoint.position,
                projectileSpawnPoint.position +
                (Vector3)(previewUp * 1.5f)
            );

            Gizmos.DrawLine(
                projectileSpawnPoint.position,
                projectileSpawnPoint.position +
                (Vector3)(previewDown * 1.5f)
            );
        }
    }
}