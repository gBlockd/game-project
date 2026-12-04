
using UnityEngine;

public class Projectile : MonoBehaviour
{
    [Header("Projectile Settings")]
    public float speed = 18f;
    public float lifetime = 3f;
    public int damage = 10;
    public float markDuration = 2f;

    private Vector2 moveDirection;
    private PlayerCombat ownerCombat;

    private bool hasResolvedCollision;

    public void Initialize(
        Vector2 direction,
        PlayerCombat combat)
    {
        moveDirection = direction.normalized;
        ownerCombat = combat;

        float angle = Mathf.Atan2(
            moveDirection.y,
            moveDirection.x
        ) * Mathf.Rad2Deg;

        transform.rotation = Quaternion.Euler(
            0f,
            0f,
            angle
        );
    }

    private void Start()
    {
        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        if (hasResolvedCollision)
            return;

        transform.position +=
            (Vector3)(moveDirection * speed * Time.deltaTime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasResolvedCollision)
            return;

        if (other.CompareTag("Ground"))
        {
            hasResolvedCollision = true;
            Destroy(gameObject);
            return;
        }

        EnemyHealth enemy = other.GetComponent<EnemyHealth>();

        if (enemy == null)
            return;

        hasResolvedCollision = true;

        if (ownerCombat != null)
        {
            ownerCombat.TryResolveHit(
                enemy,
                PlayerHitKind.Projectile,
                damage,
                markDuration: markDuration
            );
        }

        Destroy(gameObject);
    }
}