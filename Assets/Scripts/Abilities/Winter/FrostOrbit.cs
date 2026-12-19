/// <summary>Frost Orbit's ice crystals, added to the ball by FrostOrbitAbility: they chill what they touch.</summary>
public class FrostOrbit : OrbitRing
{
    private float slow;
    private float chillSeconds;

    protected override string RingName => "Frost Orbit";

    public void SetChill(float slowAmount, float seconds)
    {
        slow = slowAmount;
        chillSeconds = seconds;
    }

    protected override void OnTouch(HealthController enemy)
    {
        EnemyStatus.Of(enemy).Chill(slow, chillSeconds);
    }
}
