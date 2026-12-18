using UnityEngine;

/// <summary>Blessing families. Fire, Winter and Lightning come from the README.</summary>
public enum BlessingElement
{
    Fire,       // damage on impact
    Winter,     // freeze and slow
    Lightning,  // strikes that jump between enemies
    Blood,      // sustain and retaliation
    Holy,       // protection and healing zones
    Weapon,     // projectiles that move in different ways
}

/// <summary>
/// A blessing: an ability earned from XP level-ups. Each one is a ScriptableObject asset in
/// Resources/Blessings, so a new blessing is a new subclass plus an asset; nothing else has to
/// list it. The asset holds the tuning and the card text, and the subclass reacts to what the
/// ball does through the hooks below.
///
/// Assets are shared by every run, so they must stay stateless. A blessing that needs to
/// remember something (orbiting embers, a trail, a cooldown) keeps it on the ball: as a component
/// added in OnLevelChanged, or through BallAbilities.TryUseCooldown.
/// </summary>
public abstract class AbilityDefinition : ScriptableObject
{
    [Header("Card")]
    [SerializeField] private string displayName = "Blessing";
    [SerializeField] private BlessingElement element;
    [Tooltip("What the blessing does, shown on the card the first time it is offered.")]
    [SerializeField, TextArea(2, 4)] private string summary;
    [Tooltip("Optional card icon (not drawn by the level-up cards yet).")]
    [SerializeField] private Sprite icon;
    [SerializeField, Min(1)] private int maxLevel = 5;

    public string DisplayName => displayName;
    public BlessingElement Element => element;
    public string Summary => summary;
    public Sprite Icon => icon;
    public int MaxLevel => maxLevel;

    public static Color ElementColor(BlessingElement element)
    {
        switch (element)
        {
            case BlessingElement.Fire: return ChoiceScreen.Orange;
            case BlessingElement.Winter: return ChoiceScreen.Ice;
            case BlessingElement.Blood: return ChoiceScreen.Bad;
            case BlessingElement.Holy: return ChoiceScreen.Cream;
            case BlessingElement.Weapon: return ChoiceScreen.Steel;
            default: return ChoiceScreen.Gold;
        }
    }

    /// <summary>
    /// Card body for a blessing at <paramref name="currentLevel"/> (0 = not owned yet): the summary
    /// for a new blessing, otherwise what the next level changes.
    /// </summary>
    public string CardText(int currentLevel)
    {
        if (currentLevel <= 0)
        {
            return summary;
        }

        return UpgradeText(currentLevel);
    }

    /// <summary>What going from <paramref name="level"/> to level + 1 changes, e.g. "Damage 14 > 18".</summary>
    protected abstract string UpgradeText(int level);

    /// <summary>"Label a > b unit", e.g. "Freeze 1.2 > 1.6 sec". The unit is written once, at the end.</summary>
    protected static string Change(string label, float from, float to, string format = "0", string unit = "")
    {
        return $"{label} {from.ToString(format)} > {to.ToString(format)}{unit}";
    }

    // ------------------------------------------------------------------ hooks

    /// <summary>The blessing was gained (level 1) or upgraded.</summary>
    public virtual void OnLevelChanged(BallAbilities owner, int level) { }

    /// <summary>The ball hit a wall. <paramref name="impactSpeed"/> is the speed into the wall.</summary>
    public virtual void OnWallHit(BallAbilities owner, int level, Vector2 point, float impactSpeed) { }

    /// <summary>The ball's own hit damaged an enemy (ability damage never raises this).</summary>
    public virtual void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point) { }

    /// <summary>The ball came to rest.</summary>
    public virtual void OnBallStopped(BallAbilities owner, int level) { }

    /// <summary>The ball was hit. <paramref name="launch"/> is its launch velocity.</summary>
    public virtual void OnShot(BallAbilities owner, int level, Vector2 launch) { }

    /// <summary>An enemy died to the player's damage (the ball or any blessing).</summary>
    public virtual void OnEnemyKilled(BallAbilities owner, int level, HealthController enemy) { }

    /// <summary>The ball took damage.</summary>
    public virtual void OnPlayerHurt(BallAbilities owner, int level) { }

    // ------------------------------------------------------------------ timer

    /// <summary>
    /// Seconds between OnTick calls. 0 (the default) means the blessing has no timer. Timed
    /// blessings fire whether the ball is rolling or resting, so they don't depend on the player
    /// letting the ball stop.
    /// </summary>
    public virtual float TickInterval(int level) => 0f;

    /// <summary>
    /// The timer only runs while a living enemy is within this range of the ball. Between fights
    /// it waits half an interval, so a new fight gets its first tick quickly.
    /// </summary>
    public virtual float TickRange(int level) => 7f;

    /// <summary>The blessing's timer ran out. <paramref name="nearest"/> is the closest enemy in range.</summary>
    public virtual void OnTick(BallAbilities owner, int level, HealthController nearest) { }
}
