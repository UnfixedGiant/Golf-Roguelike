using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hands out what a run finds (Phase 7b): side-room rewards and elite chests as they're rolled
/// over, the favor hand after each hole, blessing hands, chest picks and the Caddie Shack.
/// Collected pickups queue up and open one at a time, each waiting for the choice screen (and any
/// level-up) to be free. Added by HoleManager at the start of a run.
/// </summary>
public class RunRewards : MonoBehaviour
{
    private const int ChestGold = 50;
    private const int HandSize = 3;

    private Ball ball;
    private HealthController health;
    private CourseHud hud;
    private LevelUpUI levelUp;
    private ChoiceScreen screens;
    private TMPro.TMP_FontAsset font;
    private int favorChoices = 3;
    private System.Func<bool> bonusHole = () => false;

    private readonly Queue<RewardPickup> queue = new Queue<RewardPickup>();
    private bool running;
    private int flows;

    /// <summary>Something is being granted, or waits to be (HoleManager waits before leaving a hole).</summary>
    public bool Busy => running || flows > 0 || queue.Count > 0;

    public void Init(Ball player, HealthController playerHealth, CourseHud courseHud, LevelUpUI levelUpUI,
                     TMPro.TMP_FontAsset hudFont, int favors, System.Func<bool> isBonusHole)
    {
        ball = player;
        health = playerHealth;
        hud = courseHud;
        levelUp = levelUpUI;
        screens = ChoiceScreen.Shared;
        font = hudFont;
        favorChoices = favors;
        bonusHole = isBonusHole ?? bonusHole;
        RewardPickup.OnCollected += HandleCollected;
    }

    private void OnDestroy()
    {
        RewardPickup.OnCollected -= HandleCollected;
    }

    private void HandleCollected(RewardPickup pickup)
    {
        queue.Enqueue(pickup);
        if (!running)
        {
            StartCoroutine(RunQueue());
        }
    }

    private IEnumerator RunQueue()
    {
        running = true;
        while (queue.Count > 0)
        {
            RewardPickup pickup = queue.Dequeue();
            yield return WaitForScreen();
            yield return Grant(pickup.Kind);
        }

        running = false;
    }

    /// <summary>The hole is over: pick up whatever was left lying around (it isn't lost), then wait for all of it.</summary>
    public IEnumerator CollectLeftovers()
    {
        foreach (RewardPickup pickup in FindObjectsOfType<RewardPickup>())
        {
            if (!pickup.Collected)
            {
                pickup.Collect();
            }
        }

        while (Busy)
        {
            yield return null;
        }
    }

    /// <summary>
    /// Wait for the choice screen and any level-up to be free. <paramref name="shop"/>: the shop too
    /// (hands bought inside the Caddie Shack open over it, so they don't wait for it).
    /// </summary>
    private IEnumerator WaitForScreen(bool shop = true)
    {
        while (ChoiceScreen.AnyOpen || (levelUp != null && levelUp.IsOpen) || (shop && ShopScreen.IsOpen))
        {
            yield return null;
        }
    }

    // ------------------------------------------------------------------ granting

    public IEnumerator Grant(RewardKind kind)
    {
        flows++;
        try
        {
            switch (kind)
            {
                case RewardKind.Gold:
                {
                    int amount = RoomRewards.GoldAmount * (bonusHole() ? 2 : 1);
                    int gold = RunState.AddGold(amount);
                    Callout("GOLD!", $"+{gold} GOLD");
                    break;
                }

                case RewardKind.Heal:
                {
                    float healed = health != null ? health.AddHealth(RoomRewards.HealAmount) : 0f;
                    Callout("HEAL!", healed > 0f ? $"+{Mathf.RoundToInt(healed)} HP" : "ALREADY AT FULL HP");
                    break;
                }

                case RewardKind.BlessingHand:
                    yield return BlessingHand("BLESSING", null);
                    break;

                case RewardKind.FavorHand:
                    yield return FavorHand("FAVOR", "A SIDE ROOM'S REWARD");
                    break;

                case RewardKind.Chest:
                    yield return OpenChest();
                    break;

                case RewardKind.CaddieShack:
                    yield return CaddieShack(true);
                    break;
            }
        }
        finally
        {
            flows--;
        }
    }

    private void Callout(string title, string subtitle)
    {
        if (hud != null)
        {
            hud.ShowCallout(title, subtitle);
        }
    }

    /// <summary>A hand of blessing cards, as on a level-up (with Reroll / Banish / Skip).</summary>
    public IEnumerator BlessingHand(string title, string subtitle)
    {
        if (levelUp == null)
        {
            yield break;
        }

        yield return WaitForScreen(false);
        levelUp.ShowHand(HandSize, title, subtitle);
        while (levelUp.IsOpen)
        {
            yield return null;
        }
    }

    /// <summary>A hand of favors (after every hole, and as rewards), with Reroll / Banish / Skip.</summary>
    public IEnumerator FavorHand(string title, string subtitle)
    {
        if (favorChoices <= 0)
        {
            yield break;
        }

        yield return WaitForScreen(false);
        int count = favorChoices + MetaUpgrades.ExtraFavorChoices; // Caddie upgrade
        List<FavorType> offer = Favors.Offer(count);
        List<CardRarity> rarities = RollRarities(offer.Count);
        List<ChoiceScreen.Card> Cards()
        {
            List<ChoiceScreen.Card> cards = new List<ChoiceScreen.Card>();
            for (int i = 0; i < offer.Count; i++)
            {
                cards.Add(Favors.Card(offer[i], ball, health, rarities[i]));
            }

            return cards;
        }

        ChoiceScreen.HandActions actions = new ChoiceScreen.HandActions
        {
            Reroll = () =>
            {
                offer = Favors.Offer(count, offer);
                rarities = RollRarities(offer.Count);
                return Cards();
            },
            CanReroll = () => Favors.Pool().Exists(type => !offer.Contains(type)),
            // The banished card isn't replaced: the hand shrinks until a reroll deals a full one again.
            Banish = i =>
            {
                RunState.Banish(offer[i]);
                if (offer.Count > 1)
                {
                    offer.RemoveAt(i);
                    rarities.RemoveAt(i);
                    return null;
                }

                offer[i] = FavorType.WaterBreak; // it was the last card
                rarities[i] = CardRarity.Common;
                return Favors.Card(offer[i], ball, health);
            },
        };

        int picked = -1;
        yield return screens.Choose(title, subtitle, Cards(), i => picked = i, actions);
        if (picked >= 0 && picked < offer.Count)
        {
            Favors.Apply(offer[picked], ball, health, rarities[picked]);
        }
    }

    private static List<CardRarity> RollRarities(int count)
    {
        List<CardRarity> rarities = new List<CardRarity>();
        for (int i = 0; i < count; i++)
        {
            rarities.Add(Rarity.Roll());
        }

        return rarities;
    }

    // ------------------------------------------------------------------ chests

    /// <summary>
    /// An elite's or an enemy boss's chest: always gold, and one random relic the run doesn't own yet, to take
    /// or skip. Once every relic is owned it's just the gold.
    /// </summary>
    public IEnumerator OpenChest()
    {
        yield return WaitForScreen(false);
        RunState.RecordChestOpened();
        string gold = $"+{RunState.AddGold(ChestGold)} GOLD";
        Relic? relic = Relics.Offer();
        if (relic == null)
        {
            Callout("CHEST!", gold);
            yield break;
        }

        int picked = -1;
        yield return screens.Choose("CHEST!", $"{gold}   AND A RELIC", new[] { Relics.Card(relic.Value) }, i => picked = i,
                                    new ChoiceScreen.HandActions());
        if (picked >= 0)
        {
            RelicEffects.Active.Gain(relic.Value);
        }
    }

    // ------------------------------------------------------------------ Caddie Shack

    /// <summary>
    /// The mid-run shop. <paramref name="midHole"/>: reached through a side room, so play is
    /// paused (and the ball held) while it's open.
    /// </summary>
    public IEnumerator CaddieShack(bool midHole)
    {
        yield return WaitForScreen();
        bool froze = false;
        if (midHole && ball != null && !ball.IsFrozen)
        {
            ball.SetFrozen(true);
            froze = true;
        }

        if (midHole)
        {
            Time.timeScale = 0f;
        }

        CaddieShackStock stock = new CaddieShackStock(this, ball, health, RunState.ShackVisits, midHole);
        RunState.RecordShackVisit();
        yield return ShopScreen.Run(font, stock);

        if (midHole)
        {
            Time.timeScale = 1f;
        }

        if (froze && ball != null)
        {
            ball.SetFrozen(false);
        }
    }
}
