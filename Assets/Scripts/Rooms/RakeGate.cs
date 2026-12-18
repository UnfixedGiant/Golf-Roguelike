using UnityEngine;

/// <summary>
/// A wooden rake that rises out of a slot in the turf to block a doorway while its room is locked.
/// Created at runtime by CourseGenerator, one per doorway tile. Frames: 0 closed, 1 half, 2 open.
/// The collider switches on the moment the gate starts closing, so nothing slips through mid-animation.
/// </summary>
[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
public class RakeGate : MonoBehaviour
{
    private const int Closed = 0;
    private const int Open = 2;

    [SerializeField] private Sprite[] frames;
    [SerializeField] private float frameTime = 0.06f;

    private SpriteRenderer spriteRenderer;
    private BoxCollider2D box;
    private int frame = Open;
    private int targetFrame = Open;
    private float timer;

    public bool IsClosed { get; private set; }

    /// <summary>Build a gate on a doorway tile. Vertical gates block doorways on a room's left/right side.</summary>
    public static RakeGate Create(Transform parent, Vector2 position, bool vertical, Sprite[] frames)
    {
        GameObject go = new GameObject(vertical ? "Rake Gate (V)" : "Rake Gate (H)");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, 0f, vertical ? 90f : 0f);

        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer >= 0)
        {
            go.layer = wallLayer; // the ball bounces off it and the aim preview sees it
        }

        go.tag = "Wall";

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Ground";
        sr.sortingOrder = 3;

        BoxCollider2D collider = go.AddComponent<BoxCollider2D>();
        collider.size = new Vector2(1f, 0.6f); // thick enough that two gates meeting at a corner leave no gap for the ball
        collider.enabled = false;

        RakeGate gate = go.AddComponent<RakeGate>();
        gate.frames = frames;
        gate.spriteRenderer = sr;
        gate.box = collider;
        gate.ShowFrame();
        return gate;
    }

    private void Awake()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (box == null) box = GetComponent<BoxCollider2D>();
    }

    public void SetClosed(bool closed)
    {
        if (IsClosed == closed)
        {
            return;
        }

        IsClosed = closed;
        box.enabled = closed;
        targetFrame = closed ? Closed : Open;
        timer = 0f;
    }

    private void Update()
    {
        if (frame == targetFrame)
        {
            return;
        }

        timer += Time.deltaTime;
        if (timer < frameTime)
        {
            return;
        }

        timer = 0f;
        frame += targetFrame > frame ? 1 : -1;
        ShowFrame();
    }

    private void ShowFrame()
    {
        if (frames != null && frames.Length > 0 && spriteRenderer != null)
        {
            spriteRenderer.sprite = frames[Mathf.Clamp(frame, 0, frames.Length - 1)];
        }
    }
}
