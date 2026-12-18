using UnityEngine;

/// <summary>
/// Run abilities earned from levelling up (moved out of Ball so movement and abilities stay separate).
/// </summary>
public class BallAbilities : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private GameObject fireExploPrefab;

    [Header("Abilities Values")]
    [SerializeField] private float fireExploBaseDamage = 10f;
    [SerializeField] private float fireExploDamagePerLevel = 2f;
    [Tooltip("The ball must hit a wall at least this fast to trigger wall abilities.")]
    [SerializeField] private float speedThreshold = 2f;

    [Header("Abilities")]
    [SerializeField] private int fireExploLevel = 0;
    [SerializeField] private int iceNovaLevel = 0;
    [SerializeField] private int iceNovasomethingLevel = 0;

    private void Awake()
    {
        if (rb == null)
        {
            rb = GetComponent<Rigidbody2D>();
        }
    }

    public int GetAbilityLevel(AbilityType ability)
    {
        switch (ability)
        {
            case AbilityType.FireExplo:
                return fireExploLevel;

            case AbilityType.IceNova:
                return iceNovaLevel;

            case AbilityType.IceNovasomething:
                return iceNovasomethingLevel;

            default:
                return 0;
        }
    }

    public void UpgradeAbility(AbilityType ability)
    {
        switch (ability)
        {
            case AbilityType.FireExplo:
                fireExploLevel++;
                break;

            case AbilityType.IceNova:
                iceNovaLevel++;
                break;

            case AbilityType.IceNovasomething:
                iceNovasomethingLevel++;
                break;
        }
    }

    public float GetFireExploDamage()
    {
        return fireExploBaseDamage + (fireExploDamagePerLevel * fireExploLevel);
    }

    private void OnCollisionEnter2D(Collision2D coll)
    {
        if (!coll.gameObject.CompareTag("Wall"))
        {
            return;
        }

        // relativeVelocity is the speed at impact; rb.velocity has already bounced by now.
        if (fireExploLevel > 0 && coll.relativeVelocity.magnitude >= speedThreshold)
        {
            FireExplosion(coll.GetContact(0).point);
        }
    }

    private void FireExplosion(Vector2 pos)
    {
        GameObject explosion = Instantiate(fireExploPrefab, pos, Quaternion.identity);
        ExplosionDmg dmg = explosion.GetComponent<ExplosionDmg>();
        dmg.SetDamage(GetFireExploDamage());

        Destroy(explosion, 0.5f);
    }
}
