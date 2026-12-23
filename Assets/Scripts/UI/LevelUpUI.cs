using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The level-up choice: blessing cards shown on the shared ChoiceScreen, the same cards the favors
/// use. LevelTrigger asks for a level-up; this deals the cards (random blessings from
/// BallAbilities.OfferPool, Second Wind when there are none), shows them with Reroll / Banish /
/// Skip, pauses the game until one is picked and then raises OnOptionChosen. Each card rolls a
/// rarity as it's dealt (Rarity.Roll): Rare and Epic cards add 2 or 3 levels.
/// While a blessing is maxed and can evolve, every hand leads with one evolution card. On a level-up, one card may
/// turn into a legendary blessing the run qualifies for (BallAbilities.LegendaryPool).
/// </summary>
public class LevelUpUI : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The old in-scene card panel. Kept hidden: the cards are drawn by ChoiceScreen now.")]
    [SerializeField] private GameObject levelUpPanel;

    [Header("Fallback")]
    [Tooltip("Healing offered when every blessing slot is full and maxed out.")]
    [SerializeField] private float secondWindHeal = 25f;

    private const float LegendaryChance = 0.15f; // per hand dealt on a level-up

    private BallAbilities ball;
    private ExperienceController experience;

    /// <summary>True from the moment options are handed over until one is picked.</summary>
    public bool IsOpen { get; private set; }

    // Raised after the player picks an option and the cards close.
    public event System.Action OnOptionChosen;

    public struct LevelUpOption
    {
        public ChoiceScreen.Card card;
        public System.Action onSelected;
        /// <summary>The blessing it gains, upgrades or evolves (null for Second Wind).</summary>
        public AbilityDefinition blessing;
        public CardRarity rarity;
        /// <summary>The card evolves <see cref="blessing"/> instead of levelling it.</summary>
        public bool evolution;
    }

    private void Awake()
    {
        ball = FindObjectOfType<BallAbilities>();
        experience = FindObjectOfType<ExperienceController>();
        if (levelUpPanel != null)
        {
            levelUpPanel.SetActive(false);
        }
    }

    /// <summary>Deal <paramref name="count"/> cards and show them (after any choice already open).</summary>
    public void ShowLevelUp(int count)
    {
        IsOpen = true;
        StartCoroutine(Run(count, null, null));
    }

    /// <summary>
    /// A hand of blessing cards that isn't a level-up (a side room's reward, the Caddie Shack):
    /// the same cards and actions under another title. A null subtitle shows the slot count.
    /// </summary>
    public void ShowHand(int count, string title, string subtitle)
    {
        IsOpen = true;
        StartCoroutine(Run(count, title, subtitle));
    }

    private IEnumerator Run(int count, string titleOverride, string subtitleOverride)
    {
        ChoiceScreen screen = ChoiceScreen.Shared;
        while (screen.IsOpen)
        {
            yield return null; // another choice (favors) is up: show the level-up right after it
        }

        // Dealt once the screen is free: a favor picked meanwhile may have changed nothing here,
        // but a level-up queued behind another one must see that one's pick.
        bool levelUp = titleOverride == null;
        List<LevelUpOption> hand = Deal(count, null, levelUp);

        ChoiceScreen.HandActions actions = new ChoiceScreen.HandActions
        {
            Reroll = () =>
            {
                hand = Deal(count, Shown(hand), levelUp);
                return Cards(hand);
            },
            CanReroll = () =>
            {
                HashSet<AbilityDefinition> shown = Shown(hand);
                return ball != null && (ball.OfferPool().Exists(b => !shown.Contains(b)) ||
                                        ball.EvolvePool().Exists(b => !shown.Contains(b)));
            },
            // The banished card isn't replaced: the hand shrinks until a reroll deals a full one again.
            Banish = i =>
            {
                RunState.Banish(hand[i].blessing);
                if (hand.Count > 1)
                {
                    hand.RemoveAt(i);
                    return null;
                }

                hand[i] = SecondWindOption(); // nothing left at all
                return hand[i].card;
            },
        };

        int owned = ball != null ? ball.Owned.Count : 0;
        string title = experience != null ? $"LEVEL {experience.CurrentLevel}" : "LEVEL UP";
        string subtitle = owned >= BallAbilities.MaxBlessings
            ? "UPGRADE A BLESSING"
            : $"CHOOSE A BLESSING   {owned}/{BallAbilities.MaxBlessings}   ELEMENTS {(ball != null ? ball.ElementCount : 0)}/{BallAbilities.MaxElements}";

        if (titleOverride != null)
        {
            title = titleOverride;
        }

        if (subtitleOverride != null)
        {
            subtitle = subtitleOverride;
        }

        if (hand.Exists(option => option.evolution))
        {
            subtitle = "A BLESSING CAN EVOLVE!";
        }

        if (hand.Exists(option => option.blessing != null && option.blessing.IsLegendary))
        {
            subtitle = "A LEGENDARY BLESSING!";
        }

        int picked = 0;
        yield return screen.Choose(title, subtitle, Cards(hand), i => picked = i, actions);

        if (picked >= 0 && picked < hand.Count)
        {
            hand[picked].onSelected?.Invoke();
        }

        IsOpen = false;
        OnOptionChosen?.Invoke();
    }

    /// <summary>
    /// Up to <paramref name="count"/> random blessings the ball can gain or upgrade, preferring ones
    /// not in <paramref name="avoid"/> (a reroll shows new cards where it can, then tops up with the
    /// old ones). With nothing at all to offer, Second Wind stands in. On a <paramref name="levelUp"/> the last card
    /// may become a legendary; it never takes an evolution's place.
    /// </summary>
    private List<LevelUpOption> Deal(int count, HashSet<AbilityDefinition> avoid, bool levelUp)
    {
        List<LevelUpOption> options = new List<LevelUpOption>();

        // A blessing ready to evolve always leads the hand (one per hand; a reroll shows another if
        // there is one). Maxed blessings aren't in the offer pool, so it can't show up twice.
        List<AbilityDefinition> evolvable = ball != null ? ball.EvolvePool() : new List<AbilityDefinition>();
        if (evolvable.Count > 0)
        {
            List<AbilityDefinition> unseen = avoid != null ? evolvable.FindAll(b => !avoid.Contains(b)) : evolvable;
            List<AbilityDefinition> from = unseen.Count > 0 ? unseen : evolvable;
            options.Add(EvolutionOption(from[Random.Range(0, from.Count)]));
        }

        List<AbilityDefinition> fresh = ball != null ? ball.OfferPool() : new List<AbilityDefinition>();
        List<AbilityDefinition> seen = new List<AbilityDefinition>();
        if (avoid != null)
        {
            seen = fresh.FindAll(avoid.Contains);
            fresh.RemoveAll(avoid.Contains);
        }

        foreach (List<AbilityDefinition> pool in new[] { fresh, seen })
        {
            while (options.Count < count && pool.Count > 0)
            {
                int index = Random.Range(0, pool.Count);
                options.Add(BlessingOption(pool[index], Rarity.Roll()));
                pool.RemoveAt(index);
            }
        }

        if (options.Count == 0)
        {
            options.Add(SecondWindOption());
        }

        List<AbilityDefinition> legends = levelUp && ball != null ? ball.LegendaryPool() : new List<AbilityDefinition>();
        if (legends.Count > 0 && Random.value < LegendaryChance)
        {
            if (options.Count >= count && !options[options.Count - 1].evolution)
            {
                options.RemoveAt(options.Count - 1);
            }

            options.Add(LegendaryOption(legends[Random.Range(0, legends.Count)]));
        }

        return options;
    }

    private static HashSet<AbilityDefinition> Shown(List<LevelUpOption> hand)
    {
        HashSet<AbilityDefinition> shown = new HashSet<AbilityDefinition>();
        foreach (LevelUpOption option in hand)
        {
            if (option.blessing != null)
            {
                shown.Add(option.blessing);
            }
        }

        return shown;
    }

    private static List<ChoiceScreen.Card> Cards(List<LevelUpOption> hand)
    {
        return hand.ConvertAll(option => option.card);
    }

    /// <summary>
    /// The card for gaining or upgrading a blessing: always one level. A Rare or Epic card also adds
    /// +25% or +50% to the blessing's damage for the rest of the run (shown in the rarity's colour).
    /// </summary>
    public LevelUpOption BlessingOption(AbilityDefinition blessing, CardRarity rarity = CardRarity.Common)
    {
        int level = ball.GetLevel(blessing);
        const int gain = 1;
        Sprite icon = blessing.IconAt(level);
        string body = blessing.CardText(level, gain);
        if (level == 0 && ball.CountOf(blessing.Element) == 0)
        {
            body += $"\n<size=80%><color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Gold)}>New element: {ball.ElementCount + 1} of {BallAbilities.MaxElements}</color></size>";
        }

        string bonus = Rarity.BlessingBonusText(rarity, blessing.BonusNoun);
        if (bonus != null)
        {
            float now = RunState.BlessingBonus(blessing);
            if (now > 0f)
            {
                bonus += $" (+{now * 100f:0}% > +{(now + Rarity.BlessingBonus(rarity)) * 100f:0}%)";
            }

            body += $"\n<color=#{ColorUtility.ToHtmlStringRGB(Rarity.Colour(rarity))}>{bonus}</color>";
        }

        return new LevelUpOption
        {
            card = new ChoiceScreen.Card(blessing.DisplayName, body, null,
                                         AbilityDefinition.ElementColor(blessing.Element))
            {
                Icon = icon,
                Tag = blessing.CardTag(),
                Level = level,
                MaxLevel = blessing.MaxLevel,
                Rarity = rarity,
                Gain = gain,
            },
            onSelected = () =>
            {
                if (ball.Upgrade(blessing, gain))
                {
                    RunState.AddBlessingBonus(blessing, rarity);
                }
            },
            blessing = blessing,
            rarity = rarity,
        };
    }

    /// <summary>
    /// The card that evolves a maxed blessing: the evolved name and summary, the EVOLVED card variant,
    /// and a line naming the blessing it replaces. It has no rarity and can't be banished.
    /// </summary>
    public LevelUpOption EvolutionOption(AbilityDefinition blessing)
    {
        string body = $"{blessing.EvolvedSummary}\n<size=80%><color=#9badb7>Evolves {blessing.DisplayName}</color></size>";
        return new LevelUpOption
        {
            card = new ChoiceScreen.Card(blessing.EvolvedName, body, "EVOLVE", AbilityDefinition.ElementColor(blessing.Element))
            {
                Icon = blessing.IconAt(blessing.EvolvedLevel),
                Tag = blessing.EvolutionTag(),
                Evolved = true,
            },
            onSelected = () => ball.Evolve(blessing),
            blessing = blessing,
            evolution = true,
        };
    }

    /// <summary>The card for a legendary blessing: gold whatever its element. It has no rarity and can't be banished.</summary>
    public LevelUpOption LegendaryOption(AbilityDefinition blessing)
    {
        string body = $"{blessing.Summary}\n<size=80%><color=#9badb7>One legendary per run</color></size>";
        return new LevelUpOption
        {
            card = new ChoiceScreen.Card(blessing.DisplayName, body, "LEGENDARY", ChoiceScreen.Gold)
            {
                Icon = blessing.IconAt(1),
                Tag = blessing.CardTag(),
                Fixed = true,
                Legendary = true,
            },
            onSelected = () => ball.Upgrade(blessing),
            blessing = blessing,
        };
    }

    /// <summary>Offered when there's no blessing left to gain or upgrade.</summary>
    public LevelUpOption SecondWindOption()
    {
        return new LevelUpOption
        {
            card = new ChoiceScreen.Card("Second Wind", $"Restore {secondWindHeal:0} HP", "HEAL", ChoiceScreen.Good)
            {
                Icon = CardStyle.FindIcon("Icon_SecondWind"),
                Tag = "ALL BLESSINGS MAXED",
                Fixed = true,
            },
            onSelected = () =>
            {
                if (ball != null && ball.Health != null)
                {
                    ball.Health.AddHealth(secondWindHeal);
                }
            },
        };
    }
}
