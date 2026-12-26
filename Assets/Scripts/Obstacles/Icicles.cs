using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Icicles along a stretch of a room's top wall (Glacier). A ball that hits that wall at
/// <see cref="ShakeSpeed"/> or more shakes them loose: shadows show on the floor below for a moment, then
/// they fall, hurting the ball and enemies alike. They grow back.
/// The Snowplow's crash brings some down along any wall, once (<see cref="Drop"/>).
/// </summary>
public class Icicles : MonoBehaviour
{
    public const float ShakeSpeed = 6f;
    public const float Damage = 12f;
    private const float Warning = 0.6f;
    private const float FallTime = 0.18f;
    private const float RegrowTime = 15f;
    private const float HitRadius = 0.55f;

    private Ball ball;
    private RectInt under; // the floor cells they fall on
    private float enemyDamage;
    private Sprite[] frames; // hanging, stubs
    private Sprite[] chips;
    private readonly List<SpriteRenderer> hanging = new List<SpriteRenderer>();
    private readonly List<SpriteRenderer> shadows = new List<SpriteRenderer>();
    private float looseAt = float.NegativeInfinity;
    private bool falling;
    private bool gone;
    private bool once;

    public static Icicles Create(Transform parent, RectInt under, Ball ball, Sprite[] frames, Sprite shadow, Sprite[] chips, float enemyDamage)
    {
        Icicles row = Build(parent, under, ball, frames, shadow, chips, enemyDamage);
        ball.OnBounce += row.HandleBounce;
        return row;
    }

    /// <summary>A row that's falling already and doesn't grow back. It only hurts the ball.</summary>
    public static Icicles Drop(Transform parent, RectInt under, Ball ball, Sprite[] frames, Sprite shadow, Sprite[] chips)
    {
        Icicles row = Build(parent, under, ball, frames, shadow, chips, 0f);
        row.once = true;
        row.Loosen();
        return row;
    }

    private static Icicles Build(Transform parent, RectInt under, Ball ball, Sprite[] frames, Sprite shadow, Sprite[] chips, float enemyDamage)
    {
        GameObject go = new GameObject("Icicles");
        go.transform.SetParent(parent, false);
        Icicles row = go.AddComponent<Icicles>();
        row.ball = ball;
        row.under = under;
        row.frames = frames;
        row.chips = chips;
        row.enemyDamage = enemyDamage;
        foreach (Vector2Int cell in under.allPositionsWithin)
        {
            row.shadows.Add(MakePart(go.transform, "Shadow", shadow, LevelLayout.CellCenter(cell), -5));
            row.hanging.Add(MakePart(go.transform, "Icicle", null, LevelLayout.CellCenter(cell + Vector2Int.up), 1));
        }

        row.Show(true);
        return row;
    }

    private static SpriteRenderer MakePart(Transform parent, string name, Sprite sprite, Vector2 position, int order)
    {
        SpriteRenderer sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(parent, false);
        sr.transform.position = position;
        sr.sprite = sprite;
        ObstacleUtil.SortOnGround(sr, order);
        return sr;
    }

    private void OnDestroy()
    {
        if (ball != null)
        {
            ball.OnBounce -= HandleBounce;
        }
    }

    private void HandleBounce(Collision2D coll)
    {
        if (falling || gone || coll.contactCount == 0 || coll.relativeVelocity.magnitude < ShakeSpeed)
        {
            return;
        }

        ContactPoint2D contact = coll.GetContact(0);
        if (Mathf.Abs(contact.normal.y) > 0.5f && Mathf.Abs(contact.point.y - under.yMax) < 0.3f
            && contact.point.x >= under.xMin && contact.point.x <= under.xMax)
        {
            Loosen();
        }
    }

    private void Loosen()
    {
        falling = true;
        looseAt = Time.time;
        GameFeel.Shake(0.1f);
    }

    private void Update()
    {
        float age = Time.time - looseAt;
        if (gone)
        {
            if (age >= RegrowTime)
            {
                Show(true);
            }

            return;
        }

        if (!falling)
        {
            return;
        }

        if (age >= Warning)
        {
            Land();
            return;
        }

        // The shadows darken as they rattle, then they drop onto them.
        float drop = Mathf.Clamp01((age - (Warning - FallTime)) / FallTime);
        for (int i = 0; i < hanging.Count; i++)
        {
            Vector2 floor = shadows[i].transform.position;
            float rattle = drop > 0f ? 0f : Mathf.Sin(age * 70f + i) * 0.04f;
            hanging[i].transform.position = floor + new Vector2(rattle, 1f - drop);
            shadows[i].enabled = true;
            shadows[i].color = new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 1f, age / Warning));
        }
    }

    private void Land()
    {
        Show(false);
        GameFeel.Shake(0.2f);
        HashSet<HealthController> hit = new HashSet<HealthController>();
        bool ballHit = false;
        foreach (SpriteRenderer shadow in shadows)
        {
            Vector2 at = shadow.transform.position;
            SpriteFx.Spawn(chips, at, 14f, "Player", 3);
            hit.UnionWith(AbilityUtil.EnemiesInRadius(at, HitRadius));
            ballHit |= !ball.IsOutOfReach && Vector2.Distance(ball.Body.position, at) <= HitRadius;
        }

        foreach (HealthController enemy in hit)
        {
            AbilityUtil.Damage(enemy, enemyDamage);
        }

        if (ballHit)
        {
            ball.GetComponent<HealthController>().TakeDamage(Damage);
        }

        if (once)
        {
            Destroy(gameObject);
        }
    }

    private void Show(bool grown)
    {
        gone = !grown;
        falling = false;
        for (int i = 0; i < hanging.Count; i++)
        {
            hanging[i].sprite = frames != null && frames.Length > 1 ? frames[grown ? 0 : 1] : null;
            hanging[i].transform.position = shadows[i].transform.position + Vector3.up;
            shadows[i].enabled = false;
        }
    }
}
