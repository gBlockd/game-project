using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Handles the player's attack input and attack execution.
/// 
/// Responsibilities:
/// - receives attack input from the Input System,
/// - switches between close-range melee and ranged melee modes,
/// - determines attack direction based on mouse position,
/// - positions and rotates the close-range attack hitbox,
/// - fires a short-lived ranged melee hitbox,
/// - enforces attack cooldown timing.
/// </summary>
public class PlayerAttack : MonoBehaviour
{
    public enum AttackMode
    {
        CloseMelee,
        RangedMelee
    }

    [Header("Attack Mode")]
    public AttackMode currentAttackMode = AttackMode.CloseMelee;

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
    private bool rangedMeleePressed;

    // Prevents attacks from being started while the current attack/cooldown is active.
    private bool canAttack = true;
    private bool canRangedMelee = true;

    private PlayerCombat combat;

    /// <summary>
    /// Caches references used by melee and ranged melee attacks.
    /// </summary>
    private void Awake()
    {
        mainCamera = Camera.main;
        combat = GetComponent<PlayerCombat>();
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
        rangedMeleePressed = false;
    }

    /// <summary>
    /// Input System callback for the primary attack input.
    ///
    /// The active attack mode decides whether this input performs close-range
    /// melee or the ranged melee projectile attack. Berserk always forces ranged melee.
    /// </summary>
    /// <param name="context">Input callback context from the new Input System.</param>
    public void OnAttack(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            attackPressed = true;
        }
    }

    /// <summary>
    /// Input System callback for toggling between close-range and ranged melee modes.
    /// Bind this to whichever mode-switch control you choose.
    /// </summary>
    /// <param name="context">Input callback context from the new Input System.</param>
    public void OnToggleAttackMode(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            ToggleAttackMode();
        }
    }


    public void SetAttackMode(AttackMode attackMode)
    {
        if (attackMode == AttackMode.RangedMelee &&
            (combat == null ||
             !combat.HasCapability(PlayerCapability.RangedMelee)))
        {
            currentAttackMode = AttackMode.CloseMelee;
            return;
        }

        currentAttackMode = attackMode;
    }

    public void ToggleAttackMode()
    {
        SetAttackMode(
            currentAttackMode == AttackMode.CloseMelee
                ? AttackMode.RangedMelee
                : AttackMode.CloseMelee
        );
    }

    /// <summary>
    /// Optional debug shortcut for firing ranged melee directly.
    ///
    /// This can be removed once the mode switch flow is fully wired.
    /// </summary>
    /// <param name="context">Input callback context from the new Input System.</param>
    public void OnRangedMelee(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            rangedMeleePressed = true;
        }
    }

    /// <summary>
    /// Checks for queued attack inputs and starts whichever attacks are allowed.
    /// 
    /// Each input flag is cleared after being processed so each press only
    /// requests one attack.
    /// </summary>
    /// 
    public void CancelActiveHitbox()
    {
        ClearInputState();

        if (attackHitboxObject != null)
            attackHitboxObject.SetActive(false);
    }
    private void Update()
    {
        if (combat == null || !combat.CanStartAttacks)
        {
            ClearInputState();
            return;
        }

        if (!combat.HasCapability(PlayerCapability.RangedMelee))
            currentAttackMode = AttackMode.CloseMelee;

        if (attackPressed)
            TryPerformCurrentAttackMode();

        if (rangedMeleePressed &&
            canRangedMelee &&
            combat.CanUseRangedMelee)
        {
            StartCoroutine(PerformRangedMeleeAttack());
        }

        ClearInputState();
    }

    private void TryPerformCurrentAttackMode()
    {
        bool useRangedMelee =
            combat.IsRangedMeleeForced ||
            (currentAttackMode == AttackMode.RangedMelee &&
             combat.CanUseRangedMelee);

        if (useRangedMelee)
        {
            if (canRangedMelee)
                StartCoroutine(PerformRangedMeleeAttack());

            return;
        }

        if (canAttack)
            StartCoroutine(PerformAttack());
    }

    /// <summary>
    /// Executes a single melee attack sequence.
    /// 
    /// Steps:
    /// - validates required references,
    /// - blocks further attacks,
    /// - calculates attack direction from player to mouse,
    /// - positions and rotates the attack hitbox,
    /// - enables the hitbox for a short duration,
    /// - disables the hitbox,
    /// - waits out the attack cooldown,
    /// - re-enables attacking.
    /// </summary>
    private IEnumerator PerformAttack()
    {
        if (attackHitboxObject == null || mainCamera == null)
            yield break;

        canAttack = false;

        Vector2 attackDirection = GetAimDirection(transform.position);

        attackHitboxObject.transform.position = (Vector2)transform.position + attackDirection * attackRange;
        attackHitboxObject.transform.rotation = GetRotationFromDirection(attackDirection);

        AttackHitbox attackHitbox = attackHitboxObject.GetComponent<AttackHitbox>();
        if (attackHitbox != null)
        {
            attackHitbox.ConfigureOwner(combat);
        }

        attackHitboxObject.SetActive(true);

        yield return new WaitForSeconds(attackDuration);

        attackHitboxObject.SetActive(false);

        yield return new WaitForSeconds(attackCooldown);

        canAttack = true;
    }

    /// <summary>
    /// Spawns a detached copy of the melee hitbox and launches it forward briefly.
    ///
    /// The spawned object reuses AttackHitbox for damage, marks, knockback,
    /// checkpoint activation, and button activation.
    /// </summary>

    private IEnumerator PerformRangedMeleeAttack()
    {
        if (attackHitboxObject == null ||
            mainCamera == null ||
            Mouse.current == null)
        {
            yield break;
        }

        canRangedMelee = false;

        Vector2 attackDirection =
            GetAimDirection(transform.position);

        Vector2 spawnPosition =
            (Vector2)transform.position +
            attackDirection * rangedMeleeSpawnDistance;

        GameObject stagingObject =
            new GameObject("Ranged Hitbox Staging");

        stagingObject.SetActive(false);

        GameObject rangedHitboxObject = Instantiate(
            attackHitboxObject,
            spawnPosition,
            GetRotationFromDirection(attackDirection),
            stagingObject.transform
        );

        rangedHitboxObject.SetActive(false);
        rangedHitboxObject.transform.SetParent(null, true);

        Destroy(stagingObject);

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

        rangedHitboxObject.SetActive(true);

        yield return new WaitForSeconds(rangedMeleeCooldown);

        canRangedMelee = true;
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
