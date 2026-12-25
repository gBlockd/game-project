using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Handles the player's attack input and attack execution.
/// 
/// Responsibilities:
/// - receives attack input from the Input System,
/// - selects the attack type based on active combat overrides,
/// - determines attack direction based on mouse position,
/// - positions and rotates the close-range attack hitbox,
/// - fires a short-lived ranged melee hitbox,
/// - enforces attack cooldown timing.
/// </summary>
public class PlayerAttack : MonoBehaviour
{

    [Header("Attack")]
    public GameObject attackHitboxObject;
    public float attackRange = 1.2f;
    public float attackDuration = 0.1f;
    public float attackCooldown = 0.5f;

    [Header("Ranged Melee")]
    public float rangedMeleeSpawnDistance = 1.2f;
    public float rangedMeleeLifetime = 0.5f;
    public float rangedMeleeInitialSpeed = 22f;
    public float rangedMeleeDeceleration = 80f;
    public float rangedMeleeCooldown = 0.5f;

    // Cached reference to the main camera, used to convert mouse position
    // from screen space to world space.
    private Camera mainCamera;

    // Set when attack input is received, then consumed in Update().
    private bool attackPressed;

    private double meleeReadyTime;
    private double rangedMeleeReadyTime;

    private double hitboxEndTime;
    private bool hitboxActive;

    private bool CanAttack =>
        Time.timeAsDouble >= meleeReadyTime;

    private bool CanRangedMelee =>
        Time.timeAsDouble >= rangedMeleeReadyTime;

    private PlayerCombat combat;
    private Transform rangedHitboxStaging;

    /// <summary>
    /// Caches references used by melee and ranged melee attacks.
    /// </summary>
    private void Awake()
    {
        mainCamera = Camera.main;
        combat = GetComponent<PlayerCombat>();
    }

    private Transform GetRangedHitboxStaging()
    {
        if (rangedHitboxStaging != null)
            return rangedHitboxStaging;

        GameObject staging =
            new GameObject("Ranged Hitbox Staging");

        staging.SetActive(false);

        rangedHitboxStaging = staging.transform;

        rangedHitboxStaging.SetParent(
            transform,
            false
        );

        return rangedHitboxStaging;
    }

    private void OnEnable()
    {
        ClearInputState();
    }

    /// <summary>
    /// Clears any attack inputs that were queued before pausing or disabling controls.
    /// </summary>
    public void ClearInputState()
    {
        attackPressed = false;
    }

    /// <summary>
    /// Input System callback for the primary attack input.
    ///
    /// </summary>
    /// <param name="context">Input callback context from the new Input System.</param>
    public void OnAttack(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            attackPressed = true;
        }
    }

    private void CancelActiveHitbox()
    {
        ClearInputState();

        hitboxActive = false;

        if (attackHitboxObject != null)
            attackHitboxObject.SetActive(false);
    }

    private void OnDisable()
    {
        CancelActiveHitbox();
    }

    private void Update()
    {
        if (hitboxActive &&
            Time.timeAsDouble >= hitboxEndTime)
        {
            hitboxActive = false;

            if (attackHitboxObject != null)
                attackHitboxObject.SetActive(false);
        }

        if (combat == null || !combat.CanStartAttacks)
        {
            ClearInputState();
            return;
        }

        if (attackPressed)
            TryPerformAttack();

        ClearInputState();
    }

    private void TryPerformAttack()
    {
        if (combat.IsRangedMeleeForced)
        {
            if (CanRangedMelee)
                PerformRangedMeleeAttack();

            return;
        }

        if (CanAttack)
            PerformAttack();
    }

    private void BeginMeleeTiming()
    {
        double now = Time.timeAsDouble;

        hitboxEndTime =
            now + Mathf.Max(0f, attackDuration);

        meleeReadyTime =
            hitboxEndTime + Mathf.Max(0f, attackCooldown);

        hitboxActive = true;
    }

    private void PerformAttack()
    {
        if (attackHitboxObject == null ||
            mainCamera == null ||
            Mouse.current == null)
        {
            return;
        }

        Vector2 attackDirection =
            GetAimDirection(transform.position);

        attackHitboxObject.transform.position =
            (Vector2)transform.position +
            attackDirection * attackRange;

        attackHitboxObject.transform.rotation =
            GetRotationFromDirection(attackDirection);

        AttackHitbox attackHitbox =
            attackHitboxObject.GetComponent<AttackHitbox>();

        if (attackHitbox != null)
        {
            attackHitbox.ConfigureOwner(combat);
        }

        BeginMeleeTiming();

        attackHitboxObject.SetActive(true);
    }

    /// <summary>
    /// Spawns a detached copy of the melee hitbox and launches it forward briefly.
    ///
    /// The spawned object reuses AttackHitbox for damage, marks, knockback,
    /// checkpoint activation, and button activation.
    /// </summary>

    private void PerformRangedMeleeAttack()
    {
        if (attackHitboxObject == null ||
            mainCamera == null ||
            Mouse.current == null)
        {
            return;
        }

        Vector2 attackDirection =
            GetAimDirection(transform.position);

        Vector2 spawnPosition =
            (Vector2)transform.position +
            attackDirection * rangedMeleeSpawnDistance;

        GameObject rangedHitboxObject = Instantiate(
            attackHitboxObject,
            GetRangedHitboxStaging(),
            false
        );

        rangedHitboxObject.SetActive(false);

        Transform hitboxTransform =
            rangedHitboxObject.transform;

        hitboxTransform.SetParent(null, false);

        hitboxTransform.SetPositionAndRotation(
            spawnPosition,
            GetRotationFromDirection(attackDirection)
        );

        AttackHitbox attackHitbox =
            rangedHitboxObject.GetComponent<AttackHitbox>();

        if (attackHitbox != null)
        {
            attackHitbox.ConfigureOwner(combat);
        }

        RangedMeleeProjectile rangedProjectile =
            rangedHitboxObject.GetComponent<RangedMeleeProjectile>();

        if (rangedProjectile == null)
        {
            rangedProjectile =
                rangedHitboxObject.AddComponent<RangedMeleeProjectile>();
        }

        rangedProjectile.Initialize(
            attackDirection,
            rangedMeleeInitialSpeed,
            rangedMeleeDeceleration,
            rangedMeleeLifetime
        );

        rangedMeleeReadyTime =
            Time.timeAsDouble +
            Mathf.Max(0f, rangedMeleeCooldown);

        rangedHitboxObject.SetActive(true);
    }


    private Vector2 GetAimDirection(Vector2 origin)
    {
        Vector3 mouseScreenPosition = Mouse.current.position.ReadValue();
        Vector3 mouseWorldPosition = mainCamera.ScreenToWorldPoint(mouseScreenPosition);
        mouseWorldPosition.z = 0f;

        Vector2 attackDirection = ((Vector2)mouseWorldPosition - origin).normalized;

        // Fallback direction in the rare case that the mouse is effectively
        // at the player's position, which would otherwise result in a zero vector.
        if (attackDirection.sqrMagnitude < 0.0001f)
        {
            attackDirection = Vector2.right;
        }

        return attackDirection;
    }

    private Quaternion GetRotationFromDirection(Vector2 direction)
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        return Quaternion.Euler(0f, 0f, angle);
    }
}
