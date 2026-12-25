using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [Header("Health")]
    public int maxHealth = 50;

    [Header("Persistence")]
    public string enemyId;

    private int currentHealth;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public bool IsInvulnerable { get; private set; }
    public bool IsDead { get; private set; }
    
    public bool CanTakeDamage =>
        !IsInvulnerable && !IsDead;
    
    public event System.Action<EnemyHealth> Died;

    private EnemyDamageFlash damageFlash;

    private void Awake()
    {
        currentHealth = maxHealth;
        damageFlash = GetComponent<EnemyDamageFlash>();
    }

    private void Start()
    {
        if (GameStateManager.Instance != null &&
            GameStateManager.Instance.IsEnemyKilled(enemyId))
        {
            IsDead = true;
            Destroy(gameObject);
        }
    }

    public bool TryTakeDamage(int amount)
    {
        if (!CanTakeDamage || amount <= 0)
            return false;
    
        currentHealth = Mathf.Max(currentHealth - amount, 0);
    
        if (damageFlash != null)
        {
            damageFlash.Flash();
        }
    
        if (currentHealth <= 0)
        {
            Die();
        }
    
        return true;
    }

    public void Heal(int amount)
    {
        if (IsDead ||
            amount <= 0 ||
            currentHealth >= maxHealth)
        {
            return;
        }

        currentHealth = (int)System.Math.Min(
            (long)currentHealth + amount,
            maxHealth
        );
    }

    public void SetInvulnerable(bool invulnerable)
    {
        IsInvulnerable = invulnerable;
    }

    private void Die()
    {
        if (IsDead)
            return;
    
        IsDead = true;
    
        if (GameStateManager.Instance != null)
        {
            GameStateManager.Instance.RegisterKilledEnemy(
                enemyId
            );
        }
    
        Died?.Invoke(this);
    
        Destroy(gameObject);
    }
}
