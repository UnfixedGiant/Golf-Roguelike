using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Judgement's gavel, added to the ball by SmiteAbility. It measures how far the ball has rolled since the
/// last slam, and the further that is, the bigger the next one.
/// </summary>
public class Gavel : MonoBehaviour
{
    private const float Fps = 20f;
    private const int ImpactFrame = 5;
    private const float ArtRadius = 2.5f; // the shockwave's radius in the art
    private const float MinRoll = 1.5f;
    private const float EnemyRange = 8f;

    public Sprite[] Frames;
    public Vector2 DamageRange;  // shortest and longest shot
    public Vector2 RadiusRange;
    public float FullRoll;       // tiles rolled for the biggest slam
    public float Heal;
    public AbilityDefinition Source;

    private Ball ball;
    private float rolled;
    private readonly List<HealthController> targets = new List<HealthController>();

    private void Awake() => ball = GetComponent<Ball>();

    private void FixedUpdate()
    {
        if (!ball.IsFrozen)
        {
            rolled += ball.Body.velocity.magnitude * Time.fixedDeltaTime;
        }
    }

    /// <summary>Slam where the ball is now, if it has rolled since the last time and there's a fight on.</summary>
    public void Slam()
    {
        Vector2 at = ball.Body.position;
        float size = Mathf.Clamp01(rolled / FullRoll);
        bool falls = rolled >= MinRoll && AbilityUtil.NearestEnemy(at, EnemyRange, null, true) != null;
        rolled = 0f;
        if (falls)
        {
            StartCoroutine(Fall(at, Mathf.Lerp(DamageRange.x, DamageRange.y, size), Mathf.Lerp(RadiusRange.x, RadiusRange.y, size)));
        }
    }

    private IEnumerator Fall(Vector2 at, float damage, float radius)
    {
        SpriteFx gavel = SpriteFx.Spawn(Frames, at, Fps, AbilityUtil.FxSortingLayer, 6);
        gavel.transform.localScale = Vector3.one * (radius / ArtRadius);
        yield return new WaitForSeconds(ImpactFrame / Fps);

        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(at, radius, null, true));
        bool landed = false;
        foreach (HealthController target in targets)
        {
            landed |= AbilityUtil.Damage(target, damage, source: Source);
        }

        if (landed && !ball.IsFrozen)
        {
            GetComponent<HealthController>().AddHealth(Heal);
        }

        GameFeel.Shake(0.15f + 0.1f * radius);
    }
}
