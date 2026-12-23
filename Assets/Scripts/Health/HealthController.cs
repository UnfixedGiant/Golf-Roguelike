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

    private float damageTaken = 1f;

    /// <summary>
    /// Scales damage taken (Thick Skin favor). 1 = normal. Reads with the mark included, so whoever sets it
    /// (the Magpie, as it changes state) can't wipe a mark.
    /// </summary>
    public float DamageTakenMultiplier { get => damageTaken * MarkMultiplier * ColdMultiplier; set => damageTaken = value; }

    /// <summary>Extra damage taken while Marked (EnemyStatus.Mark sets it). 1 = normal.</summary>
    public float MarkMultiplier { get; set; } = 1f;

    /// <summary>Extra damage taken while cold, with Absolute Zero (EnemyStatus sets it). 1 = normal.</summary>
    public float ColdMultiplier { get; set; } = 1f;

    /// <summary>Hits come off this before HP (Grace: GraceShield fills and drains it).</summary>
    public float Shield { get; set; }

    /// <summary>Healing came in: the HP it restored, and the part wasted because HP was full.</summary>
    public event System.Action<float, float> Healed;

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
    /// HoleManager for the Mulligan upgrade and the Provisional Ball relic.
    /// </summary>
    public System.Func<float> ReviveHealth;

    public bool IsDead { get; private set; }
    public UnityEvent OnDeath;
    public UnityEvent OnDamaged;


    /// <summary>
    /// True while blessing damage is being applied (see TakeDamage's fromBlessing). InvinController
    /// reads it so a blessing hit doesn't start invincibility frames.
    /// </summary>
    public bool TakingBlessingDamage { get; private set; }

    // Returns true when the damage was actually applied, so callers can play hit feedback.
    public bool TakeDamage(float damageAmount)
    {
        return TakeDamage(damageAmount, false);
    }

    /// <summary>
    /// Damage from a blessing (<paramref name="fromBlessing"/>) ignores invincibility frames and
    /// doesn't start new ones. Every blessing limits how often it hits the same enemy itself, so
    /// without this, blessings would cancel each other's damage, and a blessing hit would make
    /// the enemy immune to the ball's own hit for a moment.
    /// </summary>
    public bool TakeDamage(float damageAmount, bool fromBlessing)
    {
        if (IsDead || (IsInvincible && !fromBlessing) || damageAmount <= 0f)
        {
            return false;
        }

        TakingBlessingDamage = fromBlessing;
        try
        {
            return ApplyDamage(damageAmount);
        }
        finally
        {
            TakingBlessingDamage = false;
        }
    }

    private bool ApplyDamage(float damageAmount)
    {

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

    /// <summary>Set the cap (a Splitter elite's half-HP copies). <paramref name="fill"/> also sets the current HP to it.</summary>
    public void SetMaximumHealth(float amount, bool fill)
    {
        maximumHealth = Mathf.Max(1f, amount);
        currentHealth = fill ? maximumHealth : Mathf.Min(currentHealth, maximumHealth);
    }

    // Returns how much health was actually restored (0 when dead or already full).
    public float AddHealth(float amountToAdd)
    {
        if (IsDead || amountToAdd <= 0f)
        {
            return 0f;
        }

        float healed = Mathf.Clamp(maximumHealth - currentHealth, 0f, amountToAdd);
        currentHealth += healed;
        Healed?.Invoke(healed, amountToAdd - healed);
        return healed;
    }
}
