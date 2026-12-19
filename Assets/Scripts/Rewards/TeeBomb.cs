using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The caddie bag's Tee Bomb: sits where it was dropped with its fuse fizzing, then blows up,
/// hurting every enemy in range (bosses too). The ball is safe. Its damage counts as the ball's
/// own in the run stats.
/// </summary>
public class TeeBomb : MonoBehaviour
{
    private float fuse;
    private float radius;
    private float damage;
    private float age;
    private SpriteRenderer sr;
    private Sprite[] frames;

    public static TeeBomb Drop(Vector2 position, Transform parent, float delay, float radius, float damage)
    {
        GameObject go = new GameObject("Tee Bomb");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        TeeBomb bomb = go.AddComponent<TeeBomb>();
        bomb.fuse = delay;
        bomb.radius = radius;
        bomb.damage = damage;
        bomb.sr = go.AddComponent<SpriteRenderer>();
        bomb.sr.sortingLayerName = "Enemy";
        bomb.sr.sortingOrder = 2;
        HudArt art = HudArt.Default;
        bomb.frames = art != null ? art.Frames("TeeBomb") : null;
        bomb.Show(0);
        return bomb;
    }

    private void Show(int frame)
    {
        if (frames != null && frames.Length > 0)
        {
            sr.sprite = frames[Mathf.Clamp(frame, 0, frames.Length - 1)];
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        // Fizz (frames 0/1), then glow red for the last half second.
        Show(fuse - age < 0.5f ? 2 : Mathf.FloorToInt(age * 12f) % 2);
        float squash = 1f + 0.08f * Mathf.Sin(age * 30f) * Mathf.Clamp01(age / fuse);
        transform.localScale = new Vector3(squash, 2f - squash, 1f);

        if (age >= fuse)
        {
            Explode();
        }
    }

    private void Explode()
    {
        Vector2 centre = transform.position;
        BossArt bossArt = BossArt.Default;
        Sprite[] boom = bossArt != null ? bossArt.Frames("Boom") : null;
        if (boom != null && boom.Length > 0)
        {
            AbilityUtil.SpawnSized(boom, centre, radius * 2f, 18f);
        }

        GameFeel.Shake(0.3f);
        List<HealthController> hit = new List<HealthController>(AbilityUtil.EnemiesInRadius(centre, radius));
        foreach (HealthController enemy in hit)
        {
            float before = enemy.CurrentHealth;
            if (enemy.TakeDamage(damage, true))
            {
                AbilityUtil.RecordDamage(null, enemy, before);
                AbilityUtil.ReportIfKilled(enemy);
            }
        }

        Destroy(gameObject);
    }
}
