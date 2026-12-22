using UnityEngine;

/// <summary>The ball is charged by Lightning Rod's bolt (added by ThunderStrikeAbility): its next hit within a moment is stronger.</summary>
public class RodCharge : ChargeSparks
{
    private const int Sparks = 6;

    private float until;

    public bool IsCharged => Time.time < until;

    public void Charge(float seconds) => until = Time.time + seconds;
    public void Spend() => until = 0f;

    protected override void LateUpdate()
    {
        Charges = IsCharged ? Sparks : 0;
        base.LateUpdate();
    }
}
