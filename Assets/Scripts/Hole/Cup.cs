using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The hole. Like real golf, pace matters:
///  - over the cup slowly enough -> the ball drops in
///  - too fast -> it lips out (deflected and slowed)
///  - creeping to a stop right next to the cup -> it topples in (a "gimme")
/// When holed the ball slides to the centre, plays its sink animation, then OnBallHoled fires.
/// </summary>
public class Cup : MonoBehaviour
{
    [Tooltip("Ball centre must be this close to drop.")]
    [SerializeField] private float captureRadius = 0.24f;
    [Tooltip("Faster than this over the cup and the ball lips out.")]
    [SerializeField] private float captureSpeed = 5f;
    [Tooltip("A slow ball within this distance topples in.")]
    [SerializeField] private float gimmeRadius = 0.45f;
    [SerializeField] private float gimmeSpeed = 1.2f;
    [SerializeField] private float lipOutAngle = 28f;
    [SerializeField, Range(0f, 1f)] private float lipOutSpeedKept = 0.7f;
    [SerializeField] private float slideDuration = 0.1f;
    [SerializeField] private float sinkFps = 16f;

    public event Action OnBallHoled;
    public event Action OnLipOut;
    public bool Holed { get; private set; }

    private Ball ball;
    private BallVisuals ballVisuals;
    private Sprite[] sinkFrames;
    private bool lippedThisPass;

    public void Setup(Ball targetBall, BallVisuals visuals, Sprite[] frames)
    {
        ball = targetBall;
        ballVisuals = visuals;
        sinkFrames = frames;
    }

    /// <summary>Change how forgiving the cup is (the clubhouse's course flags take a faster ball).</summary>
    public void Configure(float capture, float maxCaptureSpeed, float gimme)
    {
        captureRadius = capture;
        captureSpeed = maxCaptureSpeed;
        gimmeRadius = Mathf.Max(gimme, capture);
    }

    private void FixedUpdate()
    {
        if (Holed || ball == null || !ball.enabled || ball.IsOutOfReach)
        {
            return;
        }

        Vector2 toCup = (Vector2)transform.position - ball.Body.position;
        float distance = toCup.magnitude;
        float speed = ball.Body.velocity.magnitude;

        if (distance <= captureRadius)
        {
            if (speed <= captureSpeed)
            {
                StartCoroutine(Sink());
            }
            else if (!lippedThisPass)
            {
                LipOut(toCup);
            }
        }
        else if (distance <= gimmeRadius && speed <= gimmeSpeed)
        {
            StartCoroutine(Sink());
        }
        else if (distance > gimmeRadius)
        {
            lippedThisPass = false;
        }
    }

    private void LipOut(Vector2 toCup)
    {
        lippedThisPass = true;

        // Curl around the rim: turn away from the cup centre and lose some pace.
        Vector2 v = ball.Body.velocity;
        float side = Mathf.Sign(v.x * toCup.y - v.y * toCup.x);
        if (side == 0f) side = 1f;
        ball.Body.velocity = (Vector2)(Quaternion.Euler(0f, 0f, lipOutAngle * side) * v) * lipOutSpeedKept;

        GameFeel.Shake(0.15f);
        OnLipOut?.Invoke();
    }

    private IEnumerator Sink()
    {
        Holed = true;
        ball.SetFrozen(true);

        Vector3 start = ball.transform.position;
        Vector3 end = transform.position;
        for (float t = 0f; t < slideDuration; t += Time.deltaTime)
        {
            ball.transform.position = Vector3.Lerp(start, end, t / slideDuration);
            yield return null;
        }

        ball.transform.position = end;

        // A pro shop ball finish brings its own sinking frames.
        Sprite[] frames = ballVisuals != null && ballVisuals.SinkFrames != null ? ballVisuals.SinkFrames : sinkFrames;
        if (ballVisuals != null)
        {
            ballVisuals.PlayOneShot(frames, sinkFps, true);
        }

        GameFeel.Shake(0.2f);
        float sinkTime = frames != null ? frames.Length / sinkFps : 0f;
        yield return new WaitForSeconds(sinkTime + 0.15f);

        OnBallHoled?.Invoke();
    }
}
