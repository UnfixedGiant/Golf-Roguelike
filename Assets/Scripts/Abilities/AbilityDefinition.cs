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
    Void,       // gravity, marks and teleporting (Phase 11: colour only so far, no blessings yet)
    Pro,        // golf craft: how the ball is hit and scored
}

/// <summary>What a blessing adds when the ball is sunk (AbilityDefinition.OnHoleSunk).</summary>
public struct SinkBonus
{
    public int Gold;
    public float Heal;
}

/// <summary>
/// What a blessing does, whatever its element. Blessings of one family are counterparts in
/// different elements (Frost Trail, Fire Trail, Static Trail, Blood Trail), and a run can own only
/// one of each family. None marks a one-of-a-kind blessing that goes with anything.
/// Stored as a number in the assets: only add new values at the end.
/// </summary>
public enum BlessingFamily
{
    None,
    Trail,      // ground left behind a moving ball
    Orbit,      // things circling the ball
    BankShot,   // hitting a wall
    Impact,     // the ball hitting an enemy
    Volley,     // timed projectiles thrown at enemies
    Strike,     // timed blows from the sky
    Circle,     // timed circles on the ground under the ball
    OnKill,     // enemy deaths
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
///
/// Evolutions (Phase 7c): once a blessing reaches its max level, the next hand offers its
/// evolution, a stronger version with its own name (Infernal Spinner becomes Ring of Fire). An
/// evolved blessing sits at <see cref="EvolvedLevel"/> (max level + 1): hooks get that level, so the
/// level formulas carry on one step, and <see cref="IsEvolved"/> switches on the new behaviour.
/// </summary>
public abstract class AbilityDefinition : ScriptableObject
{
    [Header("Card")]
    [SerializeField] private string displayName = "Blessing";
    [SerializeField] private BlessingElement element;
    [Tooltip("Counterparts share a family; a run can own only one blessing of each family (None: no limit).")]
    [SerializeField] private BlessingFamily family;
    [Tooltip("What the blessing does, shown on the card the first time it is offered.")]
    [SerializeField, TextArea(2, 4)] private string summary;
    [Tooltip("Optional card icon (not drawn by the level-up cards yet).")]
    [SerializeField] private Sprite icon;
    [SerializeField, Min(1)] private int maxLevel = 5;

    [Header("Evolution")]
    [Tooltip("The evolved blessing's name. Empty: this blessing doesn't evolve.")]
    [SerializeField] private string evolvedName;
    [Tooltip("What the evolution does, shown on its card.")]
    [SerializeField, TextArea(2, 4)] private string evolvedSummary;
    [Tooltip("Optional evolved icon; otherwise Icon_<asset name>Evo from CardStyle, then the normal icon.")]
    [SerializeField] private Sprite evolvedIcon;

    public string DisplayName => displayName;
    public BlessingElement Element => element;
    public BlessingFamily Family => family;
    public string Summary => summary;
    public Sprite Icon => icon;
    public int MaxLevel => maxLevel;

    public bool HasEvolution => !string.IsNullOrEmpty(evolvedName);
    public string EvolvedName => evolvedName;
    public string EvolvedSummary => evolvedSummary;
    /// <summary>The level an evolved blessing sits at: one past the max.</summary>
    public int EvolvedLevel => maxLevel + 1;

    /// <summary>Is <paramref name="level"/> the evolved form?</summary>
    public bool IsEvolved(int level) => level > maxLevel;

    /// <summary>The name to show at <paramref name="level"/>: the evolved name once evolved.</summary>
    public string NameAt(int level) => IsEvolved(level) && HasEvolution ? evolvedName : displayName;

    /// <summary>The card icon at <paramref name="level"/> (the evolved icon once evolved, if there is one).</summary>
    public Sprite IconAt(int level)
    {
        if (IsEvolved(level))
        {
            Sprite evo = evolvedIcon != null ? evolvedIcon : CardStyle.FindIcon("Icon_" + name + "Evo");
            if (evo != null)
            {
                return evo;
            }
        }

        return icon != null ? icon : CardStyle.FindIcon("Icon_" + name);
    }

    public static Color ElementColor(BlessingElement element)
    {
        switch (element)
        {
            case BlessingElement.Fire: return ChoiceScreen.Orange;
            case BlessingElement.Winter: return ChoiceScreen.Ice;
            case BlessingElement.Blood: return ChoiceScreen.Bad;
            case BlessingElement.Holy: return ChoiceScreen.Cream;
            case BlessingElement.Weapon: return ChoiceScreen.Steel;
            case BlessingElement.Void: return ChoiceScreen.Violet;
            case BlessingElement.Pro: return ChoiceScreen.Green;
            default: return ChoiceScreen.Gold;
        }
    }

    /// <summary>The family's name on cards ("Trail", "Bank Shot"), or null for None.</summary>
    public static string FamilyName(BlessingFamily family)
    {
        switch (family)
        {
            case BlessingFamily.None: return null;
            case BlessingFamily.BankShot: return "Bank Shot";
            case BlessingFamily.OnKill: return "On-Kill";
            default: return family.ToString();
        }
    }

    /// <summary>The card's tag: "WINTER TRAIL", or "WINTER BLESSING" for a one-of-a-kind blessing.</summary>
    public string CardTag()
    {
        string kind = FamilyName(family);
        return element.ToString().ToUpperInvariant() + " " + (kind != null ? kind.ToUpperInvariant() : "BLESSING");
    }

    /// <summary>The evolution card's tag: "FIRE EVOLUTION".</summary>
    public string EvolutionTag() => element.ToString().ToUpperInvariant() + " EVOLUTION";

    /// <summary>
    /// Card body for a blessing at <paramref name="currentLevel"/> (0 = not owned yet) that the card
    /// raises by <paramref name="gain"/> levels (always 1 since 2026-12-20; Rare and Epic cards add damage instead): the summary for a
    /// new blessing, otherwise what the levels change.
    /// </summary>
    public string CardText(int currentLevel, int gain = 1)
    {
        if (currentLevel <= 0)
        {
            string kind = FamilyName(family);
            string text = kind == null ? summary : $"{summary}\n<size=80%><color=#9badb7>Only one {kind} per run</color></size>";
            return gain > 1 ? $"{text}\n<size=80%><color=#cbdbfc>Starts at level {gain}</color></size>" : text;
        }

        return UpgradeText(currentLevel, Mathf.Min(maxLevel, currentLevel + Mathf.Max(1, gain)));
    }

    /// <summary>What going from <paramref name="level"/> to <paramref name="next"/> changes, e.g. "Damage 14 > 18".</summary>
    protected abstract string UpgradeText(int level, int next);

    /// <summary>"Label a > b unit", e.g. "Freeze 1.2 > 1.6 sec". The unit is written once, at the end.</summary>
    protected static string Change(string label, float from, float to, string format = "0", string unit = "")
    {
        return $"{label} {from.ToString(format)} > {to.ToString(format)}{unit}";
    }

    /// <summary>What a Rare or Epic card's bonus raises, for its card line ("+25% damage"; Eagle Eye: "gold").</summary>
    public virtual string BonusNoun => "damage";

    // ------------------------------------------------------------------ hooks

    /// <summary>
    /// Scales the damage of the ball's own hit on <paramref name="enemy"/> (Pro blessings). Asked before
    /// the hit, sometimes without one following (does the ball win this touch?), so it must not change
    /// anything: use up a one-off bonus in OnEnemyHit.
    /// </summary>
    public virtual float BallHitMultiplier(BallAbilities owner, int level, HealthController enemy) => 1f;

    /// <summary>The ball was sunk in <paramref name="strokes"/> on a par <paramref name="par"/> hole: extra gold and healing.</summary>
    public virtual SinkBonus OnHoleSunk(BallAbilities owner, int level, int strokes, int par) => default;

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
