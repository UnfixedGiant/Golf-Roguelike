using UnityEngine;

/// <summary>Rift Walker's tears, left where the ball blinked away (see GroundCircles and WormholeAbility).</summary>
public class RiftTears : GroundCircles
{
    private const float DamageTick = 0.5f;

    protected override string CirclesName => "Rift Tears";

    public void Open(Vector2 centre, Sprite[] frames, Sprite[] impact, float radius, float seconds, float dps)
    {
        PlaceCircle(centre, frames, impact, radius, seconds, dps * DamageTick, DamageTick);
    }
}
