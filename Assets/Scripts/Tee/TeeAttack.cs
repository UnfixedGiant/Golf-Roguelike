using UnityEngine;

public class EnemyDamage : MonoBehaviour
{
    [SerializeField] private float damageAmount = 10f;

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

        // The ball wins the collision while it's moving fast enough to deal damage itself.
        PlayerDamage attacker = target.GetComponentInChildren<PlayerDamage>();
        if (attacker != null && attacker.IsDangerous)
        {
            return;
        }

        HealthController health = target.GetComponent<HealthController>();
        if (health == null)
        {
            return;
        }

        health.TakeDamage(damageAmount);
    }
}
