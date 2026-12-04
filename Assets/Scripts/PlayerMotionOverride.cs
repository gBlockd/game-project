using System;
using System.Collections;
using UnityEngine;

public sealed class PlayerMotionOverride
{
    public enum Phase { None, Dash, DashCooldown, Knockback }

    private readonly MonoBehaviour host;
    private readonly Rigidbody2D rb;
    private readonly float normalGravityScale;
    private Coroutine routine;

    public Phase CurrentPhase { get; private set; }
    public bool IsDashing => CurrentPhase == Phase.Dash;
    public bool IsKnockback => CurrentPhase == Phase.Knockback;
    public bool CanDash => CurrentPhase == Phase.None;

    public PlayerMotionOverride(MonoBehaviour host, Rigidbody2D rb)
    {
        this.host = host;
        this.rb = rb;
        normalGravityScale = rb.gravityScale;
    }

    public void BeginDash(Vector2 direction, float speed, float duration,
        float endSpeed, float cooldown, Action<float> onDashEnded)
    {
        if (!CanDash)
            return;

        CurrentPhase = Phase.Dash;
        rb.gravityScale = 0f;
        rb.linearVelocity = direction * speed;
        routine = host.StartCoroutine(DashRoutine(direction, duration,
            endSpeed, cooldown, onDashEnded));
    }

    public void InterruptDash(float cooldown)
    {
        if (!IsDashing)
            return;

        Cancel();

        CurrentPhase = Phase.DashCooldown;

        routine = host.StartCoroutine(
            DashCooldownRoutine(cooldown)
        );
    }


    private IEnumerator DashRoutine(
        Vector2 direction,
        float duration,
        float endSpeed,
        float cooldown,
        Action<float> onDashEnded)
    {
        yield return new WaitForSeconds(duration);

        rb.gravityScale = normalGravityScale;
        rb.linearVelocity = direction * endSpeed;

        CurrentPhase = Phase.DashCooldown;

        onDashEnded?.Invoke(rb.linearVelocity.x);

        yield return DashCooldownRoutine(cooldown);
    }

    private IEnumerator DashCooldownRoutine(float cooldown)
    {
        yield return new WaitForSeconds(
            Mathf.Max(0f, cooldown)
        );

        CurrentPhase = Phase.None;
        routine = null;
    }


    public void BeginKnockback(Vector2 initialVelocity, float duration,
        float decay, Action onKnockbackEnded)
    {
        Cancel();
        CurrentPhase = Phase.Knockback;
        rb.gravityScale = 0f;

        Coroutine started = host.StartCoroutine(KnockbackRoutine(
            initialVelocity, Mathf.Max(0f, duration), Mathf.Max(0f, decay),
            onKnockbackEnded));

        if (CurrentPhase == Phase.Knockback)
            routine = started;
    }

    private IEnumerator KnockbackRoutine(Vector2 initialVelocity,
        float duration, float decay, Action onKnockbackEnded)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float progress = Mathf.Clamp01(elapsed / duration);
            float multiplier = Mathf.Exp(-decay * progress);
            rb.linearVelocity = initialVelocity * multiplier;
            elapsed += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }

        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = normalGravityScale;
        CurrentPhase = Phase.None;
        routine = null;
        onKnockbackEnded?.Invoke();
    }

    public void Cancel()
    {
        if (routine != null)
        {
            host.StopCoroutine(routine);
            routine = null;
        }

        CurrentPhase = Phase.None;
        if (rb != null)
        {
            rb.gravityScale = normalGravityScale;
            rb.linearVelocity = Vector2.zero;
        }
    }
}
