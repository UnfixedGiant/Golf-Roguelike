using UnityEngine;

/// <summary>
/// A springy bounce mushroom (Forest): a bumper that kicks harder (x1.35) and puffs spores each
/// time the ball bounces off it. Spores daze enemies close by for a second: they stop moving and
/// their wind-ups pause (EnemyStatus.Daze). Bosses shrug it off.
/// </summary>
[RequireComponent(typeof(Bumper))]
public class Mushroom : MonoBehaviour
{
    public const float Boost = 1.35f;
    public const float MaxKick = 17f;
    public const float SporeRadius = 1.2f;
    public const float DazeSeconds = 1f;

    private Sprite[] sporeFrames;

    public static Mushroom Create(Transform parent, Vector2 position, Sprite[] frames, Sprite[] spores)
    {
        Bumper bumper = Bumper.Create(parent, position, frames);
        bumper.gameObject.name = "Mushroom";
        bumper.Configure(Boost, MaxKick);
        Mushroom mushroom = bumper.gameObject.AddComponent<Mushroom>();
        mushroom.sporeFrames = spores;
        bumper.Kicked += mushroom.Puff;
        return mushroom;
    }

    private void Puff()
    {
        Vector2 at = transform.position;
        if (sporeFrames != null && sporeFrames.Length > 0)
        {
            AbilityUtil.SpawnSized(sporeFrames, at, SporeRadius * 2f, 14f);
        }

        foreach (HealthController enemy in AbilityUtil.EnemiesInRadius(at, SporeRadius))
        {
            if (enemy.GetComponent<BossBase>() == null)
            {
                EnemyStatus.Of(enemy).Daze(DazeSeconds);
            }
        }
    }
}
