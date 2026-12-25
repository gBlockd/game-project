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
    public LayerMask groundLayer;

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
    private bool jumpReleasePending;
    private bool hasFlightAbility;
    private bool hasGlideAbility;
    private bool hasDiveAbility;
    private bool hasDashAbility;
    private bool hasEnergyDashAbility;
    private bool dashUsedEnergy;
    private int currentDashCharges;
    private int facingDirection = 1;

    public float CurrentFlightTime =>
    hasFlightAbility && locomotion != null
        ? locomotion.CurrentFlightTime
        : 0f;
    public int CurrentDashCharges =>
        hasDashAbility
            ? Mathf.Clamp(currentDashCharges, 0, maxDashCharges)
            : 0;
    public float MaxFlightTime => maxFlightTime;
    public int MaxDashCharges => maxDashCharges;
    public bool HasFlightAbility => hasFlightAbility;
    public bool HasDashAbility => hasDashAbility;
    public int FacingDirection => facingDirection;
    public bool IsMovementDisabled => motion != null && motion.IsKnockback;

    private bool InputLocked => controlLock != null && controlLock.IsInputLocked;

    private void Awake()
    {
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        mainCamera = Camera.main;
        playerEnergy = GetComponent<PlayerEnergy>();
        playerInput = GetComponent<PlayerInput>();
        controlLock = GetComponent<PlayerControlLock>();
        motion = new PlayerMotionOverride(this, rb);
        locomotion = new PlayerLocomotion(
            rb,
            maxFlightTime
        );

        currentDashCharges = Mathf.Max(0, maxDashCharges);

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
        dashUsedEnergy = false;

        ResetLocomotionState();
    }


    private void ApplyCapabilityState(PlayerCapability available)
    {
        bool flightAvailable =
            (available & PlayerCapability.Flight) != 0;

        bool dashAvailable =
            (available & PlayerCapability.Dash) != 0;

        bool glideAvailable =
            flightAvailable &&
            (available & PlayerCapability.Glide) != 0;

        bool diveAvailable =
            (available & PlayerCapability.Dive) != 0;

        PlayerCapability energyDashRequirements =
            PlayerCapability.Dash |
            PlayerCapability.Energy |
            PlayerCapability.EnergyDash;

        bool energyDashAvailable =
            (available & energyDashRequirements) ==
            energyDashRequirements;

        hasFlightAbility = flightAvailable;
        hasGlideAbility = glideAvailable;
        hasDiveAbility = diveAvailable;
        hasDashAbility = dashAvailable;
        hasEnergyDashAbility = energyDashAvailable;

        if (!hasFlightAbility)
        {
            flyHeld = false;
            locomotion?.StopFlight();
        }

        if (!hasDiveAbility)
            diveHeld = false;

        if (!hasDashAbility)
            dashPressed = false;

        if (motion != null && motion.IsDashing)
        {
            bool mustCancel =
                !hasDashAbility ||
                (dashUsedEnergy && !hasEnergyDashAbility);

            if (mustCancel)
            {
                motion.Cancel();
                locomotion?.SetHorizontalSpeed(0f);
                dashUsedEnergy = false;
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
        jumpReleasePending = false;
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
            jumpReleasePending = false;
        }
        else if (context.canceled)
        {
            HandleJumpRelease();
        }
    }

    private void HandleJumpRelease()
    {
        if (jumpPressed)
        {
            jumpReleasePending = true;
            return;
        }

        if (motion != null && !motion.IsDashing)
        {
            locomotion.CutJump(jumpCutMultiplier);
        }
    }

    public void OnFly(InputAction.CallbackContext context)
    {
        flyHeld = !InputLocked && !IsMovementDisabled && hasFlightAbility
            && context.ReadValueAsButton();
    }

    public void OnDive(InputAction.CallbackContext context)
    {
        diveHeld =
            !InputLocked &&
            !IsMovementDisabled &&
            hasDiveAbility &&
            context.ReadValueAsButton();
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

        motion.BeginKnockback(
            knockbackVelocity,
            damageKnockbackMoveDuration,
            damageKnockbackDecay,
            RefreshHeldMovementInput
        );
    }
    internal void CaptureRoomResources(
        out float flightTime,
        out int dashCharges)
    {
        flightTime = locomotion.CurrentFlightTime;
        dashCharges = currentDashCharges;
    }

    internal void RestoreRoomResources(
        float flightTime,
        int dashCharges)
    {
        locomotion.RestoreFlightTime(
            flightTime,
            maxFlightTime
        );

        currentDashCharges = Mathf.Clamp(
            dashCharges,
            0,
            Mathf.Max(0, maxDashCharges)
        );
    }

    private void RefreshHeldMovementInput()
    {
        if (InputLocked ||
            IsMovementDisabled ||
            playerInput == null ||
            !playerInput.isActiveAndEnabled ||
            playerInput.actions == null)
        {
            return;
        }

        InputAction horizontal =
            playerInput.actions.FindAction(
                "Gameplay/MoveHorizontal",
                false
            );

        InputAction fly =
            playerInput.actions.FindAction(
                "Gameplay/Fly",
                false
            );

        InputAction dive =
            playerInput.actions.FindAction(
                "Gameplay/Dive",
                false
            );

        if (horizontal != null && horizontal.enabled)
        {
            SetHorizontalInput(
                horizontal.ReadValue<float>()
            );
        }

        flyHeld =
            hasFlightAbility &&
            fly != null &&
            fly.enabled &&
            fly.IsPressed();

        diveHeld =
            hasDiveAbility &&
            dive != null &&
            dive.enabled &&
            dive.IsPressed();
    }


    private void TryBeginDash()
    {
        if (!hasDashAbility ||
            !motion.CanDash ||
            InputLocked)
        {
            return;
        }

        if (mainCamera == null)
            mainCamera = Camera.main;

        if (mainCamera == null || Mouse.current == null)
            return;

        Vector3 mouseScreenPosition =
            Mouse.current.position.ReadValue();

        Vector3 mouseWorldPosition =
            mainCamera.ScreenToWorldPoint(mouseScreenPosition);

        mouseWorldPosition.z = 0f;

        Vector2 direction =
            (mouseWorldPosition - transform.position).normalized;

        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector2.right;

        if (CurrentDashCharges > 0)
        {
            currentDashCharges = CurrentDashCharges - 1;
            dashUsedEnergy = false;
        }
        else
        {
            if (!hasEnergyDashAbility ||
                playerEnergy == null ||
                !playerEnergy.TryConsumeCharge())
            {
                return;
            }

            dashUsedEnergy = true;
        }

        locomotion.CancelJumpCut();
        locomotion.SetHorizontalSpeed(0f);

        motion.BeginDash(
                    direction,
            dashSpeed,
            dashDuration,
            dashEndSpeed,
            dashCooldown,
            OnDashEnded
        );
    }

    private void OnDashEnded(float horizontalSpeed)
    {
        dashUsedEnergy = false;
        locomotion.SetHorizontalSpeed(horizontalSpeed);
    }



    private void FixedUpdate()
    {
        if (controlLock != null && controlLock.IsFrozen)
            return;

        bool grounded = PlayerGroundProbe.IsGrounded(
            bodyCollider,
            groundLayer
        );

        bool landed = locomotion.ObserveGround(
            grounded,
            coyoteTimeDuration,
            Time.fixedDeltaTime,
            maxFlightTime
        );

        if (landed)
        {
            currentDashCharges =
                Mathf.Max(0, maxDashCharges);
        }

        if (IsMovementDisabled || InputLocked)
        {
            jumpPressed = false;
            jumpReleasePending = false;
            dashPressed = false;
            return;
        }

        if (dashPressed)
        {
            dashPressed = false;
            TryBeginDash();
        }

        if (motion.IsDashing)
            return;

        PlayerLocomotion.Settings settings =
            GetLocomotionSettings();

        if (jumpPressed && jumpReleasePending)
        {
            settings.JumpSpeed *= jumpCutMultiplier;
        }

        locomotion.Step(
            settings,
            horizontalInput,
            jumpPressed,
            flyHeld,
            diveHeld && hasDiveAbility,
            hasFlightAbility,
            hasGlideAbility,
            Time.fixedDeltaTime
        );

        if (jumpPressed && jumpReleasePending)
        {
            locomotion.CancelJumpCut();
        }

        jumpPressed = false;
        jumpReleasePending = false;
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
}
