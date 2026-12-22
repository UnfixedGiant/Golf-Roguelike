using UnityEngine;

/// <summary>
/// A hollow log (Forest): solid along both sides, open at the ends, so the ball can roll straight
/// through it as a shortcut. The log is drawn over the ball, which hides it while it's inside.
/// The planner treats the log as solid, so the hole never depends on going through it.
/// </summary>
public class HollowLog : MonoBehaviour
{
    /// <summary>Half the gap between the side walls (the ball's radius is 0.24).</summary>
    private const float InnerHalfWidth = 0.33f;
    private const float SideThickness = 0.14f;

    public static HollowLog Create(Transform parent, Vector2 centre, bool vertical, int length, Sprite sprite)
    {
        GameObject go = new GameObject("Hollow Log");
        go.transform.SetParent(parent, false);
        go.transform.position = centre;
        if (vertical)
        {
            go.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        }

        ObstacleUtil.MakeSolid(go, true);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = "Player";
        sr.sortingOrder = 30; // over the ball (and its hat) while it rolls through

        float along = length - 0.1f;
        foreach (float side in new[] { -1f, 1f })
        {
            BoxCollider2D wall = go.AddComponent<BoxCollider2D>();
            wall.size = new Vector2(along, SideThickness);
            wall.offset = new Vector2(0f, side * (InnerHalfWidth + SideThickness * 0.5f));
        }

        return go.AddComponent<HollowLog>();
    }
}
