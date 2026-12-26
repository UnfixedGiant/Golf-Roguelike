using UnityEngine;

/// <summary>An elite enemy's trait (EliteTrait.None: an ordinary enemy).</summary>
public enum EliteTrait
{
    None,
    /// <summary>Ignores ball hits slower than ShieldSpeed.</summary>
    Shielded,
    /// <summary>+40% move speed, 30% shorter wind-ups.</summary>
    Swift,
    /// <summary>Splits into 2 half-HP copies on death (tees and gophers only).</summary>
    Splitter,
    /// <summary>Explodes 1 s after death for 10 damage in 1.2 tiles.</summary>
    Volatile,
    /// <summary>Heals when it hurts the ball.</summary>
    Leech,
}

/// <summary>
/// Makes a room enemy an elite (rolled per wave by CourseGenerator from the band's eliteChance):
/// 2.5x HP, 3x experience, a gold shimmer (DamageFlash.SetEliteTint), a marker over its head
/// showing its trait, and a chest dropped where it dies. Added by RoomController as it spawns.
/// </summary>
[DisallowMultipleComponent]
public class EliteEnemy : MonoBehaviour
{
    public const float HealthMultiplier = 2.5f;
    public const float ExperienceMultiplier = 3f;
    /// <summary>A Shielded elite shrugs off ball hits slower than this (u/s).</summary>
    public const float ShieldSpeed = 8f;
    public const float SwiftSpeed = 1.4f;
    public const float SwiftTelegraph = 0.7f;
    /// <summary>A Leech heals this share of its max HP each time it hurts the ball.</summary>
    public const float LeechHeal = 0.2f;

    private static readonly Color GoldTint = new Color32(0xfb, 0xf2, 0x36, 0xff);

    public EliteTrait Trait { get; private set; }
    /// <summary>The enemy's HP before the elite boost (its copies get half of this).</summary>
    public float BaseHealth { get; private set; }
    public string KindName { get; private set; }

    private HealthController health;
    private GameObject prefab;
    private RoomController room;
    private Transform parent;
    private SpriteRenderer marker;
    private float markerHeight;
    private float shieldSparkAt;
    private bool dead;

    /// <summary>Turn a freshly spawned enemy into an elite with <paramref name="trait"/>.</summary>
    public static EliteEnemy Make(GameObject enemy, GameObject sourcePrefab, EliteTrait trait, RoomController owner, Transform props)
    {
        if (trait == EliteTrait.None || enemy == null)
        {
            return null;
        }

        if (!enemy.TryGetComponent(out HealthController health))
        {
            return null;
        }

        EliteEnemy elite = enemy.AddComponent<EliteEnemy>();
        elite.Trait = trait;
        elite.health = health;
        elite.prefab = sourcePrefab;
        elite.room = owner;
        elite.parent = props;
        elite.KindName = NameOf(enemy);
        elite.BaseHealth = health.MaximumHealth;
        health.IncreaseMaximumHealth(health.MaximumHealth * (HealthMultiplier - 1f));
        health.OnDeath.AddListener(elite.HandleDeath);

        if (enemy.TryGetComponent(out DamageFlash flash))
        {
            flash.SetEliteTint(GoldTint, 0.4f);
        }

        if (trait == EliteTrait.Swift)
        {
            EnemyStatus.Of(health).BaseSpeed = SwiftSpeed;
        }

        elite.BuildMarker();
        return elite;
    }

    /// <summary>Which traits suit an enemy: none for the Umbrella Caddie and the Marshal, Splitter only for tees and gophers, Leech not for ball machines, magpies, mowers and sweepers, Shielded not for a Rake Knight or a Robo-Mower (it'd be blocked from every side).</summary>
    public static bool Allows(GameObject prefab, EliteTrait trait)
    {
        if (prefab == null || prefab.GetComponent<UmbrellaCaddie>() != null || prefab.GetComponent<Marshal>() != null)
        {
            return false;
        }

        bool walker = prefab.GetComponent<TeeEnemy>() != null || prefab.GetComponent<Gopher>() != null;
        switch (trait)
        {
            case EliteTrait.Splitter: return walker;
            case EliteTrait.Shielded: return prefab.GetComponent<FrontGuard>() == null;
            case EliteTrait.Leech: return walker || prefab.GetComponent<Penguin>() != null || prefab.GetComponent<AngryGoose>() != null || prefab.GetComponent<RakeKnight>() != null || prefab.GetComponent<WindFlag>() != null || prefab.GetComponent<LaserFlag>() != null;
            case EliteTrait.None: return false;
            default: return true;
        }
    }

    public static string NameOf(GameObject enemy)
    {
        if (enemy.GetComponent<FrostTee>() != null) return "FROST TEE";
        if (enemy.GetComponent<TeeEnemy>() != null) return "TEE";
        if (enemy.GetComponent<Gopher>() != null) return "GOPHER";
        if (enemy.GetComponent<AngryGoose>() != null) return "GOOSE";
        if (enemy.GetComponent<RakeKnight>() != null) return "RAKE KNIGHT";
        if (enemy.GetComponent<Magpie>() != null) return "MAGPIE";
        if (enemy.GetComponent<RoboMower>() != null) return "ROBO-MOWER";
        if (enemy.GetComponent<WindFlag>() != null) return "WIND FLAG";
        if (enemy.GetComponent<LaserFlag>() != null) return "LASER FLAG";
        if (enemy.GetComponent<BallMachine>() != null) return "BALL MACHINE";
        if (enemy.GetComponent<Snowman>() != null) return "SNOWMAN";
        if (enemy.GetComponent<Penguin>() != null) return "PENGUIN";
        if (enemy.GetComponent<CurlingSweeper>() != null) return "CURLING SWEEPER";
        return "ENEMY";
    }

    public static string Describe(EliteTrait trait)
    {
        switch (trait)
        {
            case EliteTrait.Shielded: return "SHIELDED: HIT IT HARD";
            case EliteTrait.Swift: return "SWIFT: FAST AND SNAPPY";
            case EliteTrait.Splitter: return "SPLITTER: SPLITS IN TWO";
            case EliteTrait.Volatile: return "VOLATILE: BLOWS UP WHEN BEATEN";
            case EliteTrait.Leech: return "LEECH: HEALS WHEN IT HITS YOU";
            default: return "";
        }
    }

    /// <summary>A Swift elite's wind-ups are shorter (EnemyDifficulty.TelegraphFor).</summary>
    public static float TelegraphFactor(Component enemy)
    {
        return enemy != null && enemy.TryGetComponent(out EliteEnemy elite) && elite.Trait == EliteTrait.Swift ? SwiftTelegraph : 1f;
    }

    /// <summary>
    /// Does a Shielded elite shrug off a ball hit at <paramref name="speed"/>? Sparks as it blocks
    /// (PlayerDamage skips the hit).
    /// </summary>
    public static bool ShieldBlocks(HealthController enemy, float speed, Vector2 point, Sprite[] sparkFrames)
    {
        if (enemy == null || !enemy.TryGetComponent(out EliteEnemy elite) || elite.Trait != EliteTrait.Shielded
            || elite.dead || speed >= ShieldSpeed)
        {
            return false;
        }

        if (Time.time >= elite.shieldSparkAt)
        {
            elite.shieldSparkAt = Time.time + 0.25f;
            SpriteFx.Spawn(sparkFrames, point, 24f, "Ability", 5);

            GameFeel.Shake(0.08f);
            elite.PopMarker();
        }

        return true;
    }

    /// <summary>A Leech elite heals when <paramref name="attacker"/> (any part of it) hurts the ball.</summary>
    public static void Leech(Component attacker, float damage)
    {
        if (attacker == null || damage <= 0f)
        {
            return;
        }

        EliteEnemy elite = attacker.GetComponentInParent<EliteEnemy>();
        if (elite == null || elite.Trait != EliteTrait.Leech || elite.dead || elite.health == null)
        {
            return;
        }

        if (elite.health.AddHealth(elite.health.MaximumHealth * LeechHeal) > 0f)
        {
            elite.PopMarker();
        }
    }

    private void HandleDeath()
    {
        if (dead)
        {
            return;
        }

        dead = true;
        RunState.RecordEliteKilled();
        Vector2 position = transform.position;

        ExperienceController experience = FindAnyObjectByType<ExperienceController>();
        float reward = ExperienceReward();
        if (experience != null && reward > 0f)
        {
            experience.AddExperience(reward * (ExperienceMultiplier - 1f)); // the enemy pays the first 1x itself
        }

        Vector2 chestAt = room != null ? room.NearestFreeCell(position) : position;
        switch (Trait)
        {
            case EliteTrait.Splitter:
                if (room != null && prefab != null)
                {
                    room.SpawnSplit(prefab, position, BaseHealth * 0.5f, 2);
                }

                RewardPickup.SpawnChest(chestAt, parent, room);
                break;

            case EliteTrait.Volatile:
                VolatileBlast.Create(position, parent, room, chestAt); // drops the chest once it has blown
                break;

            default:
                RewardPickup.SpawnChest(chestAt, parent, room);
                break;
        }

        if (marker != null)
        {
            Destroy(marker.gameObject);
        }
    }

    private float ExperienceReward()
    {
        if (TryGetComponent(out TeeEnemy tee)) return tee.ExperienceReward;
        if (TryGetComponent(out Gopher gopher)) return gopher.ExperienceReward;
        if (TryGetComponent(out AngryGoose goose)) return goose.ExperienceReward;
        if (TryGetComponent(out RakeKnight knight)) return knight.ExperienceReward;
        if (TryGetComponent(out Magpie magpie)) return magpie.ExperienceReward;
        if (TryGetComponent(out RoboMower mower)) return mower.ExperienceReward;
        if (TryGetComponent(out Penguin penguin)) return penguin.ExperienceReward;
        if (TryGetComponent(out CurlingSweeper sweeper)) return sweeper.ExperienceReward;
        if (TryGetComponent(out PlantedEnemy planted)) return planted.ExperienceReward;
        return 0f;
    }

    /// <summary>The trait icon floating over the elite's head (its own object: tees turn, the marker doesn't).</summary>
    private void BuildMarker()
    {
        HudArt art = HudArt.Default;
        Sprite icon = art.Find("Elite_" + Trait);
        if (icon == null)
        {
            return;
        }

        GameObject go = new GameObject($"Elite Marker ({Trait})");
        go.transform.SetParent(parent, false);
        marker = go.AddComponent<SpriteRenderer>();
        marker.sprite = icon;
        marker.sortingLayerName = "Enemy";
        marker.sortingOrder = 30;

        float top = 0.5f;
        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>())
        {
            top = Mathf.Max(top, sr.bounds.max.y - transform.position.y);
        }

        markerHeight = Mathf.Clamp(top + 0.25f, 0.7f, 2.4f);
        LateUpdate();
    }

    private float pop = 1f;

    private void PopMarker() => pop = 0f;

    private void LateUpdate()
    {
        if (marker == null)
        {
            return;
        }

        pop = Mathf.Min(1f, pop + Time.deltaTime / 0.25f);
        float bob = Mathf.Round(Mathf.Sin(Time.time * 3f) * 1.5f) / 16f;
        marker.transform.position = transform.position + new Vector3(0f, markerHeight + bob, 0f);
        marker.transform.localScale = Vector3.one * (1f + 0.4f * Mathf.Sin(pop * Mathf.PI));
        marker.enabled = gameObject.activeInHierarchy;
    }

    private void OnDestroy()
    {
        if (marker != null)
        {
            Destroy(marker.gameObject);
        }
    }
}
