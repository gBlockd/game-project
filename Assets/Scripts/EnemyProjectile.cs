using System;
using UnityEngine;

public class EnemyProjectile : MonoBehaviour, IEnemyProjectile
{
    [Header("Projectile Settings")]
    public float speed = 12f;
    public float lifetime = 3f;
    [Min(0)]
    public int damage = 10;

    private Vector2 moveDirection;
    private bool hasResolvedCollision;
    private ProjectileSweep sweep;
    private Func<Collider2D, bool> contactHandler;

    [Header("Collision")]
    [SerializeField]
    private LayerMask targetLayers = Physics2D.AllLayers;

    private void Awake()
    {
        sweep = new ProjectileSweep(
            GetComponent<Collider2D>(),
            targetLayers.value
        );

        contactHandler = TryContact;
    }

    public void Initialize(Vector2 direction)
    {
        moveDirection = direction.normalized;
        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void Start() => Destroy(gameObject, lifetime);

    private void Update()
    {
        if (hasResolvedCollision || Time.timeScale == 0f)
            return;

        sweep.Move(
            moveDirection * speed * Time.deltaTime,
            contactHandler
        );
    }

    private void OnTriggerEnter2D(Collider2D other) => TryContact(other);

    private bool TryContact(Collider2D other)
    {
        if (hasResolvedCollision)
            return true;
        if (!isActiveAndEnabled || other == null)
            return false;
        if ((targetLayers.value &
            (1 << other.gameObject.layer)) == 0)
        {
            return false;
        }

        PlayerHealth health = other.GetComponent<PlayerHealth>();
        if (health == null)
            return false;

        hasResolvedCollision = true;
        health.TakeDamage(damage);
        Destroy(gameObject);
        return true;
    }
}
