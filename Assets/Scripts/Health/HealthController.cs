using UnityEngine;
using UnityEngine.Events;

public class HealthController : MonoBehaviour
{
    [SerializeField] private float currentHealth;
    [SerializeField] private float maximumHealth;


    public float RemainingHealthPercentage
    {
        get
        {
            return currentHealth / maximumHealth;
        }
    }

    public float CurrentHealth => currentHealth;
    public float MaximumHealth => maximumHealth;

    public bool IsInvincible { get; set; }
    public bool IsDead { get; private set; }
    public UnityEvent OnDeath;
    public UnityEvent OnDamaged;


    // Returns true when the damage was actually applied, so callers can play hit feedback.
    public bool TakeDamage(float damageAmount)
    {
        if (IsDead || IsInvincible || damageAmount <= 0f)
        {
            return false;
        }

        currentHealth -= damageAmount;

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            IsDead = true;
            OnDeath.Invoke();
        }
        else
        {
            OnDamaged.Invoke();
        }

        return true;
    }

    // Returns how much health was actually restored (0 when dead or already full).
    public float AddHealth(float amountToAdd)
    {
        if (IsDead || amountToAdd <= 0f || currentHealth >= maximumHealth)
        {
            return 0f;
        }

        float before = currentHealth;
        currentHealth = Mathf.Min(currentHealth + amountToAdd, maximumHealth);
        return currentHealth - before;
    }
}
