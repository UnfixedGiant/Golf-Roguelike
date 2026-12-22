using UnityEngine;

public class EnemyDamage : MonoBehaviour
{
    [SerializeField] private float damageAmount = 25f;

    /// <summary>It just hurt the ball.</summary>
    public event System.Action Dealt;

    private HealthController ownHealth;

    private void Awake()
    {
        ownHealth = GetComponentInParent<HealthController>();
    }

    private void OnTriggerStay2D(Collider2D coll)
    {
        TryDealDamage(coll.gameObject);
    }

    private void TryDealDamage(GameObject target)
    {
        if (!target.CompareTag("Player"))
        {
            return;
        }

        // A dead enemy can't hurt anyone (its death and this trigger can share a physics step).
        if (ownHealth != null && ownHealth.IsDead)
        {
            return;
        }

        // A frozen enemy (Ice Nova) can't hurt anyone.
        if (EnemyStatus.IsFrozenNow(ownHealth))
        {
            return;
        }

        // The ball wins the collision only while it's fast enough to bowl through, or its hit kills
        // this enemy (both triggers fire in the same physics step, in no set order).
        PlayerDamage attacker = target.GetComponentInChildren<PlayerDamage>();
        if (attacker != null && attacker.Overpowers(ownHealth))
        {
            return;
        }

        HealthController health = target.GetComponent<HealthController>();
        if (health == null)
        {
            return;
        }

        if (health.TakeDamage(damageAmount))
        {
            EliteEnemy.Leech(ownHealth, damageAmount); // a Leech elite heals off its hits
            Dealt?.Invoke();
        }
    }
}
