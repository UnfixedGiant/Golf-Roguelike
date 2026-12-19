using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The level-up choice: blessing cards shown on the shared ChoiceScreen, the same cards the favors
/// use. LevelTrigger asks for a level-up; this deals the cards (random blessings from
/// BallAbilities.OfferPool, Second Wind when there are none), shows them with Reroll / Banish /
/// Skip, pauses the game until one is picked and then raises OnOptionChosen. Each card rolls a
/// rarity as it's dealt (Rarity.Roll): Rare and Epic cards add 2 or 3 levels.
/// </summary>
public class LevelUpUI : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The old in-scene card panel. Kept hidden: the cards are drawn by ChoiceScreen now.")]
    [SerializeField] private GameObject levelUpPanel;

    [Header("Fallback")]
    [Tooltip("Healing offered when every blessing slot is full and maxed out.")]
    [SerializeField] private float secondWindHeal = 25f;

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
        /// <summary>The blessing it gains or upgrades (null for Second Wind).</summary>
        public AbilityDefinition blessing;
        public CardRarity rarity;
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
        List<LevelUpOption> hand = Deal(count, null);

        ChoiceScreen.HandActions actions = new ChoiceScreen.HandActions
        {
            Reroll = () =>
            {
                hand = Deal(count, Shown(hand));
                return Cards(hand);
            },
            CanReroll = () =>
            {
                HashSet<AbilityDefinition> shown = Shown(hand);
                return ball != null && ball.OfferPool().Exists(b => !shown.Contains(b));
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
            : $"CHOOSE A BLESSING   {owned}/{BallAbilities.MaxBlessings}";

        if (titleOverride != null)
        {
            title = titleOverride;
        }

        if (subtitleOverride != null)
        {
            subtitle = subtitleOverride;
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
    /// old ones). With nothing at all to offer, Second Wind stands in.
    /// </summary>
    private List<LevelUpOption> Deal(int count, HashSet<AbilityDefinition> avoid)
    {
        List<AbilityDefinition> fresh = ball != null ? ball.OfferPool() : new List<AbilityDefinition>();
        List<AbilityDefinition> seen = new List<AbilityDefinition>();
        if (avoid != null)
        {
            seen = fresh.FindAll(avoid.Contains);
            fresh.RemoveAll(avoid.Contains);
        }

        List<LevelUpOption> options = new List<LevelUpOption>();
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
    /// The card for gaining or upgrading a blessing. The rarity is lowered to what the blessing has
    /// levels left for (a Rare card on a level 4 of 5 blessing is a Common one).
    /// </summary>
    public LevelUpOption BlessingOption(AbilityDefinition blessing, CardRarity rarity = CardRarity.Common)
    {
        int level = ball.GetLevel(blessing);
        rarity = Rarity.FitBlessing(rarity, blessing.MaxLevel - level);
        int gain = Rarity.BlessingLevels(rarity);
        Sprite icon = blessing.Icon != null ? blessing.Icon : CardStyle.FindIcon("Icon_" + blessing.name);

        return new LevelUpOption
        {
            card = new ChoiceScreen.Card(blessing.DisplayName, blessing.CardText(level, gain), null,
                                         AbilityDefinition.ElementColor(blessing.Element))
            {
                Icon = icon,
                Tag = blessing.CardTag(),
                Level = level,
                MaxLevel = blessing.MaxLevel,
                Rarity = rarity,
                Gain = gain,
            },
            onSelected = () => ball.Upgrade(blessing, gain),
            blessing = blessing,
            rarity = rarity,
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
