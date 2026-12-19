using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ExplosionDmg : MonoBehaviour
{
    [SerializeField] private Rigidbody2D rb;

    [Header("Damage")]
    [SerializeField] private float damageAmount = 10f;

    public void SetDamage(float dmg)
    {
        damageAmount = dmg;
    }

    private void OnTriggerStay2D(Collider2D coll)
    {
        TryDealDamage(coll.gameObject);
    }

    private void TryDealDamage(GameObject target)
    {
        if (!target.CompareTag("Enemy"))
        {
            return;
        } 

        HealthController health = target.GetComponent<HealthController>();
        if (health == null)
        {
            return;
        }

        // The blast stops at walls, and an Umbrella Caddie's umbrella softens it like any blessing.
        if (!AbilityUtil.CanSee(transform.position, health))
        {
            return;
        }

        float damage = damageAmount * UmbrellaCaddie.BlessingDamageFactor(health.transform.position);
        if (health.TakeDamage(damage))
        {
            AbilityUtil.ReportIfKilled(health);
        }
    }

}
