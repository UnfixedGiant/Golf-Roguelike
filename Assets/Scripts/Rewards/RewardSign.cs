using UnityEngine;

/// <summary>
/// A small board on the wall beside a side room's doorway, showing the room's reward icon, so you
/// can see what it pays before going in. Fades once the reward is collected.
/// </summary>
public class RewardSign : MonoBehaviour
{
    private SpriteRenderer board;
    private SpriteRenderer icon;
    private float fade = -1f;

    public static RewardSign Create(Transform parent, Vector2 cellCentre, RewardKind kind)
    {
        HudArt art = HudArt.Default;
        Sprite boardSprite = art != null ? art.Find("RewardSign") : null;
        Sprite iconSprite = RoomRewards.Icon(kind);
        if (boardSprite == null || iconSprite == null)
        {
            return null;
        }

        GameObject go = new GameObject($"Reward Sign ({kind})");
        go.transform.SetParent(parent, false);
        // The post stands near the bottom of the wall cell; the board rises over it.
        go.transform.position = cellCentre + new Vector2(0f, -0.4f);
        RewardSign sign = go.AddComponent<RewardSign>();
        sign.board = go.AddComponent<SpriteRenderer>();
        sign.board.sprite = boardSprite;
        ObstacleUtil.SortOnGround(sign.board, 4);

        GameObject iconGo = new GameObject("Icon");
        iconGo.transform.SetParent(go.transform, false);
        // Board centre: art rows 2..13 of 20, pivot 2 px up from the bottom.
        iconGo.transform.localPosition = new Vector3(0f, (20f - 7.5f - 2f) / 16f, 0f);
        sign.icon = iconGo.AddComponent<SpriteRenderer>();
        sign.icon.sprite = iconSprite;
        ObstacleUtil.SortOnGround(sign.icon, 5);
        return sign;
    }

    public void Fade()
    {
        if (fade < 0f)
        {
            fade = 0f;
        }
    }

    private void Update()
    {
        if (fade < 0f || fade >= 1f)
        {
            return;
        }

        fade = Mathf.Min(1f, fade + Time.deltaTime / 0.5f);
        Color c = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0.35f, fade));
        icon.color = c;
        board.color = new Color(0.75f, 0.75f, 0.75f, 1f);
    }
}
