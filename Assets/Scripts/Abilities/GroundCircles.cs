using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base for the Circle blessings (Sanctuary, Blizzard, Gravity Well) and other lasting circles, added to the ball by their ability. Every
/// few seconds a circle appears under the ball for a few seconds; several can be up at once, and
/// each damages the enemies inside it on its own tick. Subclasses add to the tick (Sanctuary heals
/// the ball, Blizzard chills enemies). Circles are pooled and cleared when the ball moves to a new
/// hole. Each circle blessing is its own subclass, so the ball keeps one component per blessing.
/// </summary>
public abstract class GroundCircles : MonoBehaviour
{
    private const float Fps = 4f;

    private class Circle
    {
        public SpriteRenderer Renderer;
        public Vector2 Centre;
        public float Radius;
        public float Damage;
        public float EndsAt;
        public float NextTick;
    }

    private Sprite[] frames;
    private Sprite[] impactFrames;
    private float tick;

    private Transform root;
    private readonly List<Circle> live = new List<Circle>();
    private readonly Stack<Circle> spare = new Stack<Circle>();
    private readonly List<HealthController> hits = new List<HealthController>();

    public int LiveCircles => live.Count;

    /// <summary>Circles ride along with the ball instead of staying where they were put (Whiteout).</summary>
    public bool FollowBall { get; set; }

    protected Ball Ball { get; private set; }
    protected HealthController Health { get; private set; }

    /// <summary>Seconds a circle takes to fade out as it ends.</summary>
    protected virtual float FadeTime => 0.6f;

    /// <summary>Seconds between a circle's ticks.</summary>
    protected float Tick => tick;

    /// <summary>The blessing credited with the circles' damage (run stats).</summary>
    protected AbilityDefinition Source { get; private set; }

    /// <summary>Most circles up at once: past this, each new one replaces the oldest (Sacred Geometry).</summary>
    protected int MaxCircles { get; set; } = int.MaxValue;

    /// <summary>The middle of live circle <paramref name="index"/>, oldest first.</summary>
    protected Vector2 CentreOf(int index) => live[index].Centre;

    /// <summary>What the circles are drawn on: the grass, under the ball and enemies, unless overridden.</summary>
    protected virtual string SortingLayer => "Ground";

    /// <summary>Name of the object that holds the circles.</summary>
    protected abstract string CirclesName { get; }

    protected virtual void Awake()
    {
        Ball = GetComponent<Ball>();
        Health = GetComponent<HealthController>();
        if (Ball != null)
        {
            Ball.OnTeleported += HandleTeleported;
        }
    }

    protected virtual void OnDestroy()
    {
        if (Ball != null)
        {
            Ball.OnTeleported -= HandleTeleported;
        }

        if (root != null)
        {
            Destroy(root.gameObject);
        }
    }

    private void HandleTeleported(Vector2 from, Vector2 to)
    {
        Clear(); // a new hole (or a water respawn): the old circles go away
    }

    protected void Clear()
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Recycle(i);
        }
    }

    /// <summary>Put a new circle down (call from the ability's timer hook).</summary>
    protected void PlaceCircle(Vector2 position, Sprite[] circleFrames, Sprite[] impact, float circleRadius,
                               float duration, float tickDamage, float tickSeconds)
    {
        frames = circleFrames;
        impactFrames = impact;
        tick = tickSeconds;
        Source = AbilityUtil.Source; // the circle's blessing, set while its timer hook runs

        if (root == null)
        {
            root = new GameObject(CirclesName).transform;
        }

        while (live.Count > 0 && live.Count >= MaxCircles)
        {
            Recycle(0); // the oldest: live is in the order they were placed
        }

        Circle circle = spare.Count > 0 ? spare.Pop() : CreateCircle();
        circle.Centre = position;
        circle.Radius = circleRadius;
        circle.Damage = tickDamage;
        circle.EndsAt = Time.time + duration;
        circle.NextTick = Time.time + tick * 0.5f;

        SpriteRenderer sr = circle.Renderer;
        sr.transform.position = position;
        if (frames != null && frames.Length > 0 && frames[0] != null)
        {
            sr.sprite = frames[0];
            sr.transform.localScale = Vector3.one * (circleRadius * 2f / frames[0].bounds.size.x);
        }

        sr.color = Color.white;
        sr.gameObject.SetActive(true);
        live.Add(circle);
    }

    /// <summary>An enemy inside the circle at <paramref name="centre"/>, on that circle's tick, before the damage.</summary>
    protected virtual void OnEnemyTick(HealthController enemy, Vector2 centre) { }

    /// <summary>A circle at <paramref name="centre"/> just ticked (Sanctuary heals a ball inside it).</summary>
    protected virtual void AfterTick(Vector2 centre, float radius) { }

    /// <summary>A circle ran its full time and is fading out (Hallowed Ground's closing burst).</summary>
    protected virtual void OnCircleEnded(Vector2 centre, float radius) { }

    /// <summary>Take away one live circle touching this one, if any, to merge it (Event Horizon).</summary>
    protected bool TakeTouching(Vector2 centre, float radius, out Vector2 otherCentre, out float otherRadius, out float secondsLeft)
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            float reach = radius + live[i].Radius;
            if ((live[i].Centre - centre).sqrMagnitude <= reach * reach)
            {
                otherCentre = live[i].Centre;
                otherRadius = live[i].Radius;
                secondsLeft = Mathf.Max(0f, live[i].EndsAt - Time.time);
                Recycle(i);
                return true;
            }
        }

        otherCentre = centre;
        otherRadius = secondsLeft = 0f;
        return false;
    }

    private Circle CreateCircle()
    {
        GameObject go = new GameObject("Circle");
        go.transform.SetParent(root, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = SortingLayer;
        sr.sortingOrder = 4;
        return new Circle { Renderer = sr };
    }

    private void Recycle(int index)
    {
        Circle circle = live[index];
        circle.Renderer.gameObject.SetActive(false);
        spare.Push(circle);
        live.RemoveAt(index);
    }

    protected virtual void Update()
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Circle circle = live[i];
            float left = circle.EndsAt - Time.time;
            if (left <= 0f)
            {
                Vector2 centre = circle.Centre;
                float radius = circle.Radius;
                Recycle(i);
                OnCircleEnded(centre, radius);
                continue;
            }

            if (FollowBall)
            {
                circle.Centre = transform.position;
                circle.Renderer.transform.position = circle.Centre;
            }

            if (frames != null && frames.Length > 1)
            {
                circle.Renderer.sprite = frames[(Mathf.FloorToInt(Time.time * Fps) + i) % frames.Length];
            }

            Color c = circle.Renderer.color;
            c.a = Mathf.Clamp01(left / FadeTime);
            circle.Renderer.color = c;
        }
    }

    protected virtual void FixedUpdate()
    {
        for (int i = 0; i < live.Count; i++)
        {
            Circle circle = live[i];
            if (Time.time >= circle.EndsAt || Time.time < circle.NextTick)
            {
                continue;
            }

            circle.NextTick = Time.time + tick;

            hits.Clear();
            hits.AddRange(AbilityUtil.EnemiesInRadius(circle.Centre, circle.Radius));
            for (int h = 0; h < hits.Count; h++)
            {
                OnEnemyTick(hits[h], circle.Centre);
                AbilityUtil.Damage(hits[h], circle.Damage, impactFrames, source: Source);
            }

            AfterTick(circle.Centre, circle.Radius);
        }
    }
}
