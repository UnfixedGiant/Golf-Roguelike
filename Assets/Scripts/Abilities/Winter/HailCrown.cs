using UnityEngine;

/// <summary>
/// Hailshot's crown of ice shards, added to the ball by IceShardsAbility (see OrbitRing). They only
/// hover: a shot fires the ones that are ready, and they grow back one at a time.
/// </summary>
public class HailCrown : OrbitRing
{
    protected override string RingName => "Hailshot";

    public void Configure(Sprite[] shardFrames, int count, float radius, float degreesPerSecond, float regrowSeconds)
    {
        RegrowSeconds = regrowSeconds;
        Configure(shardFrames, null, count, 0f, radius, degreesPerSecond, 0f);
    }

    /// <summary>Take every shard that's ready. Returns how many there were.</summary>
    public int Fire() => Spend(Count);

    protected override void LateUpdate()
    {
        base.LateUpdate();
        foreach (Transform shard in Root) // points outwards
        {
            Vector2 way = shard.position - transform.position;
            shard.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
        }
    }
}
