using System;
using UnityEngine;

public class EnemySpeedShiftProjectile : MonoBehaviour, IEnemyProjectile
{
    [Header("Projectile Settings")]
    public float initialSpeed = 18f;
    public float lifetime = 4f;
    public int damage = 10;

    [Header("Speed Shift")]
    public float decelerationRate = 20f;
    public float accelerationDelay = 0.75f;
    public float accelerationRate = 30f;
    public float maxSpeed = 24f;

    private Vector2 moveDirection;
    private float currentSpeed;
    private float elapsedTime;
    private bool hasResolvedCollision;
    private ProjectileSweep sweep;
    private Func<Collider2D, bool> contactHandler;

    private void Awake()
    {
        sweep = new ProjectileSweep(GetComponent<Collider2D>());
        contactHandler = TryContact;
    }

    public void Initialize(Vector2 direction)
    {
        moveDirection = direction.normalized;
        if (moveDirection.sqrMagnitude < 0.0001f)
            moveDirection = Vector2.right;
        currentSpeed = initialSpeed;
        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void Start()
    {
        currentSpeed = initialSpeed;
        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        if (hasResolvedCollision)
            return;

        elapsedTime += Time.deltaTime;
        if (elapsedTime < accelerationDelay)
            currentSpeed = Mathf.Max(currentSpeed - decelerationRate * Time.deltaTime, 0f);
        else
            currentSpeed = Mathf.Min(currentSpeed + accelerationRate * Time.deltaTime, maxSpeed);

        sweep.Move(moveDirection * currentSpeed * Time.deltaTime, contactHandler);
    }

    private void OnTriggerEnter2D(Collider2D other) => TryContact(other);

    private bool TryContact(Collider2D other)
    {
        if (hasResolvedCollision)
            return true;
        if (!isActiveAndEnabled || other == null)
            return false;

        PlayerHealth health = other.GetComponent<PlayerHealth>();
        if (health == null)
            return false;

        hasResolvedCollision = true;
        health.TakeDamage(damage);
        Destroy(gameObject);
        return true;
    }
}
