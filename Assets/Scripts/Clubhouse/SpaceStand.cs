using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The clubhouse's Space Item stand: a small board on the top wall (art "SpaceStand" in
/// Resources/HudArt) showing the equipped item's icon and name. Rolling onto its mat opens a
/// two-card pick on the shared ChoiceScreen (Bump or Stop); the pick is saved (SpaceItems.Equipped)
/// and the ball uses it straight away. Built by Clubhouse from the map's 'K' cell.
/// </summary>
public static class SpaceStand
{
    // Placement on the art, in world units from the sprite's pivot (see space_stand() in generate_art.py).
    private static readonly Vector2 HeaderCentre = new Vector2(0f, 2.5f);
    private static readonly Vector2 HeaderSize = new Vector2(2.6f, 0.4f);
    private static readonly Vector2 IconCentre = new Vector2(0f, 1.69f);
    private static readonly Vector2 NameCentre = new Vector2(0f, 1.03f);
    private static readonly Vector2 NameSize = new Vector2(2.4f, 0.34f);

    private static SpriteRenderer iconRenderer;
    private static TextMeshPro nameLabel;

    /// <summary>
    /// The stand on the wall above <paramref name="matCell"/> (its mat covers that cell). Returns the
    /// door that fires when the ball rolls onto the mat.
    /// </summary>
    public static ShopDoor Build(Transform parent, Vector2Int matCell, Ball ball, TMP_FontAsset font)
    {
        ShopDoor door = BuildStand("Space Item Stand", "SpaceStand", "CADDIE ITEM", parent, matCell, ball, font, out iconRenderer, out nameLabel);
        Refresh();
        return door;
    }

    /// <summary>A board with an icon and a name on the wall above <paramref name="matCell"/> (the club rack is one too).</summary>
    public static ShopDoor BuildStand(string name, string art, string header, Transform parent, Vector2Int matCell, Ball ball,
                                      TMP_FontAsset font, out SpriteRenderer icon, out TextMeshPro label)
    {
        float x = matCell.x + 0.5f;
        float wallEdge = matCell.y + 1f;

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector2(x, wallEdge);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = HudArt.Default != null ? HudArt.Default.Find(art) : null;
        ObstacleUtil.SortOnGround(sr, 2);

        WorldLabel.Create(go.transform, header, HeaderCentre, HeaderSize, sr, font, WorldLabel.Ink);

        GameObject iconGo = new GameObject("Icon");
        iconGo.transform.SetParent(go.transform, false);
        iconGo.transform.localPosition = IconCentre;
        icon = iconGo.AddComponent<SpriteRenderer>();
        icon.sortingLayerID = sr.sortingLayerID;
        icon.sortingOrder = sr.sortingOrder + 1;

        label = WorldLabel.Create(go.transform, "", NameCentre, NameSize, sr, font, Color.white);

        ShopDoor door = go.AddComponent<ShopDoor>();
        door.Setup(ball, new Rect(x - 0.8f, wallEdge - 1f, 1.6f, 1f));
        return door;
    }

    /// <summary>Show the equipped item on the board.</summary>
    private static void Refresh()
    {
        SpaceItem item = SpaceItems.Equipped;
        if (iconRenderer != null)
        {
            iconRenderer.sprite = SpaceItems.Icon(item);
        }

        if (nameLabel != null)
        {
            nameLabel.text = SpaceItems.Name(item).ToUpperInvariant();
            nameLabel.color = SpaceItems.Accent(item);
        }
    }

    /// <summary>The pick: one card per item, the equipped one tagged. Saves the choice and gives it to the ball.</summary>
    public static IEnumerator ShowScreen(Ball ball)
    {
        SpaceItem equipped = SpaceItems.Equipped;
        List<ChoiceScreen.Card> cards = new List<ChoiceScreen.Card>();
        foreach (SpaceItem item in SpaceItems.All)
        {
            ChoiceScreen.Card card = new ChoiceScreen.Card(SpaceItems.Name(item), SpaceItems.Description(item),
                                                           item == equipped ? "EQUIPPED" : "EQUIP", SpaceItems.Accent(item))
            {
                Icon = SpaceItems.Icon(item),
                Tag = "SPACE  -  5 S COOLDOWN",
            };
            cards.Add(card);
        }

        int picked = -1;
        yield return ChoiceScreen.Shared.Choose("CADDIE ITEM", "WHAT SPACE DOES ON THE COURSE", cards, i => picked = i);
        if (picked >= 0 && picked < SpaceItems.All.Length)
        {
            SpaceItems.Equipped = SpaceItems.All[picked];
            if (ball != null)
            {
                ball.SpaceItem = SpaceItems.All[picked];
            }

            Refresh();
        }
    }
}
