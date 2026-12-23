using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Legendary Void: once per locked room, the first enemy hit by a full-power shot becomes a black hole that drags
/// in everything it can see, then bursts. Bosses can't be dragged (EnemyStatus.Pull): the hole goes with one instead.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Legendaries/Black Hole in One", fileName = "BlackHoleInOne")]
public class BlackHoleInOneAbility : LegendaryAbility
{
    [Header("Black Hole in One")]
    [SerializeField] private Sprite[] holeFrames;
    [SerializeField] private Sprite[] burstFrames;
    [SerializeField] private float seconds = 1.2f;
    [SerializeField] private float pullSpeed = 8f;
    [SerializeField] private float burstRadius = 3f;
    [SerializeField] private float burstDamage = 200f;

    /// <summary>Is this room's black hole still to come? Kept on the ball.</summary>
    private class Charge : MonoBehaviour
    {
        public bool Ready = true;

        private void OnEnable()
        {
            RoomController.OnRoomLocked += HandleRoomLocked;
            BossRoom.OnBossLocked += HandleBossLocked;
        }

        private void OnDisable()
        {
            RoomController.OnRoomLocked -= HandleRoomLocked;
            BossRoom.OnBossLocked -= HandleBossLocked;
        }

        private void HandleRoomLocked(RoomController room) => Ready = true;
        private void HandleBossLocked(BossRoom room) => Ready = true;
    }

    public override void OnLevelChanged(BallAbilities owner, int level) => owner.GetOrAdd<Charge>();

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        Charge charge = owner.GetOrAdd<Charge>();
        if (charge.Ready && owner.Ball.LastShotPower01 >= Ball.FullPower)
        {
            charge.Ready = false;
            owner.StartCoroutine(Collapse(owner, enemy));
        }
    }

    private IEnumerator Collapse(BallAbilities owner, HealthController host)
    {
        Vector2 centre = host.transform.position;
        bool follows = !EnemyShove.CanMove(host);
        SpriteRenderer hole = new GameObject("Black Hole in One").AddComponent<SpriteRenderer>();
        hole.sortingLayerName = AbilityUtil.FxSortingLayer;
        hole.transform.position = centre;
        GameFeel.Shake(0.2f);
        for (float age = 0f; age < seconds && !owner.Ball.IsFrozen; age += Time.fixedDeltaTime)
        {
            if (follows && host != null)
            {
                centre = hole.transform.position = host.transform.position;
            }

            hole.sprite = holeFrames[Mathf.FloorToInt(age * 12f) % holeFrames.Length];
            hole.transform.localScale = Vector3.one * (burstRadius * Mathf.Lerp(0.3f, 1.2f, age / seconds) / hole.sprite.bounds.size.x);
            foreach (HealthController enemy in AbilityUtil.EnemiesInRadius(centre, Sight, null, true))
            {
                EnemyStatus.Of(enemy).Pull(centre, pullSpeed, 0.1f);
            }

            yield return new WaitForFixedUpdate();
        }

        Destroy(hole.gameObject);
        if (owner.Ball.IsFrozen)
        {
            yield break; // the hole ended meanwhile
        }

        AbilityUtil.SpawnSized(burstFrames, centre, burstRadius * 2f, 18f);
        GameFeel.Shake(0.4f);
        foreach (HealthController enemy in new List<HealthController>(AbilityUtil.EnemiesInRadius(centre, burstRadius, null, true)))
        {
            AbilityUtil.Damage(enemy, burstDamage, source: this);
        }
    }
}
