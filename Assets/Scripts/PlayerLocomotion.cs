using UnityEngine;

public sealed class PlayerLocomotion
{
    public struct Settings
    {
        public float MoveSpeed, Acceleration, Deceleration;
        public float JumpSpeed;
        public float GroundTakeoffSpeed, FlightAcceleration, MaxRiseSpeed;
        public float MaxFallSpeed, GlideGravityMultiplier, GlideFallSpeedMultiplier;
        public float DiveGravityMultiplier, DiveFallSpeedMultiplier;
    }

    private readonly Rigidbody2D rb;
    private float horizontalSpeed;
    private float coyoteTimeCounter;
    private bool hasStartedJump;
    private bool isInFlightMode;
    private bool wasGliding;

    public bool IsGrounded { get; private set; }
    public float CurrentFlightTime { get; private set; }
    public Vector2 LastGroundedPosition { get; private set; }

    public PlayerLocomotion(Rigidbody2D rb, Vector2 initialPosition)
    {
        this.rb = rb;
        LastGroundedPosition = initialPosition;
    }

    public bool ObserveGround(bool grounded, Vector2 position, float coyoteDuration,
        float deltaTime, bool hasFlight, float maxFlightTime)
    {
        bool landed = grounded && !IsGrounded;
        IsGrounded = grounded;

        if (grounded)
        {
            LastGroundedPosition = position;
            hasStartedJump = false;
            isInFlightMode = false;
            coyoteTimeCounter = coyoteDuration;
        }
        else
        {
            coyoteTimeCounter -= deltaTime;
        }

        if (landed && hasFlight)
            CurrentFlightTime = maxFlightTime;
        return landed;
    }

    public void RefreshFlightAbility(bool unlocked, float maxFlightTime)
    {
        CurrentFlightTime = unlocked ? maxFlightTime : 0f;
        if (!unlocked)
            isInFlightMode = false;
    }

    public void ResetState()
    {
        horizontalSpeed = 0f;
        hasStartedJump = false;
        coyoteTimeCounter = 0f;
        isInFlightMode = false;
        wasGliding = false;
    }

    public void SetHorizontalSpeed(float speed)
    {
        horizontalSpeed = speed;
    }

    public void CutJump(float multiplier)
    {
        if (hasStartedJump && rb.linearVelocity.y > 0f)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x,
                rb.linearVelocity.y * multiplier);
    }

    public void Step(
        Settings settings,
        float horizontalInput,
        bool jumpPressed,
        bool flyHeld,
        bool diveHeld,
        bool hasFlight,
        float deltaTime)
    {
        ApplyHorizontal(settings, horizontalInput, deltaTime);
        ApplyJump(settings, jumpPressed, hasFlight && flyHeld);
        ApplyFlight(settings, hasFlight, flyHeld, deltaTime);
        ApplyGravityAndFallLimit(settings, hasFlight, flyHeld, diveHeld);
    }

    private void ApplyHorizontal(
        Settings settings,
        float input,
        float deltaTime)
    {
        if (isInFlightMode)
        {
            float targetSpeed = input * settings.MoveSpeed * 2f;

            float rate = Mathf.Abs(targetSpeed) > 0.01f
                ? settings.Acceleration * 2f
                : settings.Deceleration * 2f;

            horizontalSpeed = Mathf.MoveTowards(
                horizontalSpeed,
                targetSpeed,
                rate * deltaTime
            );
        }
        else
        {
            horizontalSpeed = input * settings.MoveSpeed;
        }

        rb.linearVelocity = new Vector2(
            horizontalSpeed,
            rb.linearVelocity.y
        );
    }

    private void ApplyJump(Settings settings, bool jumpPressed, bool flightTakesPriority)
    {
        if (!jumpPressed || flightTakesPriority || (!IsGrounded && coyoteTimeCounter <= 0f))
            return;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, settings.JumpSpeed);
        hasStartedJump = true;
        coyoteTimeCounter = 0f;
    }

    private void ApplyFlight(Settings settings, bool hasFlight, bool flyHeld, float deltaTime)
    {
        if (!hasFlight)
            return;

        if (IsGrounded)
        {
            if (flyHeld)
            {
                isInFlightMode = true;
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, settings.GroundTakeoffSpeed);
            }
            return;
        }

        if (flyHeld && CurrentFlightTime > 0f)
        {
            isInFlightMode = true;
            CurrentFlightTime = Mathf.Max(0f, CurrentFlightTime - deltaTime);
            float y = Mathf.Min(rb.linearVelocity.y + settings.FlightAcceleration * deltaTime,
                settings.MaxRiseSpeed);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, y);
        }
    }

    private bool IsGliding(bool hasFlight, bool flyHeld)
    {
        return hasFlight && !IsGrounded && flyHeld && rb.linearVelocity.y < 0f
            && CurrentFlightTime <= 0f;
    }

    private void ApplyGravityAndFallLimit(Settings settings, bool hasFlight, bool flyHeld,
        bool diveHeld)
    {
        bool falling = rb.linearVelocity.y < 0f;
        bool gliding = IsGliding(hasFlight, flyHeld);
        bool diving = !IsGrounded && diveHeld && !flyHeld;

        if (wasGliding && !gliding)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, settings.MaxFallSpeed);

        if (gliding)
            rb.gravityScale = 3f * settings.GlideGravityMultiplier;
        else if (diving)
            rb.gravityScale = 3f * settings.DiveGravityMultiplier;
        else if (falling)
            rb.gravityScale = 2f;
        else
            rb.gravityScale = 3f;

        wasGliding = gliding;

        float limit = settings.MaxFallSpeed;
        if (IsGliding(hasFlight, flyHeld))
            limit *= settings.GlideFallSpeedMultiplier;
        else if (diving)
            limit *= settings.DiveFallSpeedMultiplier;

        if (rb.linearVelocity.y < limit)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, limit);
    }
}
