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

    /// <summary>Scales damage taken (Thick Skin favor). 1 = normal.</summary>
    public float DamageTakenMultiplier { get; set; } = 1f;

    /// <summary>Scales damage taken by the course's difficulty band (enemies hit harder on later holes). 1 = normal.</summary>
    public float DifficultyMultiplier { get; set; } = 1f;

    /// <summary>
    /// Run in order on every hit that gets past invincibility; each returns the damage left.
    /// Returning 0 blocks the hit entirely (Halo Ward).
    /// </summary>
    public readonly System.Collections.Generic.List<System.Func<float, float>> DamageFilters =
        new System.Collections.Generic.List<System.Func<float, float>>();
    /// <summary>
    /// Asked when a hit would be lethal: return the HP to survive with, or 0 to die. Set by
    /// HoleManager for the Mulligan upgrade.
    /// </summary>
    public System.Func<float> ReviveHealth;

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

        damageAmount *= DamageTakenMultiplier * DifficultyMultiplier;
        for (int i = 0; i < DamageFilters.Count && damageAmount > 0f; i++)
        {
            damageAmount = DamageFilters[i](damageAmount);
        }

        if (damageAmount <= 0f)
        {
            return false;
        }

        currentHealth -= damageAmount;

        if (currentHealth <= 0)
        {
            // A second chance (the Mulligan upgrade): survive with the HP it hands back.
            float revive = ReviveHealth != null ? ReviveHealth() : 0f;
            if (revive > 0f)
            {
                currentHealth = Mathf.Min(revive, maximumHealth);
                OnDamaged.Invoke(); // hit feedback and invincibility frames as for any hit
                return true;
            }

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

    // Favor upgrade: raise the cap and heal by the same amount.
    public void IncreaseMaximumHealth(float amount)
    {
        if (amount <= 0f)
        {
            return;
        }

        maximumHealth += amount;
        if (!IsDead)
        {
            currentHealth = Mathf.Min(currentHealth + amount, maximumHealth);
        }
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
