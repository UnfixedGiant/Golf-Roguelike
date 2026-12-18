using System.Collections;
using UnityEngine;

/// <summary>
/// The level-up choice: blessing cards shown on the shared ChoiceScreen, the same cards the favors
/// use. LevelTrigger builds the options; this shows them, pauses the game until one is picked and
/// then raises OnOptionChosen.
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

    public void ShowLevelUpUI(LevelUpOption[] options)
    {
        if (options == null || options.Length == 0)
        {
            return;
        }

        IsOpen = true;
        StartCoroutine(Run(options));
    }

    private IEnumerator Run(LevelUpOption[] options)
    {
        ChoiceScreen screen = ChoiceScreen.Shared;
        while (screen.IsOpen)
        {
            yield return null; // another choice (favors) is up: show the level-up right after it
        }

        ChoiceScreen.Card[] cards = new ChoiceScreen.Card[options.Length];
        for (int i = 0; i < options.Length; i++)
        {
            cards[i] = options[i].card;
        }

        int owned = ball != null ? ball.Owned.Count : 0;
        string title = experience != null ? $"LEVEL {experience.CurrentLevel}" : "LEVEL UP";
        string subtitle = owned >= BallAbilities.MaxBlessings
            ? "UPGRADE A BLESSING"
            : $"CHOOSE A BLESSING   {owned}/{BallAbilities.MaxBlessings}";

        int picked = 0;
        yield return screen.Choose(title, subtitle, cards, i => picked = i);

        options[picked].onSelected?.Invoke();
        IsOpen = false;
        OnOptionChosen?.Invoke();
    }

    /// <summary>The card for gaining or upgrading a blessing.</summary>
    public LevelUpOption BlessingOption(AbilityDefinition blessing)
    {
        int level = ball.GetLevel(blessing);
        Sprite icon = blessing.Icon != null ? blessing.Icon : CardStyle.FindIcon("Icon_" + blessing.name);

        return new LevelUpOption
        {
            card = new ChoiceScreen.Card(blessing.DisplayName, blessing.CardText(level), null,
                                         AbilityDefinition.ElementColor(blessing.Element))
            {
                Icon = icon,
                Tag = blessing.Element.ToString().ToUpperInvariant() + " BLESSING",
                Level = level,
                MaxLevel = blessing.MaxLevel,
            },
            onSelected = () => ball.Upgrade(blessing),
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
