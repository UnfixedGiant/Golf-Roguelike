using UnityEngine;

/// <summary>Loops a sprite animation forever (spray, mower). Use SpriteFx for one-shots.</summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteLoop : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float fps = 8f;

    private SpriteRenderer sr;
    private float time;

    public void Setup(Sprite[] loopFrames, float framesPerSecond, float startTime = 0f)
    {
        frames = loopFrames;
        fps = framesPerSecond;
        time = startTime;
        Refresh();
    }

    private void Update()
    {
        time += Time.deltaTime;
        Refresh();
    }

    private void Refresh()
    {
        if (frames == null || frames.Length == 0)
        {
            return;
        }

        if (sr == null)
        {
            sr = GetComponent<SpriteRenderer>();
        }

        sr.sprite = frames[Mathf.FloorToInt(time * fps) % frames.Length];
    }
}
