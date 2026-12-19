using UnityEngine;

/// <summary>Blood: every kill sends a drop of blood back to the ball that heals it.</summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Bloodthirst", fileName = "Bloodthirst")]
public class BloodthirstAbility : AbilityDefinition
{
    [Header("Bloodthirst")]
    [SerializeField] private Sprite[] orbFrames;
    [SerializeField] private float baseHeal = 5f;
    [SerializeField] private float healPerLevel = 1.5f;

    public float Heal(int level) => baseHeal + healPerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Heal per kill", Heal(level), Heal(next), "0.#", " HP");
    }

    public override void OnEnemyKilled(BallAbilities owner, int level, HealthController enemy)
    {
        if (owner.Health == null || owner.Ball == null || owner.Ball.IsFrozen)
        {
            return;
        }

        BloodOrb.Spawn(enemy.transform.position, owner.transform, owner.Health, Heal(level), orbFrames);
    }
}
