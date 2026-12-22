using UnityEngine;

/// <summary>
/// Ball machine: a driving-range dispenser that has wandered onto the course. Its lamp flashes
/// and it rattles while it loads (the telegraph), then it fires volleys of range balls in a fan
/// at the ball, re-aiming before each volley. Range balls bounce off walls (see RangeBall).
/// It has three chutes in its art: to the side (flipped for left), a tube rising at the back for
/// shots up the screen, and a port on its front for shots down it. It shows whichever one points
/// at the ball, and shots leave from that chute.
/// </summary>
public class BallMachine : PlantedEnemy
{
    private enum Chute { Side, Up, Down }

    [Header("Up / Down Chutes")]
    [SerializeField] private Sprite[] upIdleFrames;
    [SerializeField] private Sprite[] upWindupFrames;
    [SerializeField] private Sprite[] upAttackFrames;
    [SerializeField] private Sprite[] downIdleFrames;
    [SerializeField] private Sprite[] downWindupFrames;
    [SerializeField] private Sprite[] downAttackFrames;
    [Tooltip("Mouth of the up tube, relative to the machine's foot (x mirrors with facing).")]
    [SerializeField] private Vector2 upMuzzle = new Vector2(0.47f, 1.12f);
    [Tooltip("Mouth of the front port, relative to the machine's foot.")]
    [SerializeField] private Vector2 downMuzzle = new Vector2(0f, 0.1f);
    [Tooltip("Height of the side chute: aim is measured from the machine's middle at this height.")]
    [SerializeField] private float chuteHeight = 0.38f;
    [Tooltip("Switch to the up/down chute once the ball is this steep (|dy| / |dx|, 1.2 ≈ 50°)...")]
    [SerializeField] private float verticalEnter = 1.2f;
    [Tooltip("...and back to the side chute once it is shallower than this (stops flicker in between).")]
    [SerializeField] private float verticalExit = 0.9f;

    [Header("Volleys")]
    [SerializeField] private Sprite[] ballFrames;
    [SerializeField] private int volleys = 2;
    [SerializeField] private float volleyGap = 0.3f;
    [SerializeField] private int ballsPerVolley = 3;
    [Tooltip("Degrees between neighbouring balls of a volley.")]
    [SerializeField] private float spread = 14f;
    [SerializeField] private float ballSpeed = 6f;
    [SerializeField] private float ballDamage = 8f;
    [SerializeField] private float ballLife = 3f;
    [SerializeField] private int ballBounces = 1;

    private int fired;
    private float volleyTimer;
    private Chute chute = Chute.Side;

    private Vector2 AimOrigin => (Vector2)transform.position + new Vector2(0f, chuteHeight);

    public override Vector2 Muzzle
    {
        get
        {
            switch (chute)
            {
                case Chute.Up: return (Vector2)transform.position + new Vector2(upMuzzle.x * Facing, upMuzzle.y);
                case Chute.Down: return (Vector2)transform.position + new Vector2(downMuzzle.x * Facing, downMuzzle.y);
                default: return base.Muzzle;
            }
        }
    }

    protected override void FaceBall()
    {
        base.FaceBall();
        PickChute(BallPosition - AimOrigin);
    }

    private void PickChute(Vector2 toBall)
    {
        float threshold = chute == Chute.Side ? verticalEnter : verticalExit;
        if (Mathf.Abs(toBall.y) > Mathf.Abs(toBall.x) * threshold)
        {
            chute = toBall.y > 0f ? Chute.Up : Chute.Down;
        }
        else
        {
            chute = Chute.Side;
        }
    }

    protected override Sprite[] FramesFor(FlagState state)
    {
        if (chute == Chute.Side)
        {
            return null;
        }

        bool up = chute == Chute.Up;
        switch (state)
        {
            case FlagState.Windup: return up ? upWindupFrames : downWindupFrames;
            case FlagState.Attack: return up ? upAttackFrames : downAttackFrames;
            default: return up ? upIdleFrames : downIdleFrames;
        }
    }

    protected override void BeginAttack()
    {
        fired = 0;
        volleyTimer = 0f;
    }

    protected override bool UpdateAttack(float dt)
    {
        volleyTimer -= dt;
        if (fired < volleys && volleyTimer <= 0f)
        {
            FireVolley();
            fired++;
            volleyTimer = volleyGap;
        }

        // Hold the recoil frames a moment after the last volley.
        return fired < volleys || volleyTimer > -0.15f;
    }

    private void FireVolley()
    {
        // The ball may have rolled past since the wind-up: swing round to the right chute first.
        // Aim where it's heading, not where it is.
        Vector2 toBall = LeadBallPosition - AimOrigin;
        FaceTowards(toBall);
        PickChute(toBall);
        Vector2 muzzle = Muzzle;
        // Aim from the middle of the machine, not the chute's tip, so a ball right beside the chute
        // is never fired at backwards through the machine.
        float aim = toBall.sqrMagnitude > 0.0001f ? Mathf.Atan2(toBall.y, toBall.x) * Mathf.Rad2Deg : (Facing > 0 ? 0f : 180f);

        for (int i = 0; i < ballsPerVolley; i++)
        {
            float angle = (aim + (i - (ballsPerVolley - 1) * 0.5f) * spread) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            RangeBall.Fire(ballFrames, muzzle, dir * ballSpeed, ballDamage, ballLife, ballBounces, this);
        }

        GameFeel.Shake(0.06f);
    }
}
