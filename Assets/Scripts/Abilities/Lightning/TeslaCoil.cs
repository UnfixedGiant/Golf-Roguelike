using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tesla Coil's nodes, added to the ball by TeslaCoilAbility. The beams strung between them do the
/// damage, not the nodes: two nodes share one beam, through the ball; more make a closed ring.
/// </summary>
public class TeslaCoil : OrbitRing
{
    private float halfWidth;
    private readonly List<LightningArc> beams = new List<LightningArc>();

    protected override string RingName => "Tesla Coil";

    /// <summary>String the beams between the nodes. Call after Configure.</summary>
    public void SetBeams(float beamHalfWidth)
    {
        halfWidth = beamHalfWidth;
        foreach (LightningArc beam in beams)
        {
            Destroy(beam.gameObject);
        }

        beams.Clear();
        int count = Count == 2 ? 1 : Count;
        for (int i = 0; i < count; i++)
        {
            LightningArc beam = LightningArc.Spawn(Position(i), Position(i + 1), Mathf.Infinity);
            beam.transform.SetParent(Root, false);
            beams.Add(beam);
        }
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        for (int i = 0; i < beams.Count; i++)
        {
            beams[i].Move(Position(i), Position(i + 1));
        }
    }

    protected override void FindTouched(List<HealthController> touched)
    {
        for (int i = 0; i < beams.Count; i++)
        {
            touched.AddRange(AbilityUtil.EnemiesOnLine(Position(i), Position(i + 1), halfWidth, transform.position));
        }
    }
}
