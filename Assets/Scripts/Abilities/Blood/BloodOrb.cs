using UnityEngine;

/// <summary>
/// Bloodthirst's drop of blood: pops up out of a dead enemy, then flies back to the ball,
/// speeding up, and heals it on arrival.
/// </summary>
public class BloodOrb : MonoBehaviour
{
    private const float PopSpeed = 4f;
    private const float Acceleration = 40f;
    private const float MaxSpeed = 18f;
    private const float CatchDistance = 0.25f;
    private const float Fps = 8f;

    private Transform target;
    private HealthController health;
    private float heal;
    private Vector2 velocity;
    private SpriteRenderer sr;
    private Sprite[] frames;
    private float age;

    /// <summary>
    /// Called on arrival with the heal that didn't fit (the ball was nearly full): Blood Feast turns
    /// it into a burst of spikes. Without it the extra is lost.
    /// </summary>
    public System.Action<Vector2, float> OnOverflow;

    public static BloodOrb Spawn(Vector2 from, Transform target, HealthController health, float heal, Sprite[] frames)
    {
        GameObject go = new GameObject("Blood Orb");
        go.transform.position = from;
        BloodOrb orb = go.AddComponent<BloodOrb>();
        orb.target = target;
        orb.health = health;
        orb.heal = heal;
        orb.frames = frames;
        orb.velocity = Random.insideUnitCircle.normalized * PopSpeed;
        orb.sr = go.AddComponent<SpriteRenderer>();
        orb.sr.sortingLayerName = AbilityUtil.FxSortingLayer;
        orb.sr.sortingOrder = 6;
        if (frames != null && frames.Length > 0)
        {
            orb.sr.sprite = frames[0];
        }

        return orb;
    }

    private void Update()
    {
        if (target == null || age > 3f)
        {
            Destroy(gameObject);
            return;
        }

        float dt = Time.deltaTime;
        age += dt;
        Vector2 position = transform.position;
        Vector2 toTarget = (Vector2)target.position - position;
        float distance = toTarget.magnitude;
        if (distance < CatchDistance)
        {
            if (health != null)
            {
                float healed = health.AddHealth(heal);
                if (heal - healed > 0.01f && !health.IsDead)
                {
                    OnOverflow?.Invoke(target.position, heal - healed);
                }
            }

            Destroy(gameObject);
            return;
        }

        // Steer harder towards the ball as time goes on, so the drop curves home.
        float pull = Mathf.Min(MaxSpeed, Acceleration * age);
        velocity = Vector2.MoveTowards(velocity, toTarget / distance * MaxSpeed, pull * dt * 4f);
        transform.position = position + velocity * dt;

        if (frames != null && frames.Length > 1)
        {
            sr.sprite = frames[Mathf.FloorToInt(age * Fps) % frames.Length];
        }
    }
}
