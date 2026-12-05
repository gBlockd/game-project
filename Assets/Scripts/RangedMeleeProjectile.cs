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
        currentSpeed = initialSpeed;
        deceleration = decelerationRate;
        lifetime = projectileLifetime;
        elapsed = 0f;
        if (attackHitbox == null)
            attackHitbox = GetComponent<AttackHitbox>();
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        sweep.Move(moveDirection * currentSpeed * Time.deltaTime, contactHandler);
        currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, deceleration * Time.deltaTime);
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
