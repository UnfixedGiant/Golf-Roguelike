using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ExplosionDmg : MonoBehaviour
{
    [SerializeField] private Rigidbody2D rb;

    [Header("Damage")]
    [SerializeField] private float damageAmount = 10f;

    // Fire Explosion: set while its wall-hit hook runs, so the blast's damage is credited to it.
    private AbilityDefinition source;

    public void SetDamage(float dmg)
    {
        SetDamage(dmg, AbilityUtil.Source);
    }

    /// <summary>Set the damage and the blessing credited with it (for blasts set off later, outside a hook).</summary>
    public void SetDamage(float dmg, AbilityDefinition credit)
    {
        damageAmount = dmg;
        source = credit;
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

        float damage = damageAmount * RunState.BlessingDamageMultiplier(source)
                       * UmbrellaCaddie.BlessingDamageFactor(health.transform.position);
        bool crit = source != null && RelicEffects.RollCrit();
        if (crit)
        {
            damage *= Relics.CritMultiplier;
        }

        float before = health.CurrentHealth;
        if (health.TakeDamage(damage))
        {
            if (source != null)
            {
                AbilityUtil.RecordDamage(source, health, before);
            }

            if (crit)
            {
                RelicEffects.CritLanded(health, before, source);
            }

            AbilityUtil.ReportIfKilled(health);
        }
    }

}
