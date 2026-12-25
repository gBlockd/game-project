using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Executes charger movement and attack mechanics. Does not choose attacks,
/// count rounds, manage health, or start/stop Unity coroutines.
/// </summary>
public sealed class ChargerAttackExecutor
{
    public struct MovementSettings
    {
        public float Speed, Acceleration, Deceleration, StoppingDistance;
    }

    public struct ShotSettings
    {
        public GameObject NormalPrefab, FastPrefab, TelegraphPrefab;
        public Transform SpawnPoint;
        public float SpreadAngle, TelegraphLength, DashTelegraphWidth;
        public Color DashTelegraphColor;
    }

    public struct DashSettings
    {
        public MovementSettings Chase, Reposition;
        public float AimDuration, AimSpeedMultiplier;
        public float RecoilDuration, RecoilInitialSpeed, RecoilDecayStrength;
        public float ChargeDuration, TravelDistance, DamageCheckRadius;
        public float RepositionDuration, ExhaustionDuration, ExhaustionSpeedMultiplier;
    }

    public struct OrbitSettings
    {
        public float Radius, CenterFollowSpeed, WindupDuration;
        public float RadiusConvergenceDuration, FiringDuration;
        public float ProjectileInterval, StartAngleDegrees;
        public bool Clockwise;
    }

    private readonly Transform owner;
    private readonly EnemyContactDamage contactDamage;
    private readonly List<RaycastHit2D> dashHits =
        new List<RaycastHit2D>(8);
    private readonly AttackTelegraphGroup telegraphs = new AttackTelegraphGroup();
    private Vector2 velocity;

    public bool IsDashing { get; private set; }
    public bool IsOrbiting { get; private set; }
    public bool DashCompleted { get; private set; }
    public Vector2 DashDirection { get; private set; }
    public Transform OrbitCenter { get; private set; }

    public ChargerAttackExecutor(Transform owner, EnemyContactDamage contactDamage)
    {
        this.owner = owner;
        this.contactDamage = contactDamage;
    }

    // Shared by idle pursuit, aim, repositioning and exhaustion.
    public void MoveTowards(Vector2 target, MovementSettings settings,
        float speedMultiplier = 1f)
    {
        Vector2 toTarget = target - (Vector2)owner.position;
        Vector2 desiredVelocity = Vector2.zero;

        if (toTarget.magnitude > settings.StoppingDistance)
            desiredVelocity = toTarget.normalized * settings.Speed * speedMultiplier;

        float rate = desiredVelocity.sqrMagnitude > 0.001f
            ? settings.Acceleration : settings.Deceleration;

        if (speedMultiplier < 1f && velocity.magnitude > desiredVelocity.magnitude)
            rate = settings.Deceleration;

        velocity = Vector2.MoveTowards(velocity, desiredVelocity, rate * Time.deltaTime);
        owner.position += (Vector3)(velocity * Time.deltaTime);
    }

    public void StopMovement()
    {
        velocity = Vector2.zero;
    }

    // The controller must stop its running coroutine before invoking this.
    public void ClearAction(bool cancelled)
    {
        IsDashing = false;
        IsOrbiting = false;
        telegraphs.Clear();

        if (cancelled)
        {
            StopMovement();
            DashDirection = Vector2.zero;
            DashCompleted = false;
        }
    }

    public void Dispose()
    {
        ClearAction(true);
        if (OrbitCenter != null)
        {
            UnityEngine.Object.Destroy(OrbitCenter.gameObject);
            OrbitCenter = null;
        }
    }

    public IEnumerator Dash(Transform player, DashSettings settings,
        ShotSettings shots, Func<Vector2> getChaseTarget, Action retargetAfterDash)
    {
        DashCompleted = false;
        if (player == null)
            yield break;

        // 1. Tracking aim.
        ShowDashTelegraphs(player, settings, shots);
        float elapsed = 0f;
        while (elapsed < settings.AimDuration && player != null)
        {
            MoveTowards(getChaseTarget(), settings.Chase, settings.AimSpeedMultiplier);
            elapsed += Time.deltaTime;
            yield return null;
        }

        telegraphs.Clear();
        if (player == null)
        {
            StopMovement();
            yield break;
        }

        // 2. Lock target and fire.
        Vector2 lockedTarget = player.position;
        DashDirection = (lockedTarget - (Vector2)owner.position).normalized;
        if (DashDirection.sqrMagnitude < 0.0001f)
            DashDirection = Vector2.right;

        EnemyProjectileSpawner.FirePairAt(shots.NormalPrefab, shots.SpawnPoint,
            lockedTarget, shots.SpreadAngle, Vector2.down);
        StopMovement();

        // 3. Recoil, using the existing integrated exponential curve.
        Vector2 recoilStart = owner.position;
        elapsed = 0f;
        while (elapsed < settings.RecoilDuration)
        {
            elapsed = Mathf.Min(elapsed + Time.deltaTime, settings.RecoilDuration);
            float t = elapsed / settings.RecoilDuration;
            owner.position = recoilStart - DashDirection * GetRecoilDistance(t, settings);
            yield return null;
        }

        // 4. Accelerating charge; contact damage is enabled only in this phase.
        IsDashing = true;
        Vector2 dashStart = owner.position;
        elapsed = 0f;
        while (elapsed < settings.ChargeDuration)
        {
            elapsed = Mathf.Min(elapsed + Time.deltaTime, settings.ChargeDuration);
            float t = elapsed / settings.ChargeDuration;
            float distance = settings.TravelDistance * t * t;
            Vector2 previousPosition = owner.position;
            Vector2 nextPosition = dashStart + DashDirection * distance;

            CheckDashContactDamage(previousPosition, nextPosition, settings.DamageCheckRadius);
            owner.position = nextPosition;
            yield return null;
        }

        IsDashing = false;
        StopMovement();

        // 5. Reposition. Target choice remains with the AI.
        if (player != null)
            retargetAfterDash?.Invoke();

        elapsed = 0f;
        while (elapsed < settings.RepositionDuration && player != null)
        {
            MoveTowards(getChaseTarget(), settings.Reposition);
            elapsed += Time.deltaTime;
            yield return null;
        }
        StopMovement();

        // 6. Exhaustion.
        elapsed = 0f;
        while (elapsed < settings.ExhaustionDuration && player != null)
        {
            MoveTowards(getChaseTarget(), settings.Chase, settings.ExhaustionSpeedMultiplier);
            elapsed += Time.deltaTime;
            yield return null;
        }

        // The caller decides what comes next.
        DashCompleted = true;
    }

    private static float GetRecoilDistance(float normalizedTime, DashSettings settings)
    {
        float t = Mathf.Clamp01(normalizedTime);
        float k = Mathf.Max(0.1f, settings.RecoilDecayStrength);
        float endValue = Mathf.Exp(-k);
        float integratedDecay = ((1f - Mathf.Exp(-k * t)) / k - t * endValue)
            / (1f - endValue);
        return settings.RecoilInitialSpeed * settings.RecoilDuration * integratedDecay;
    }

    private void CheckDashContactDamage(
        Vector2 previousPosition,
        Vector2 nextPosition,
        float radius)
    {
        if (contactDamage == null)
            return;

        Vector2 travel = nextPosition - previousPosition;
        float distance = travel.magnitude;

        if (distance <= 0f)
            return;

        ContactFilter2D filter = new ContactFilter2D
        {
            useTriggers = Physics2D.queriesHitTriggers
        };

        filter.SetLayerMask(
            Physics2D.DefaultRaycastLayers
        );

        dashHits.Clear();

        Physics2D.CircleCast(
            previousPosition,
            radius,
            travel / distance,
            filter,
            dashHits,
            distance
        );

        foreach (RaycastHit2D hit in dashHits)
        {
            if (hit.collider == null)
                continue;

            PlayerHealth playerHealth =
                hit.collider.GetComponent<PlayerHealth>();

            if (playerHealth != null)
            {
                contactDamage.TryDamagePlayer(playerHealth);
            }
        }
    }

    public IEnumerator Orbit(Transform player, OrbitSettings settings, ShotSettings shots,
        bool fast, bool continuous, Func<float> sharedAngle)
    {
        if (player == null)
            yield break;

        IsOrbiting = true;
        StopMovement();
        InitializeOrbitCenter(player);

        Vector2 initialOffset = (Vector2)owner.position - (Vector2)OrbitCenter.position;
        float initialRadius = initialOffset.magnitude;
        float initialAngle = initialRadius > 0.0001f
            ? Mathf.Atan2(initialOffset.y, initialOffset.x) * Mathf.Rad2Deg
            : settings.StartAngleDegrees;

        float windupDuration = Mathf.Max(0.01f, settings.WindupDuration);
        float convergenceDuration = Mathf.Clamp(settings.RadiusConvergenceDuration,
            0.01f, windupDuration);
        float firingDuration = Mathf.Max(0.01f, settings.FiringDuration);
        float totalDuration = windupDuration + firingDuration;
        float angularSpeed = 360f / firingDuration;
        float directionMultiplier = settings.Clockwise ? -1f : 1f;

        bool usePairedAngle = sharedAngle != null;
        float initialAngleCorrection = usePairedAngle
            ? Mathf.DeltaAngle(sharedAngle(), initialAngle) : 0f;

        ShowOrbitTelegraphs(windupDuration, shots, fast);

        float elapsed = 0f;
        float projectileTimer = 0f;
        bool hasStartedFiring = false;

        while ((continuous || elapsed < totalDuration) && player != null)
        {
            float previousElapsed = elapsed;
            elapsed = continuous ? elapsed + Time.deltaTime
                : Mathf.Min(elapsed + Time.deltaTime, totalDuration);

            OrbitCenter.position = Vector2.MoveTowards(OrbitCenter.position,
                player.position, settings.CenterFollowSpeed * Time.deltaTime);

            float radiusProgress = Mathf.Clamp01(elapsed / convergenceDuration);
            float radius = Mathf.SmoothStep(initialRadius, settings.Radius, radiusProgress);
            float angle;

            if (usePairedAngle)
            {
                float correction = Mathf.Lerp(initialAngleCorrection, 0f,
                    Mathf.SmoothStep(0f, 1f, radiusProgress));
                angle = sharedAngle() + correction;
            }
            else
            {
                angle = initialAngle + directionMultiplier * angularSpeed * elapsed;
            }

            float radians = Mathf.Repeat(angle, 360f) * Mathf.Deg2Rad;
            Vector2 orbitOffset = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * radius;
            owner.position = (Vector2)OrbitCenter.position + orbitOffset;

            if (elapsed >= windupDuration)
            {
                if (!hasStartedFiring)
                {
                    hasStartedFiring = true;
                    telegraphs.Clear();
                }

                float firingDelta = Mathf.Max(0f, elapsed - windupDuration)
                    - Mathf.Max(0f, previousElapsed - windupDuration);
                projectileTimer += firingDelta;
                float interval = Mathf.Max(0.01f, settings.ProjectileInterval);
                if (projectileTimer >= interval)
                {
                    projectileTimer -= interval;
                    FireOrbitProjectiles(shots, fast);
                }
            }

            yield return null;
        }

        telegraphs.Clear();
        IsOrbiting = false;
    }

    private void InitializeOrbitCenter(Transform player)
    {
        if (OrbitCenter == null)
        {
            GameObject center = new GameObject($"{owner.gameObject.name} Orbit Center");
            OrbitCenter = center.transform;
        }
        OrbitCenter.position = player.position;
    }

    private void ShowDashTelegraphs(Transform player, DashSettings settings, ShotSettings shots)
    {
        telegraphs.ShowTracking(shots.TelegraphPrefab, owner, shots.SpawnPoint, player,
            shots.TelegraphLength, settings.AimDuration, shots.SpreadAngle,
            shots.DashTelegraphColor, shots.DashTelegraphWidth);
        telegraphs.ShowTracking(shots.TelegraphPrefab, owner, shots.SpawnPoint, player,
            shots.TelegraphLength, settings.AimDuration, -shots.SpreadAngle,
            shots.DashTelegraphColor, shots.DashTelegraphWidth);
    }

    private void ShowOrbitTelegraphs(float duration, ShotSettings shots, bool fast)
    {
        telegraphs.ShowTracking(shots.TelegraphPrefab, owner, owner, OrbitCenter,
            shots.TelegraphLength, duration, fast ? shots.SpreadAngle : 0f);
        if (fast)
            telegraphs.ShowTracking(shots.TelegraphPrefab, owner, owner, OrbitCenter,
                shots.TelegraphLength, duration, -shots.SpreadAngle);
    }

    private void FireOrbitProjectiles(ShotSettings shots, bool fast)
    {
        if (OrbitCenter == null)
            return;
        if (fast)
            EnemyProjectileSpawner.FirePairAt(shots.FastPrefab, shots.SpawnPoint,
                OrbitCenter.position, shots.SpreadAngle, Vector2.right);
        else
            EnemyProjectileSpawner.FireAt(shots.NormalPrefab, shots.SpawnPoint,
                OrbitCenter.position, Vector2.right);
    }
}