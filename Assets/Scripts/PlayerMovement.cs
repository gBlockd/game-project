using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("Horizontal Movement")]
    public float moveSpeed = 8f;
    public float acceleration = 20f;
    public float deceleration = 25f;

    [Header("Jump")]
    public float jumpSpeed = 10f;
    [Range(0f, 1f)] public float jumpCutMultiplier = 0.5f;
    public float coyoteTimeDuration = 0.1f;

    [Header("Flight")]
    public float maxFlightTime = 5f;
    public float groundTakeoffSpeed = 12f;
    public float flightAcceleration = 30f;
    public float maxRiseSpeed = 10f;

    [Header("Ground Check")]
    public Collider2D bodyCollider;
    public float groundCheckDistance = 0.08f;
    public float groundCheckHeight = 0.06f;
    [Range(0.1f, 1f)] public float groundCheckWidthMultiplier = 0.9f;
    public LayerMask groundLayer;

    [Header("Wall Check")]
    public float wallCheckDistance = 0.08f;
    [Range(0.1f, 1f)] public float wallCheckHeightMultiplier = 0.8f;

    [Header("Fall Settings")]
    public float maxFallSpeed = -12f;
    public float glideGravityMultiplier = 0.2f;
    public float glideFallSpeedMultiplier = 0.2f;
    public float diveGravityMultiplier = 2.5f;
    public float diveFallSpeedMultiplier = 1.5f;

    [Header("Dash")]
    public float dashSpeed = 20f;
    public float dashDuration = 0.12f;
    public float dashEndSpeed = 16f;
    public int maxDashCharges = 3;
    public float dashCooldown = 0.5f;

    [Header("Damage Knockback")]
    public float damageKnockbackMoveDuration = 0.25f;
    public float damageKnockbackHorizontalSpeed = 14f;
    public float damageKnockbackUpSpeed = 9f;
    public float damageKnockbackDecay = 4f;

    private Rigidbody2D rb;
    private Camera mainCamera;
    private PlayerEnergy playerEnergy;
    private PlayerInput playerInput;
    private PlayerControlLock controlLock;
    private PlayerMotionOverride motion;

    private float horizontalInput;
    private bool jumpPressed;
    private bool flyHeld;
    private bool diveHeld;
    private bool dashPressed;
    private bool isInFlightMode;

    private bool hasFlightAbility;
    private bool hasDashAbility;

    private float currentHorizontalSpeed;
    private float currentFlightTime;

    private bool isGrounded;
    private bool wasGrounded;

    private bool hasStartedJump;
    private float coyoteTimeCounter;
    private bool wasGliding;
    private int currentDashCharges;
    private int facingDirection = 1;
    private Vector2 lastGroundedPosition;

    public float CurrentFlightTime => currentFlightTime;
    public float MaxFlightTime => maxFlightTime;
    public int CurrentDashCharges => currentDashCharges;
    public int MaxDashCharges => maxDashCharges;
    public bool HasFlightAbility => hasFlightAbility;
    public bool HasDashAbility => hasDashAbility;
    public int FacingDirection => facingDirection;
    public bool IsMovementDisabled => motion != null && motion.IsKnockback;
    public Vector2 LastGroundedPosition => lastGroundedPosition;

    private bool InputLocked => controlLock != null && controlLock.IsInputLocked;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        mainCamera = Camera.main;
        playerEnergy = GetComponent<PlayerEnergy>();
        playerInput = GetComponent<PlayerInput>();
        controlLock = GetComponent<PlayerControlLock>();
        motion = new PlayerMotionOverride(this, rb);
        lastGroundedPosition = transform.position;

        if (bodyCollider == null)
            bodyCollider = GetComponent<Collider2D>();

        RefreshUnlockedAbilityState();
    }

    private void Start()
    {
        RefreshUnlockedAbilityState();
    }

    private void OnDisable()
    {
        ResetMomentum();
    }

    public void RefreshUnlockedAbilityState()
    {
        hasFlightAbility = GameStateManager.Instance != null && GameStateManager.Instance.HasFlightAbility;
        hasDashAbility = GameStateManager.Instance != null && GameStateManager.Instance.HasDashAbility;

        currentFlightTime = hasFlightAbility ? maxFlightTime : 0f;
        currentDashCharges = hasDashAbility ? maxDashCharges : 0;

        if (!hasFlightAbility)
        {
            flyHeld = false;
            isInFlightMode = false;
        }

        if (!hasDashAbility)
        {
            dashPressed = false;
            if (motion != null && (motion.IsDashing ||
                motion.CurrentPhase == PlayerMotionOverride.Phase.DashCooldown))
                motion.Cancel();
        }
    }

    public void ResetMomentum()
    {
        motion?.Cancel();
        ResetLocomotionState();
    }

    private void ResetLocomotionState()
    {
        ClearInputState();
        currentHorizontalSpeed = 0f;
        hasStartedJump = false;
        coyoteTimeCounter = 0f;
        isInFlightMode = false;
        wasGliding = false;
    }

    public void ClearInputState()
    {
        horizontalInput = 0f;
        jumpPressed = false;
        flyHeld = false;
        diveHeld = false;
        dashPressed = false;
    }

    private void SetHorizontalInput(float value)
    {
        horizontalInput = value;
        if (horizontalInput > 0.01f)
            facingDirection = 1;
        else if (horizontalInput < -0.01f)
            facingDirection = -1;
    }

    public void OnMoveHorizontal(InputAction.CallbackContext context)
    {
        if (!InputLocked)
            SetHorizontalInput(context.ReadValue<float>());
    }

    public void OnJump(InputAction.CallbackContext context)
    {
        if (InputLocked || IsMovementDisabled)
            return;

        if (context.performed)
        {
            jumpPressed = true;
        }
        else if (context.canceled && motion != null && !motion.IsDashing)
        {
            if (hasStartedJump && rb.linearVelocity.y > 0f)
            {
                rb.linearVelocity = new Vector2(
                    rb.linearVelocity.x,
                    rb.linearVelocity.y * jumpCutMultiplier
                );
            }
        }
    }

    public void OnFly(InputAction.CallbackContext context)
    {
        flyHeld = !InputLocked && !IsMovementDisabled && hasFlightAbility
            && context.ReadValueAsButton();
    }

    public void OnDive(InputAction.CallbackContext context)
    {
        diveHeld = !InputLocked && !IsMovementDisabled && context.ReadValueAsButton();
    }

    public void OnDash(InputAction.CallbackContext context)
    {
        if (InputLocked || !hasDashAbility || IsMovementDisabled)
            return;
        if (context.performed)
            dashPressed = true;
    }

    public void ApplyDamageKnockback()
    {
        if (motion == null || !isActiveAndEnabled ||
            (controlLock != null && controlLock.IsFrozen))
            return;

        ResetLocomotionState();

        Vector2 knockbackVelocity = new Vector2(
            -facingDirection * damageKnockbackHorizontalSpeed,
            damageKnockbackUpSpeed
        );

        motion.BeginKnockback(knockbackVelocity, damageKnockbackMoveDuration,
            damageKnockbackDecay, RefreshHeldHorizontalInput);
    }

    private void RefreshHeldHorizontalInput()
    {
        if (InputLocked || playerInput == null || !playerInput.isActiveAndEnabled ||
            playerInput.actions == null)
            return;

        InputAction action = playerInput.actions.FindAction("Gameplay/MoveHorizontal", false);
        if (action != null && action.enabled)
            SetHorizontalInput(action.ReadValue<float>());
    }

    private void Update()
    {
        wasGrounded = isGrounded;
        isGrounded = CheckGrounded();

        if (isGrounded)
        {
            lastGroundedPosition = transform.position;
            hasStartedJump = false;
            isInFlightMode = false;
            coyoteTimeCounter = coyoteTimeDuration;
        }
        else
        {
            coyoteTimeCounter -= Time.deltaTime;
        }

        if (isGrounded && !wasGrounded)
        {
            if (hasFlightAbility)
                currentFlightTime = maxFlightTime;
            if (hasDashAbility)
                currentDashCharges = maxDashCharges;
        }

        if (IsMovementDisabled || InputLocked)
        {
            jumpPressed = false;
            dashPressed = false;
            return;
        }

        if (dashPressed)
        {
            dashPressed = false;
            TryBeginDash();
        }
    }

    private void TryBeginDash()
    {
        if (!hasDashAbility || !motion.CanDash || InputLocked)
            return;
        if (mainCamera == null)
            mainCamera = Camera.main;
        if (mainCamera == null || Mouse.current == null)
            return;

        Vector3 mouseScreenPosition = Mouse.current.position.ReadValue();
        Vector3 mouseWorldPosition = mainCamera.ScreenToWorldPoint(mouseScreenPosition);
        mouseWorldPosition.z = 0f;
        Vector2 direction = (mouseWorldPosition - transform.position).normalized;
        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector2.right;

        if (currentDashCharges > 0)
            currentDashCharges--;
        else if (playerEnergy == null || !playerEnergy.TryConsumeCharge())
            return;

        currentHorizontalSpeed = 0f;
        motion.BeginDash(direction, dashSpeed, dashDuration, dashEndSpeed,
            dashCooldown, speed => currentHorizontalSpeed = speed);
    }

    private bool CheckGrounded()
    {
        if (bodyCollider == null)
            return false;

        Bounds bounds = bodyCollider.bounds;
        Vector2 boxSize = new Vector2(
            bounds.size.x * groundCheckWidthMultiplier,
            groundCheckHeight
        );
        Vector2 boxCenter = new Vector2(
            bounds.center.x,
            bounds.min.y - groundCheckDistance
        );

        return Physics2D.OverlapBox(boxCenter, boxSize, 0f, groundLayer);
    }

    private bool CheckWall(int direction)
    {
        if (bodyCollider == null)
            return false;

        Bounds bounds = bodyCollider.bounds;
        Vector2 boxSize = new Vector2(
            wallCheckDistance,
            bounds.size.y * wallCheckHeightMultiplier
        );
        float xPosition = direction > 0
            ? bounds.max.x + wallCheckDistance * 0.5f
            : bounds.min.x - wallCheckDistance * 0.5f;
        Vector2 boxCenter = new Vector2(xPosition, bounds.center.y);

        return Physics2D.OverlapBox(boxCenter, boxSize, 0f, groundLayer);
    }

    private void FixedUpdate()
    {
        if (IsMovementDisabled || motion.IsDashing)
            return;

        HandleHorizontalMovement();
        HandleJump();
        HandleFlight();
        ApplyBetterFallGravity();
        LimitFallSpeed();
    }

    private void HandleHorizontalMovement()
    {
        bool pressingLeftIntoWall = horizontalInput < 0f && CheckWall(-1);
        bool pressingRightIntoWall = horizontalInput > 0f && CheckWall(1);
        bool pressingIntoWall = pressingLeftIntoWall || pressingRightIntoWall;

        if (pressingIntoWall)
        {
            currentHorizontalSpeed = 0f;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (isInFlightMode)
        {
            float targetSpeed = horizontalInput * moveSpeed * 2f;
            float rate = Mathf.Abs(targetSpeed) > 0.01f
                ? acceleration * 2f : deceleration * 2f;
            currentHorizontalSpeed = Mathf.MoveTowards(
                currentHorizontalSpeed, targetSpeed, rate * Time.fixedDeltaTime);
        }
        else
        {
            currentHorizontalSpeed = horizontalInput * moveSpeed;
        }

        rb.linearVelocity = new Vector2(currentHorizontalSpeed, rb.linearVelocity.y);
    }

    private void HandleJump()
    {
        bool flightTakesPriority = hasFlightAbility && flyHeld;

        if (!jumpPressed || flightTakesPriority)
        {
            jumpPressed = false;
            return;
        }

        bool canUseJump = isGrounded || coyoteTimeCounter > 0f;
        if (!canUseJump)
        {
            jumpPressed = false;
            return;
        }

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpSpeed);
        hasStartedJump = true;
        coyoteTimeCounter = 0f;
        jumpPressed = false;
    }

    private void HandleFlight()
    {
        if (!hasFlightAbility)
            return;

        if (isGrounded)
        {
            if (flyHeld)
            {
                isInFlightMode = true;
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, groundTakeoffSpeed);
            }
            return;
        }

        if (flyHeld && currentFlightTime > 0f)
        {
            isInFlightMode = true;
            currentFlightTime -= Time.fixedDeltaTime;
            currentFlightTime = Mathf.Max(currentFlightTime, 0f);
            float newYVelocity = rb.linearVelocity.y + flightAcceleration * Time.fixedDeltaTime;
            newYVelocity = Mathf.Min(newYVelocity, maxRiseSpeed);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, newYVelocity);
        }
    }

    private void ApplyBetterFallGravity()
    {
        bool isFalling = rb.linearVelocity.y < 0f;
        bool isOutOfFlight = currentFlightTime <= 0f;
        bool isGliding = hasFlightAbility && !isGrounded && flyHeld && isFalling && isOutOfFlight;
        bool isDiving = !isGrounded && diveHeld && !flyHeld;

        if (wasGliding && !isGliding)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, maxFallSpeed);

        if (isGliding)
            rb.gravityScale = 3f * glideGravityMultiplier;
        else if (isDiving)
            rb.gravityScale = 3f * diveGravityMultiplier;
        else if (isFalling)
            rb.gravityScale = 2f;
        else
            rb.gravityScale = 3f;

        wasGliding = isGliding;
    }

    private void LimitFallSpeed()
    {
        float currentMaxFallSpeed = maxFallSpeed;
        bool isFalling = rb.linearVelocity.y < 0f;
        bool isOutOfFlight = currentFlightTime <= 0f;
        bool isGliding = hasFlightAbility && !isGrounded && flyHeld && isFalling && isOutOfFlight;
        bool isDiving = !isGrounded && diveHeld && !flyHeld;

        if (isGliding)
            currentMaxFallSpeed *= glideFallSpeedMultiplier;
        else if (isDiving)
            currentMaxFallSpeed *= diveFallSpeedMultiplier;

        if (rb.linearVelocity.y < currentMaxFallSpeed)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, currentMaxFallSpeed);
    }

    private void OnDrawGizmosSelected()
    {
        if (bodyCollider == null)
            return;

        Bounds bounds = bodyCollider.bounds;
        Gizmos.color = Color.yellow;
        Vector3 groundBoxSize = new Vector3(
            bounds.size.x * groundCheckWidthMultiplier, groundCheckHeight, 0f);
        Vector3 groundBoxCenter = new Vector3(
            bounds.center.x, bounds.min.y - groundCheckDistance, 0f);
        Gizmos.DrawWireCube(groundBoxCenter, groundBoxSize);

        Gizmos.color = Color.red;
        Vector3 leftWallBoxSize = new Vector3(
            wallCheckDistance, bounds.size.y * wallCheckHeightMultiplier, 0f);
        Vector3 leftWallBoxCenter = new Vector3(
            bounds.min.x - wallCheckDistance * 0.5f, bounds.center.y, 0f);
        Vector3 rightWallBoxCenter = new Vector3(
            bounds.max.x + wallCheckDistance * 0.5f, bounds.center.y, 0f);
        Gizmos.DrawWireCube(leftWallBoxCenter, leftWallBoxSize);
        Gizmos.DrawWireCube(rightWallBoxCenter, leftWallBoxSize);
    }
}
