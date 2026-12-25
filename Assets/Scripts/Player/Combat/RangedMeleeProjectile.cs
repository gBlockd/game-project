using System;
using UnityEngine;

public class RangedMeleeProjectile : MonoBehaviour
{
    private Vector2 moveDirection;
    private float currentSpeed;
    private float deceleration;
    private float lifetime;
    private float elapsed;
    private AttackHitbox attackHitbox;
    private ProjectileSweep sweep;
    private Func<Collider2D, bool> contactHandler;

    private void Awake()
    {
        attackHitbox = GetComponent<AttackHitbox>();
        sweep = new ProjectileSweep(GetComponent<Collider2D>());
        contactHandler = ReportContact;
    }

    public void Initialize(Vector2 direction, float initialSpeed,
        float decelerationRate, float projectileLifetime)
    {
        moveDirection = direction.normalized;
        if (moveDirection.sqrMagnitude < 0.0001f)
            moveDirection = Vector2.right;
        currentSpeed = Mathf.Max(0f, initialSpeed);
        deceleration = Mathf.Max(0f, decelerationRate);
        lifetime = Mathf.Max(0f, projectileLifetime);
        elapsed = 0f;
        if (attackHitbox == null)
            attackHitbox = GetComponent<AttackHitbox>();
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
            return;

        Advance(Time.deltaTime);
    }

    private void Advance(float deltaTime)
    {
        float remainingLifetime =
            Mathf.Max(0f, lifetime - elapsed);

        float step = Mathf.Min(
            Mathf.Max(0f, deltaTime),
            remainingLifetime
        );

        float movementTime = step;

        if (deceleration > 0f)
        {
            movementTime = Mathf.Min(
                step,
                currentSpeed / deceleration
            );
        }

        float distance =
            currentSpeed * movementTime -
            0.5f * deceleration *
            movementTime * movementTime;

        sweep.Move(
            moveDirection * distance,
            contactHandler
        );

        currentSpeed = Mathf.Max(
            0f,
            currentSpeed - deceleration * movementTime
        );

        elapsed += step;

        if (elapsed >= lifetime)
            Destroy(gameObject);
    }

    private bool ReportContact(Collider2D other)
    {
        if (attackHitbox != null)
            attackHitbox.ReportSweptContact(other);
        // Ranged melee pierces: the hitbox already deduplicates targets.
        return false;
    }
}
