using UnityEngine;

/// <summary>The block of ice drawn round an enemy while it's frozen (Deep Freeze): the cue that the ball can shoot it away.</summary>
public class IceBlock : MonoBehaviour
{
    private const float Margin = 1.35f; // the block's width, as a multiple of the enemy's

    private SpriteRenderer block;
    private EnemyStatus status;
    private Collider2D body;

    public static void Encase(HealthController enemy, Sprite sprite)
    {
        if (enemy.TryGetComponent(out IceBlock _) || !enemy.TryGetComponent(out Collider2D collider))
        {
            return;
        }

        IceBlock ice = enemy.gameObject.AddComponent<IceBlock>();
        ice.status = EnemyStatus.Of(enemy);
        ice.body = collider;
        ice.block = new GameObject("Ice Block").AddComponent<SpriteRenderer>();
        ice.block.transform.SetParent(enemy.transform, false);
        ice.block.sprite = sprite;
        ice.block.sortingLayerName = AbilityUtil.FxSortingLayer;
        ice.block.sortingOrder = 2;
        ice.LateUpdate();
    }

    private void LateUpdate()
    {
        block.enabled = status.IsIced && body.enabled;
        if (block.enabled)
        {
            // Upright, however the enemy turns or is scaled.
            Bounds bounds = body.bounds;
            Vector3 parent = transform.lossyScale;
            float size = Mathf.Max(bounds.size.x, bounds.size.y, 0.7f) * Margin / block.sprite.bounds.size.x;
            block.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
            block.transform.localScale = new Vector3(size / parent.x, size / parent.y, 1f);
        }
    }
}
