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

    private Camera mainCamera;
    private PlayerEnergy playerEnergy;
    private PlayerInput playerInput;
    private PlayerControlLock controlLock;
    private PlayerMotionOverride motion;
    private PlayerLocomotion locomotion;
    private PlayerCapabilities capabilities;

    private float horizontalInput;
    private bool jumpPressed, flyHeld, diveHeld, dashPressed;
    private bool hasFlightAbility, hasDashAbility;
    private int currentDashCharges;
    private int facingDirection = 1;

    public float CurrentFlightTime => locomotion != null ? locomotion.CurrentFlightTime : 0f;
    public float MaxFlightTime => maxFlightTime;
    public int CurrentDashCharges => currentDashCharges;
    public int MaxDashCharges => maxDashCharges;
    public bool HasFlightAbility => hasFlightAbility;
    public bool HasDashAbility => hasDashAbility;
    public int FacingDirection => facingDirection;
    public bool IsMovementDisabled => motion != null && motion.IsKnockback;
    public Vector2 LastGroundedPosition => locomotion != null
        ? locomotion.LastGroundedPosition : (Vector2)transform.position;

    private bool InputLocked => controlLock != null && controlLock.IsInputLocked;

    private void Awake()
    {
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        mainCamera = Camera.main;
        playerEnergy = GetComponent<PlayerEnergy>();
        playerInput = GetComponent<PlayerInput>();
        controlLock = GetComponent<PlayerControlLock>();
        motion = new PlayerMotionOverride(this, rb);
        locomotion = new PlayerLocomotion(rb, transform.position);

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
        PlayerCapabilities source =
            GameStateManager.Instance != null
                ? GameStateManager.Instance.Capabilities
                : null;

        if (capabilities != source)
        {
            if (capabilities != null)
                capabilities.Changed -= ApplyCapabilityState;

            capabilities = source;

            if (capabilities != null)
                capabilities.Changed += ApplyCapabilityState;
        }

        ApplyCapabilityState(
            capabilities != null
                ? capabilities.Current
                : PlayerCapability.None
        );
    }


    public void ResetMomentum()
    {
        motion?.Cancel();
        ResetLocomotionState();
    }

    private void ApplyCapabilityState(PlayerCapability available)
    {
        bool flightAvailable =
            (available & PlayerCapability.Flight) != 0;

        bool dashAvailable =
            (available & PlayerCapability.Dash) != 0;

        if (hasFlightAbility != flightAvailable)
        {
            hasFlightAbility = flightAvailable;

            locomotion?.RefreshFlightAbility(
                hasFlightAbility,
                maxFlightTime
            );

            if (!hasFlightAbility)
                flyHeld = false;
        }

        if (hasDashAbility != dashAvailable)
        {
            hasDashAbility = dashAvailable;

            currentDashCharges = hasDashAbility
                ? maxDashCharges
                : 0;

            if (!hasDashAbility)
            {
                dashPressed = false;

                if (motion != null && motion.IsDashing)
                {
                    motion.Cancel();
                    locomotion?.SetHorizontalSpeed(0f);
                }
            }
        }
    }
    private void OnDestroy()
    {
        if (capabilities != null)
            capabilities.Changed -= ApplyCapabilityState;
    }

    private void ResetLocomotionState()
    {
        ClearInputState();
        locomotion?.ResetState();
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
            jumpPressed = true;
        else if (context.canceled && motion != null && !motion.IsDashing)
            locomotion.CutJump(jumpCutMultiplier);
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
            damageKnockbackUpSpeed);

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
        bool grounded = PlayerGroundProbe.IsGrounded(bodyCollider, GetProbeSettings());
        bool landed = locomotion.ObserveGround(grounded, transform.position,
            coyoteTimeDuration, Time.deltaTime, hasFlightAbility, maxFlightTime);

        if (landed && hasDashAbility)
            currentDashCharges = maxDashCharges;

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

        locomotion.SetHorizontalSpeed(0f);
        motion.BeginDash(direction, dashSpeed, dashDuration, dashEndSpeed,
            dashCooldown, locomotion.SetHorizontalSpeed);
    }

    private void FixedUpdate()
    {
        if (IsMovementDisabled || motion.IsDashing)
            return;

        locomotion.Step(
            GetLocomotionSettings(),
            horizontalInput,
            jumpPressed,
            flyHeld,
            diveHeld,
            hasFlightAbility,
            Time.fixedDeltaTime
        );

        jumpPressed = false;
    }

    private PlayerGroundProbe.Settings GetProbeSettings()
    {
        return new PlayerGroundProbe.Settings
        {
            GroundDistance = groundCheckDistance,
            GroundHeight = groundCheckHeight,
            GroundWidthMultiplier = groundCheckWidthMultiplier,
            WallDistance = wallCheckDistance,
            WallHeightMultiplier = wallCheckHeightMultiplier,
            GroundLayer = groundLayer
        };
    }

    private PlayerLocomotion.Settings GetLocomotionSettings()
    {
        return new PlayerLocomotion.Settings
        {
            MoveSpeed = moveSpeed,
            Acceleration = acceleration,
            Deceleration = deceleration,
            JumpSpeed = jumpSpeed,
            GroundTakeoffSpeed = groundTakeoffSpeed,
            FlightAcceleration = flightAcceleration,
            MaxRiseSpeed = maxRiseSpeed,
            MaxFallSpeed = maxFallSpeed,
            GlideGravityMultiplier = glideGravityMultiplier,
            GlideFallSpeedMultiplier = glideFallSpeedMultiplier,
            DiveGravityMultiplier = diveGravityMultiplier,
            DiveFallSpeedMultiplier = diveFallSpeedMultiplier
        };
    }

    private void OnDrawGizmosSelected()
    {
        PlayerGroundProbe.DrawGizmos(bodyCollider, GetProbeSettings());
    }
}
