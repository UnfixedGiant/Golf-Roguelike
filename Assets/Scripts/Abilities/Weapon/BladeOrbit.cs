using UnityEngine;

/// <summary>
/// Whirling Blades' spinning blades, added to the ball by WhirlingBladesAbility (see OrbitRing). Evolved
/// (Blade Tempest), a shot sends the whole ring ahead along the aim line, then it swirls back.
/// </summary>
public class BladeOrbit : OrbitRing
{
    private Vector2 flight; // the way and how far, zero when it isn't flying
    private float flightSeconds;
    private float flightAge;

    protected override string RingName => "Whirling Blades";

    public void Fly(Vector2 direction, float distance, float seconds)
    {
        flight = direction.normalized * distance;
        flightSeconds = seconds;
        flightAge = 0f;
    }

    protected override void LateUpdate()
    {
        if (flight != Vector2.zero)
        {
            flightAge += Time.deltaTime;
            float t = flightAge / flightSeconds;
            if (t >= 1f || !Active)
            {
                flight = Vector2.zero;
            }

            // Out fast and back slowly, and never through a wall.
            Vector2 offset = flight * Mathf.Sin(Mathf.Sqrt(Mathf.Clamp01(t)) * Mathf.PI);
            Offset = AbilityUtil.WallCast(transform.position, offset, out RaycastHit2D wall) ? offset.normalized * wall.distance : offset;
        }

        base.LateUpdate();
    }
}
