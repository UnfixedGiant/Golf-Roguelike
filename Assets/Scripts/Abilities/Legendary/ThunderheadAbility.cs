using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Legendary Lightning: every few hits from Lightning blessings, a bolt strikes every enemy in sight.</summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Legendaries/Thunderhead", fileName = "Thunderhead")]
public class ThunderheadAbility : LegendaryAbility
{
    private const float BoltHeight = 6f;

    [Header("Thunderhead")]
    [SerializeField] private int hitsNeeded = 20;
    [SerializeField] private float damage = 40f;
    [SerializeField] private Sprite[] impactFrames;

    /// <summary>The hits gathered so far, kept on the ball.</summary>
    private class Storm : MonoBehaviour
    {
        public int Hits;
    }

    public override void OnBlessingHit(BallAbilities owner, int level, HealthController enemy, AbilityDefinition source)
    {
        if (source.Element != BlessingElement.Lightning || source == this)
        {
            return;
        }

        Storm storm = owner.GetOrAdd<Storm>();
        if (++storm.Hits >= hitsNeeded)
        {
            storm.Hits = 0;
            owner.StartCoroutine(Strike(owner));
        }
    }

    /// <summary>A frame later: the hit that set it off may be in the middle of a list of enemies.</summary>
    private IEnumerator Strike(BallAbilities owner)
    {
        yield return null;
        GameFeel.Shake(0.3f);
        foreach (HealthController enemy in new List<HealthController>(AbilityUtil.EnemiesInRadius(owner.Body.position, Sight, null, true)))
        {
            if (enemy != null)
            {
                Vector2 at = enemy.transform.position;
                LightningArc.Spawn(at + Vector2.up * BoltHeight, at, 0.25f);
                AbilityUtil.Damage(enemy, damage, impactFrames, source: this);
            }
        }
    }
}
