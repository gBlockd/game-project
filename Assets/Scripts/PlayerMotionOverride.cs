using System;
using System.Collections;
using UnityEngine;

public sealed class PlayerMotionOverride
{
    public enum Phase
    {
        None,
        Dash,
        DashCooldown,
        Knockback
    }

    private readonly MonoBehaviour host;
    private readonly Rigidbody2D rb;
    private readonly float normalGravityScale;

    private Coroutine routine;
    private Phase activePhase;

    private double dashReadyTime;
    private float activeDashCooldown;

    public Phase CurrentPhase =>
        activePhase != Phase.None
            ? activePhase
            : IsDashOnCooldown
                ? Phase.DashCooldown
                : Phase.None;

    public bool IsDashing =>
        activePhase == Phase.Dash;

    public bool IsKnockback =>
        activePhase == Phase.Knockback;

    public bool IsDashOnCooldown =>
        Time.timeAsDouble < dashReadyTime;

    public bool CanDash =>
        activePhase == Phase.None &&
        !IsDashOnCooldown;

    public float RemainingDashCooldown =>
        (float)Math.Max(
            0d,
            dashReadyTime - Time.timeAsDouble
        );

    public PlayerMotionOverride(
        MonoBehaviour host,
        Rigidbody2D rb)
    {
        this.host = host;
        this.rb = rb;

        normalGravityScale = rb.gravityScale;
    }

    public void BeginDash(
        Vector2 direction,
        float speed,
        float duration,
        float endSpeed,
        float cooldown,
        Action<float> onDashEnded)
    {
        if (!CanDash)
            return;

        activeDashCooldown = Mathf.Max(0f, cooldown);

        activePhase = Phase.Dash;

        rb.gravityScale = 0f;
        rb.linearVelocity = direction * speed;

        routine = host.StartCoroutine(
            DashRoutine(
                direction,
                duration,
                endSpeed,
                onDashEnded
            )
        );
    }

    private IEnumerator DashRoutine(
        Vector2 direction,
        float duration,
        float endSpeed,
        Action<float> onDashEnded)
    {
        yield return new WaitForSeconds(duration);

        rb.gravityScale = normalGravityScale;
        rb.linearVelocity = direction * endSpeed;

        StartDashCooldown();

        activePhase = Phase.None;
        routine = null;

        onDashEnded?.Invoke(rb.linearVelocity.x);
    }

    private void StartDashCooldown()
    {
        dashReadyTime =
            Time.timeAsDouble + activeDashCooldown;
    }

    public void BeginKnockback(
        Vector2 initialVelocity,
        float duration,
        float decay,
        Action onKnockbackEnded)
    {
        Cancel();

        activePhase = Phase.Knockback;
        rb.gravityScale = 0f;

        Coroutine started = host.StartCoroutine(
            KnockbackRoutine(
                initialVelocity,
                Mathf.Max(0f, duration),
                Mathf.Max(0f, decay),
                onKnockbackEnded
            )
        );

        if (activePhase == Phase.Knockback)
            routine = started;
    }

    private IEnumerator KnockbackRoutine(
        Vector2 initialVelocity,
        float duration,
        float decay,
        Action onKnockbackEnded)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float progress =
                Mathf.Clamp01(elapsed / duration);

            float multiplier =
                Mathf.Exp(-decay * progress);

            rb.linearVelocity =
                initialVelocity * multiplier;

            elapsed += Time.fixedDeltaTime;

            yield return new WaitForFixedUpdate();
        }

        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = normalGravityScale;

        activePhase = Phase.None;
        routine = null;

        onKnockbackEnded?.Invoke();
    }

    public void Cancel()
    {
        if (IsDashing)
            StartDashCooldown();

        if (routine != null)
        {
            host.StopCoroutine(routine);
            routine = null;
        }

        activePhase = Phase.None;

        if (rb != null)
        {
            rb.gravityScale = normalGravityScale;
            rb.linearVelocity = Vector2.zero;
        }
    }
}