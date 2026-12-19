using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A stone pillar in a boss arena: a 2x2 block of 'P' cells (BossArenas.Pillars), built by
/// CourseGenerator with the hole so it stands before the fight. It's solid: the ball bounces off it,
/// and The Lighthouse's beams stop at it, so it casts a shadow to hide in. Beams wear it down
/// (Hit): cracked after CrackAt hits, then rubble the ball rolls over after CrumbleAt.
/// </summary>
public class ArenaPillar : MonoBehaviour
{
    public const int CrackAt = 3;
    public const int CrumbleAt = 6;

    public int Hits { get; private set; }
    public bool Standing => Hits < CrumbleAt;
    public Collider2D Collider => circle;
    public Vector2 Position => transform.position;

    private SpriteRenderer art;
    private CircleCollider2D circle;
    private BossArt bank;
    private float shakeUntil;

    /// <summary>One pillar for every 2x2 (or any connected) block of 'P' cells in the map.</summary>
    public static List<ArenaPillar> BuildAll(ArenaMap map, RectInt arena, Transform parent)
    {
        List<ArenaPillar> pillars = new List<ArenaPillar>();
        if (map == null || map.Pillars.Count == 0)
        {
            return pillars;
        }

        HashSet<Vector2Int> left = new HashSet<Vector2Int>(map.Pillars);
        Queue<Vector2Int> open = new Queue<Vector2Int>();
        Vector2Int[] steps = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        while (left.Count > 0)
        {
            Vector2Int first = default;
            foreach (Vector2Int cell in left)
            {
                first = cell;
                break;
            }

            left.Remove(first);
            open.Enqueue(first);
            Vector2 sum = Vector2.zero;
            int count = 0;
            while (open.Count > 0)
            {
                Vector2Int cell = open.Dequeue();
                sum += new Vector2(cell.x + 0.5f, cell.y + 0.5f);
                count++;
                foreach (Vector2Int step in steps)
                {
                    if (left.Remove(cell + step))
                    {
                        open.Enqueue(cell + step);
                    }
                }
            }

            Vector2 centre = new Vector2(arena.xMin, arena.yMin) + sum / count;
            pillars.Add(Create(parent, centre, 0.425f * Mathf.Sqrt(count)));
        }

        return pillars;
    }

    public static ArenaPillar Create(Transform parent, Vector2 centre, float radius)
    {
        GameObject go = new GameObject("Pillar");
        go.transform.SetParent(parent, false);
        go.transform.position = centre;
        ObstacleUtil.MakeSolid(go);

        GameObject artObject = new GameObject("Art");
        artObject.transform.SetParent(go.transform, false);
        SpriteRenderer renderer = artObject.AddComponent<SpriteRenderer>();
        ObstacleUtil.SortOnGround(renderer, 2);

        CircleCollider2D circle = go.AddComponent<CircleCollider2D>();
        circle.radius = radius;

        ArenaPillar pillar = go.AddComponent<ArenaPillar>();
        pillar.art = renderer;
        pillar.circle = circle;
        pillar.bank = BossArt.Default;
        pillar.Show();
        return pillar;
    }

    /// <summary>One beam hit. True if it crumbled the pillar.</summary>
    public bool Hit()
    {
        if (!Standing)
        {
            return false;
        }

        Hits++;
        Show();
        Sprite[] dust = bank != null ? bank.Frames("Dust-Sheet_") : null;
        if (!Standing)
        {
            circle.enabled = false;
            SpriteFx.Spawn(dust, Position + new Vector2(-0.4f, 0.2f), 14f, "Enemy", 3);
            SpriteFx.Spawn(dust, Position + new Vector2(0.4f, 0.4f), 12f, "Enemy", 3);
            GameFeel.Shake(0.3f);
            return true;
        }

        SpriteFx.Spawn(dust, Position + new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(0.3f, 1.1f)), 16f, "Enemy", 3);
        if (!isActiveAndEnabled)
        {
            return false;
        }

        shakeUntil = Time.time + 0.18f;
        StartCoroutine(Shake());
        return false;
    }

    private void Show()
    {
        int frame = Hits >= CrumbleAt ? 3 : (Hits >= CrackAt + 2 ? 2 : (Hits >= CrackAt ? 1 : 0));
        if (bank != null)
        {
            art.sprite = bank.Find("Pillar" + frame);
        }
    }

    private IEnumerator Shake()
    {
        while (Time.time < shakeUntil)
        {
            art.transform.localPosition = new Vector3(Mathf.FloorToInt(Time.time * 40f) % 2 == 0 ? -0.05f : 0.05f, 0f, 0f);
            yield return null;
        }

        art.transform.localPosition = Vector3.zero;
    }
}
