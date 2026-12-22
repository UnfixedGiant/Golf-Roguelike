using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The clubhouse's club rack (art "ClubRack" in Resources/HudArt), built like the Space Item stand: it shows the
/// equipped club, and rolling onto its mat opens a card per club. A club that isn't owned shows its pro shop price.
/// Built by Clubhouse from the map's 'C' cell.
/// </summary>
public static class ClubRack
{
    private static SpriteRenderer iconRenderer;
    private static TextMeshPro nameLabel;

    public static ShopDoor Build(Transform parent, Vector2Int matCell, Ball ball, TMP_FontAsset font)
    {
        ShopDoor door = SpaceStand.BuildStand("Club Rack", "ClubRack", "CLUBS", parent, matCell, ball, font, out iconRenderer, out nameLabel);
        Refresh(ball);
        return door;
    }

    /// <summary>Give the ball the equipped club and show it on the board (also after a visit to the pro shop).</summary>
    public static void Refresh(Ball ball)
    {
        Club club = Clubs.Equipped;
        ball.Club = club;
        if (iconRenderer == null)
        {
            return; // a clubhouse map without a rack
        }

        iconRenderer.sprite = Clubs.Icon(club);
        nameLabel.text = club.ToString().ToUpperInvariant();
        nameLabel.color = Clubs.Accent(club);
    }

    /// <summary>The pick. Saves the choice and gives it to the ball; picking a club that isn't owned changes nothing.</summary>
    public static IEnumerator ShowScreen(Ball ball)
    {
        Club equipped = Clubs.Equipped;
        List<ChoiceScreen.Card> cards = new List<ChoiceScreen.Card>();
        foreach (Club club in Clubs.All)
        {
            ShopItem item = Clubs.Item(club);
            bool locked = !ShopCatalog.IsOwned(item);
            cards.Add(new ChoiceScreen.Card(club.ToString(), Clubs.Description(club), locked ? $"{ShopCatalog.NextPrice(item)} GOLD" : club == equipped ? "EQUIPPED" : "EQUIP",
                                            locked ? ChoiceScreen.Steel : Clubs.Accent(club))
            {
                Icon = locked && HudArt.Default != null ? HudArt.Default.Find("Trophy_Lock") : Clubs.Icon(club),
                Tag = locked ? "PRO SHOP" : "CLUB",
            });
        }

        int picked = -1;
        yield return ChoiceScreen.Shared.Choose("CLUBS", "WHAT YOU HIT THE BALL WITH", cards, i => picked = i);
        if (picked >= 0)
        {
            Clubs.Equipped = Clubs.All[picked]; // does nothing if it isn't owned
            Refresh(ball);
        }
    }
}
