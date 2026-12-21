using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pro: every shot shouts FORE!, a wave down the line of the shot that stuns the enemies in it and
/// hurts them a little. A Space bump isn't a shot, so it stays quiet. Bosses take the damage but
/// aren't stunned.
/// Evolution, Thundering Fore: the wave also throws enemies back, and one that hits a wall is hurt more.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Fore!", fileName = "Fore")]
public class ForeAbility : AbilityDefinition
{
    [Header("Fore!")]
    [Tooltip("The wave, drawn from its left edge along the shot; one frame covers the whole cone.")]
    [SerializeField] private Sprite[] waveFrames;
    [Tooltip("The word itself, popping up over the ball.")]
    [SerializeField] private Sprite[] shoutFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 5f;
    [SerializeField] private float damagePerLevel = 3.75f;
    [SerializeField] private float baseStun = 0.4f;
    [SerializeField] private float stunPerLevel = 0.15f;
    [SerializeField] private float baseCooldown = 3f;
    [SerializeField] private float cooldownPerLevel = 0.375f;
    [SerializeField] private float minCooldown = 1.5f;
    [SerializeField] private float range = 4f;
    [SerializeField] private float coneDegrees = 60f;
    [Tooltip("Enemies this close to the ball are caught whatever their angle.")]
    [SerializeField] private float pointBlank = 0.7f;

    [Header("Evolution: Thundering Fore")]
    [SerializeField] private float shoveDistance = 2f;
    [SerializeField] private float shoveSeconds = 0.2f;
    [SerializeField] private float wallDamage = 30f;
    [SerializeField] private float thunderShake = 0.3f;

    private readonly List<HealthController> caught = new List<HealthController>();

    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Stun(int level) => baseStun + stunPerLevel * (level - 1);
    public float Cooldown(int level) => Mathf.Max(minCooldown, baseCooldown - cooldownPerLevel * (level - 1));

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Stun", Stun(level), Stun(next), "0.0#", " sec") +
               "\n" + Change("Cooldown", Cooldown(level), Cooldown(next), "0.0", " sec");
    }

    public override void OnShot(BallAbilities owner, int level, Vector2 launch)
    {
        if (launch.sqrMagnitude < 0.0001f || !owner.TryUseCooldown(this, Cooldown(level)))
        {
            return;
        }

        Vector2 origin = owner.Body.position;
        Vector2 aim = launch.normalized;
        bool thunder = IsEvolved(level);
        ShowShout(origin, aim, thunder);

        // Copied: the damage can set off other blessings, which reuse the list EnemiesInRadius returns.
        caught.Clear();
        foreach (HealthController enemy in AbilityUtil.EnemiesInRadius(origin, range, null, true))
        {
            Vector2 to = (Vector2)enemy.transform.position - origin;
            if (to.magnitude <= pointBlank || Vector2.Angle(aim, to) <= coneDegrees * 0.5f)
            {
                caught.Add(enemy);
            }
        }

        for (int i = 0; i < caught.Count; i++)
        {
            HealthController enemy = caught[i];
            if (enemy == null)
            {
                continue;
            }

            AbilityUtil.Damage(enemy, Damage(level), impactFrames);
            if (enemy.IsDead || enemy.GetComponent<BossBase>() != null)
            {
                continue;
            }

            EnemyStatus.Of(enemy).Daze(Stun(level));
            if (thunder)
            {
                EnemyShove.Push(enemy, aim, shoveDistance, shoveSeconds, wallDamage, this, impactFrames);
            }
        }
    }

    private void ShowShout(Vector2 origin, Vector2 aim, bool thunder)
    {
        SpriteFx wave = SpriteFx.Spawn(waveFrames, origin, 16f, AbilityUtil.FxSortingLayer, 2);
        if (wave != null)
        {
            // 64 px long art: scale it to the cone's reach.
            wave.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
            wave.transform.localScale = Vector3.one * (range / waveFrames[0].bounds.size.x);
        }

        SpriteFx.Spawn(shoutFrames, origin + Vector2.up * 0.9f, 12f, AbilityUtil.FxSortingLayer, 8);
        GameFeel.Shake(thunder ? thunderShake : 0.08f);
    }
}
