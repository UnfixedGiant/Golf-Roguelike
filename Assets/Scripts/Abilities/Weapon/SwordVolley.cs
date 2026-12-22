using UnityEngine;

/// <summary>
/// Flying Sword's timer on the ball, added by FlyingSwordAbility. It only counts down while an
/// enemy is in range, then launches the volley: swords leave the ball in a fan and home in.
/// </summary>
public class SwordVolley : MonoBehaviour
{
    private const float FanDegrees = 40f;

    private Sprite[] frames;
    private Sprite[] impactFrames;
    private int swords;
    private float damage;
    private float interval;
    private float range;
    private float speed;
    private float turnRate;
    private int pierce = 1;

    private Ball ball;
    private float timer;

    private void Awake()
    {
        ball = GetComponent<Ball>();
    }

    private AbilityDefinition source;

    public void Configure(Sprite[] swordFrames, Sprite[] impact, int count, float swordDamage,
                          float seconds, float seekRange, float flySpeed, float turnDegreesPerSecond)
    {
        frames = swordFrames;
        impactFrames = impact;
        swords = count;
        damage = swordDamage;
        interval = seconds;
        range = seekRange;
        speed = flySpeed;
        turnRate = turnDegreesPerSecond;
        source = AbilityUtil.Source; // Flying Sword, set while its level-up hook runs
    }

    /// <summary>Enemies each sword cuts through before it breaks (1 normally; Thousand Swords: more).</summary>
    public void SetPierce(int enemies)
    {
        pierce = Mathf.Max(1, enemies);
    }

    private void FixedUpdate()
    {
        if (ball == null || (ball.IsFrozen && !ball.IsCarried))
        {
            return;
        }

        Vector2 origin = ball.Body.position;
        HealthController target = AbilityUtil.NearestEnemy(origin, range, null, true);
        if (target == null)
        {
            timer = Mathf.Min(timer, interval * 0.5f); // a fresh fight gets its first volley quickly
            return;
        }

        timer += Time.fixedDeltaTime;
        if (timer < interval)
        {
            return;
        }

        timer = 0f;
        // Swords leave the ball pointing away from the target, then swing round onto it.
        Vector2 away = origin - (Vector2)target.transform.position;
        for (int i = 0; i < swords; i++)
        {
            float angle = (i - (swords - 1) * 0.5f) * FanDegrees + Random.Range(-15f, 15f);
            Vector2 dir = Quaternion.Euler(0f, 0f, angle) * away.normalized;
            HomingProjectile sword = BlessingProjectile.Spawn<HomingProjectile>(origin + dir * 0.3f, frames);
            sword.Damage = damage;
            sword.Source = source;
            sword.HitRadius = 0.3f;
            sword.Lifetime = 2.5f;
            sword.Pierce = pierce;
            sword.ImpactFrames = impactFrames;
            sword.Launch(dir, speed, turnRate, target);
        }
    }
}
