using System;
using UnityEngine;

public class Projectile : MonoBehaviour
{
    [Header("Projectile Settings")]
    public float speed = 18f;
    public float lifetime = 3f;
    [Min(0)]
    public int damage = 10;
    public float markDuration = 2f;

    private Vector2 moveDirection;
    private PlayerCombat ownerCombat;
    private bool hasResolvedCollision;
    private ProjectileSweep sweep;
    private Func<Collider2D, bool> contactHandler;

    private void Awake()
    {
        sweep = new ProjectileSweep(GetComponent<Collider2D>());
        contactHandler = TryContact;
    }

    public void Initialize(Vector2 direction, PlayerCombat combat)
    {
        moveDirection = direction.normalized;
        ownerCombat = combat;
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

        if (other.CompareTag("Ground"))
        {
            hasResolvedCollision = true;
            Destroy(gameObject);
            return true;
        }

        EnemyHealth enemy = other.GetComponent<EnemyHealth>();

        if (enemy == null || enemy.IsDead)
            return false;

        hasResolvedCollision = true;
        if (ownerCombat != null)
        {
            ownerCombat.TryResolveHit(enemy, PlayerHitKind.Projectile,
                damage, markDuration: markDuration);
        }
        Destroy(gameObject);
        return true;
    }
}
