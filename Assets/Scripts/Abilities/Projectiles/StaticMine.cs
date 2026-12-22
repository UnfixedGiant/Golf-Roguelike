using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Static Mines: an orb that sticks to the floor. It goes off when an enemy comes near, and sets off the
/// mines around it a moment later, with a bolt that hurts whatever is between them.
/// </summary>
public class StaticMine : BlessingProjectile
{
    private const float ArmSeconds = 0.4f;
    private const float ChainDelay = 0.12f;
    private const float BoltHalfWidth = 0.15f;

    private static readonly List<StaticMine> Live = new List<StaticMine>();

    public float TriggerRadius;
    public float BlastRadius;
    public float BlastDamage;
    public float ChainRange;
    public Sprite[] BlastFrames;

    private int hole;
    private float firesAt = Mathf.Infinity; // set off by another mine
    private readonly List<HealthController> targets = new List<HealthController>();

    public static int Count => Live.Count;

    private void OnEnable()
    {
        hole = RunState.CurrentHole;
        Live.Add(this);
    }

    private void OnDisable() => Live.Remove(this);

    protected override void Move(float dt)
    {
        if (RunState.CurrentHole != hole)
        {
            Despawn();
        }
        else if (age >= firesAt || (age >= ArmSeconds && AbilityUtil.NearestEnemy(transform.position, TriggerRadius, null, true) != null))
        {
            GoOff();
        }
    }

    private void GoOff()
    {
        Live.Remove(this); // so the mines it sets off don't set it off again
        Vector2 at = transform.position;
        foreach (StaticMine other in Live)
        {
            if (float.IsInfinity(other.firesAt) && (other.Position - at).sqrMagnitude <= ChainRange * ChainRange
                && AbilityUtil.HasLineOfSight(at, other.Position))
            {
                other.firesAt = other.age + ChainDelay;
                LightningArc.Spawn(at, other.Position);
                targets.AddRange(AbilityUtil.EnemiesOnLine(at, other.Position, BoltHalfWidth, at));
            }
        }

        AbilityUtil.SpawnSized(BlastFrames, at, BlastRadius * 2f, 18f);
        targets.AddRange(AbilityUtil.EnemiesInRadius(at, BlastRadius, null, true));
        foreach (HealthController target in new HashSet<HealthController>(targets))
        {
            AbilityUtil.Damage(target, BlastDamage, source: Source);
        }

        GameFeel.Shake(0.1f);
        Despawn();
    }
}
