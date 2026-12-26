/// <summary>
/// Dark Moon's moons, added to the ball by DarkMoonAbility (see OrbitRing): they drag what they touch
/// towards the ball.
/// </summary>
public class DarkMoonOrbit : OrbitRing
{
    private float pullSpeed;
    private float pullSeconds;

    protected override string RingName => "Dark Moon";

    public void SetPull(float speed, float seconds)
    {
        pullSpeed = speed;
        pullSeconds = seconds;
    }

    protected override void OnTouch(HealthController enemy)
    {
        EnemyStatus.Of(enemy).Pull(transform.position, pullSpeed, pullSeconds);
    }
}
