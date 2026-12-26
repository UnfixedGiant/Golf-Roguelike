using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hands out what a run finds: side-room rewards and elite chests as they're rolled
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
            yield return Grant(pickup.Kind, pickup.Boss);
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

    public IEnumerator Grant(RewardKind kind, bool bossChest = false)
    {
        flows++;
        try
        {
            switch (kind)
            {
                case RewardKind.Gold:
                {
                    int amount = RoomRewards.GoldAmount * (bonusHole() ? 2 : 1);
                    int gold = RunState.AddGold(amount, GoldSource.SideRooms);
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
                    yield return FavorHand("A SIDE ROOM'S REWARD");
                    break;

                case RewardKind.Chest:
                    yield return OpenChest(bossChest ? HandSize : MetaUpgrades.ChestChoices);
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

    /// <summary>
    /// A hand of favors (after every hole, and as rewards), with Reroll / Banish / Skip. The clipboard's green
    /// strip says where it comes from: a hole with its par, strokes and score, or just <paramref name="from"/>.
    /// </summary>
    public IEnumerator FavorHand(string from, string card = "", string score = "")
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
        yield return screens.Choose("CHOOSE A FAVOR", null, Cards(), i => picked = i, actions, new[] { from, card, score });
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

    /// <summary>
    /// A chest: always gold, and a relic the run doesn't own yet, to take, reroll or skip. A boss's chest offers 1 of
    /// 3 (<paramref name="choices"/>), any other 1 of 2 with a Scouting Report, or as many as are left. Once every relic is owned it's just the gold.
    /// </summary>
    public IEnumerator OpenChest(int choices)
    {
        yield return WaitForScreen(false);
        RunState.RecordChestOpened();
        string gold = $"+{RunState.AddGold(ChestGold, GoldSource.Chests)} GOLD";
        List<Relic> offer = Relics.Offer(choices);
        if (offer.Count == 0)
        {
            Callout("CHEST!", gold);
            yield break;
        }

        int picked = -1;
        yield return screens.Choose("CHEST!", gold + (offer.Count > 1 ? $"   AND 1 OF {offer.Count} RELICS" : "   AND A RELIC"),
                                    offer.ConvertAll(Relics.Card), i => picked = i,
                                    new ChoiceScreen.HandActions
                                    {
                                        Reroll = () => (offer = Relics.Offer(choices, offer)).ConvertAll(Relics.Card),
                                        CanReroll = () => Relics.Pool().Exists(relic => !offer.Contains(relic)),
                                    });
        if (picked >= 0)
        {
            RelicEffects.Active.Gain(offer[picked]);
        }
    }

    /// <summary>After the hole 9 boss: 1 of 3 upgrades for the run's club, kept until the run ends. It can't be skipped.</summary>
    public IEnumerator ClubFitting()
    {
        yield return WaitForScreen();
        ClubUpgrade[] offer = ClubUpgrades.For(ball.Club);
        yield return screens.Choose("CLUB FITTING", $"PICK AN UPGRADE FOR YOUR {Clubs.Name(ball.Club).ToUpperInvariant()}",
                                    Array.ConvertAll(offer, upgrade => ClubUpgrades.Card(upgrade, ball.Club)),
                                    i => RunState.ClubUpgrade = offer[i]);
    }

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

        CaddieShackStock stock = new CaddieShackStock(this, health, RunState.ShackVisits, midHole);
        RunState.RecordShackVisit();
        yield return ShopScreen.Run(font, stock);

        if (midHole)
        {
            Time.timeScale = GameFeel.NormalScale;
        }

        if (froze && ball != null)
        {
            ball.SetFrozen(false);
        }
    }
}
