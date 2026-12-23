using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Linked Current's net, added to the ball by ChainLightningAbility: the enemies the last chain struck stay
/// joined by arcs. Part of any damage one of them takes, from anything, is dealt to all the others, and
/// enemies that cross an arc are zapped.
/// </summary>
public class LinkedCurrent : MonoBehaviour
{
    private const float ArcHalfWidth = 0.15f;
    private const float ZapEvery = 0.5f;

    public float Share;
    public float ZapDamage;
    public Sprite[] ZapFrames;
    public AbilityDefinition Source;

    private readonly List<HealthController> linked = new List<HealthController>();
    private readonly List<float> health = new List<float>(); // each one's HP at the last look
    private readonly List<float> shares = new List<float>();
    private readonly List<LightningArc> arcs = new List<LightningArc>(); // arc i joins linked i and i + 1
    private readonly Dictionary<HealthController, float> nextZap = new Dictionary<HealthController, float>();
    private readonly List<HealthController> crossing = new List<HealthController>();
    private float endsAt;

    /// <summary>Join these enemies, in order. Replaces the net there was.</summary>
    public void Link(List<HealthController> enemies, float seconds)
    {
        Clear();
        endsAt = Time.time + seconds;
        foreach (HealthController enemy in enemies)
        {
            if (enemy == null || enemy.IsDead)
            {
                continue;
            }

            if (linked.Count > 0)
            {
                arcs.Add(LightningArc.Spawn(At(linked.Count - 1), enemy.transform.position, Mathf.Infinity));
            }

            linked.Add(enemy);
            health.Add(enemy.CurrentHealth);
        }
    }

    private Vector2 At(int index) => linked[index].transform.position;

    private void Clear()
    {
        foreach (LightningArc arc in arcs)
        {
            if (arc != null)
            {
                Destroy(arc.gameObject);
            }
        }

        arcs.Clear();
        linked.Clear();
        health.Clear();
    }

    private void FixedUpdate()
    {
        if (linked.Count == 0)
        {
            return;
        }

        if (Time.time >= endsAt)
        {
            Clear();
            return;
        }

        ShareDamage();
        // The dead drop out, and their neighbours are joined up.
        for (int i = linked.Count - 1; i >= 0; i--)
        {
            if (linked[i] == null || linked[i].IsDead || !linked[i].isActiveAndEnabled)
            {
                linked.RemoveAt(i);
                health.RemoveAt(i);
                if (arcs.Count > 0)
                {
                    int arc = Mathf.Min(i, arcs.Count - 1);
                    Destroy(arcs[arc].gameObject);
                    arcs.RemoveAt(arc);
                }
            }
        }

        for (int i = 0; i < arcs.Count; i++)
        {
            arcs[i].Move(At(i), At(i + 1));
            Zap(At(i), At(i + 1));
        }
    }

    private void ShareDamage()
    {
        shares.Clear();
        for (int i = 0; i < linked.Count; i++)
        {
            shares.Add(linked[i] != null ? Mathf.Max(0f, health[i] - linked[i].CurrentHealth) * Share : 0f);
        }

        for (int from = 0; from < shares.Count; from++)
        {
            for (int to = 0; shares[from] > 0f && to < shares.Count; to++)
            {
                if (to != from && linked[to] != null && !linked[to].IsDead)
                {
                    AbilityUtil.Damage(linked[to], shares[from], ZapFrames, source: Source);
                }
            }
        }

        for (int i = 0; i < linked.Count; i++) // looked at last, so shared damage isn't shared again
        {
            health[i] = linked[i] != null ? linked[i].CurrentHealth : 0f;
        }
    }

    private void Zap(Vector2 from, Vector2 to)
    {
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        crossing.Clear();
        crossing.AddRange(AbilityUtil.EnemiesOnLine(from, to, ArcHalfWidth, from));
        foreach (HealthController enemy in crossing)
        {
            if (!linked.Contains(enemy) && (!nextZap.TryGetValue(enemy, out float at) || Time.time >= at))
            {
                nextZap[enemy] = Time.time + ZapEvery;
                AbilityUtil.Damage(enemy, ZapDamage, ZapFrames, source: Source);
            }
        }
    }

    private void OnDestroy() => Clear();
}
