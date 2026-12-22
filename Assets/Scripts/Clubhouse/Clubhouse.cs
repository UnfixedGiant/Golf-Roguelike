using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The main menu, played as a level. The ball starts on the clubhouse grounds:
///  - roll onto the pro shop's doormat to open the shop (ShopScreen: spend banked gold on ball
///    finishes, hats, trails and permanent upgrades)
///  - the scoreboard beside the bays shows each course's best score and the last run; roll onto its
///    mat for the full board with the recent runs (Scoreboard)
///  - the trophy case in the top-left corner lists the achievements and what they unlock; roll onto
///    its mat to open it (TrophyCase)
///  - the Space Item stand beside the scoreboard shows what Space does on the course (Bump or Stop);
///    roll onto its mat to pick the other one (SpaceStand)
///  - the club rack beside the pro shop shows what the ball is hit with; roll onto its mat to pick
///    another club (ClubRack)
///  - each course has a bay along the right wall: sink the ball at its flag to start a run on that
///    course. The sign on the wall above the bay shows its number, name and difficulty; a locked
///    course's bay stays shut behind rake gates
///  - Esc opens the pause menu, which has the settings (PauseMenu)
/// The grounds come from an editable text map (see the Map tooltip) and are painted by the
/// CourseGenerator with the same tiles as the holes. HoleManager runs the clubhouse whenever no
/// course is active: when the game starts, and after every run.
/// </summary>
public class Clubhouse : MonoBehaviour
{
    public const string ResourcePath = "Clubhouse";

    // Top row first. Edit it in the prefab (Resources/Clubhouse) to rearrange the grounds.
    private const string DefaultMap =
        "###################################\n" +
        "###################################\n" +
        "###################################\n" +
        "###################################\n" +
        "##...A......S...C...R...K........##\n" +
        "##............................1..##\n" +
        "##..B............................##\n" +
        "##......................###########\n" +
        "##..............T.......###########\n" +
        "##......................G........##\n" +
        "##......ss..............G.....2..##\n" +
        "##.....sss..............G........##\n" +
        "##...........O..........###########\n" +
        "##..P...................###########\n" +
        "##......................G........##\n" +
        "##...............T......G.....3..##\n" +
        "##......................G........##\n" +
        "##....B.................###########\n" +
        "##......................###########\n" +
        "##........T.............G........##\n" +
        "##..................B...G.....4..##\n" +
        "##......................G........##\n" +
        "###################################";

    [Header("Grounds")]
    [Tooltip("Top row first. # wall, . fairway, P ball start, S pro shop (the doormat cell; the shop " +
             "stands on the wall above it), R scoreboard (its mat cell, like S), A trophy case (its mat cell, like S), K Space Item stand (its mat cell, like S), C club rack (its mat cell, like S), 1-9 course flags (the course whose " +
             "CourseDefinition.bay is that number), G rake gate (shut while the course whose flag is nearest is locked), T tree, B bush, O bumper, s sand.")]
    [SerializeField, TextArea(8, 30)] private string map = DefaultMap;
    [Tooltip("Putting green painted around each course flag.")]
    [SerializeField] private float greenRadius = 2.2f;
    [Tooltip("Each course's sign stands on the first wall above its flag, shifted this far along x from the cup.")]
    [SerializeField] private float signShift = -2f;
    [Tooltip("Pixel-perfect reference resolution here (the courses use 288x160): shows more of the grounds.")]
    [SerializeField] private Vector2Int cameraResolution = new Vector2Int(384, 216);

    [Tooltip("Shade over a locked course's bay.")]
    [SerializeField] private Color lockedShade = new Color(0.05f, 0.05f, 0.12f, 0.55f);

    [Header("Course Flags")]
    [Tooltip("Course flags are easier to sink than real holes: picking a course shouldn't need a perfect putt.")]
    [SerializeField] private float captureRadius = 0.4f;
    [SerializeField] private float captureSpeed = 12f;
    [SerializeField] private float gimmeRadius = 0.7f;

    [Header("Art")]
    [SerializeField] private Sprite shopSprite;
    [SerializeField] private Sprite signSprite;
    [Tooltip("Defaults to the card font (Resources/CardStyle).")]
    [SerializeField] private TMP_FontAsset font;

    [Header("Transitions")]
    [SerializeField] private float fadeDuration = 0.35f;
    [Tooltip("Seconds the course banner shows before the run starts.")]
    [SerializeField] private float teeOffHold = 1.2f;

    // Placement of the details on the art, in world units from each sprite's pivot
    // (see pro_shop() and course_sign() in Tools/ArtGen/generate_art.py).
    private static readonly Vector2 ShopBoardCentre = new Vector2(0f, 2.72f);
    private static readonly Vector2 ShopBoardText = new Vector2(1.9f, 0.45f);
    private static readonly Vector2 SignBoardCentre = new Vector2(0f, 1.16f);
    private static readonly Vector2 SignBoardSize = new Vector2(3.75f, 1.31f);
    private static readonly Vector2 SignNameCentre = new Vector2(0f, 1.42f);
    private static readonly Vector2 SignNameText = new Vector2(3.3f, 0.5f);
    private static readonly Vector2 SignDifficultyCentre = new Vector2(0f, 0.85f);
    private static readonly Vector2 SignDifficultyText = new Vector2(3.3f, 0.3f);

    private CourseGenerator generator;
    private Ball ball;
    private BallVisuals ballVisuals;
    private CourseHud hud;
    private Vector2 shopExit;
    private bool busy;
    /// <summary>The course for each bay (flag '1' is index 0); null where no course is built yet.</summary>
    private CourseDefinition[] bays = new CourseDefinition[0];
    /// <summary>Courses unlocked since the last visit, and their gates (shut until the unlock banner opens them).</summary>
    private readonly List<CourseDefinition> newlyOpened = new List<CourseDefinition>();
    private readonly List<RakeGate> newGates = new List<RakeGate>();

    /// <summary>Seconds the course unlock banner shows on the first visit after an unlock.</summary>
    private const float UnlockHold = 2.6f;

    /// <summary>Instantiate the clubhouse from Resources (null if the prefab is missing).</summary>
    public static Clubhouse Spawn()
    {
        Clubhouse prefab = Resources.Load<Clubhouse>(ResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning($"Clubhouse: no Resources/{ResourcePath} prefab; starting a run straight away.");
            return null;
        }

        Clubhouse clubhouse = Instantiate(prefab);
        clubhouse.name = "Clubhouse";
        return clubhouse;
    }

    /// <summary>Build the grounds, put the ball on its tee and fade in. Returns once the ball is live.</summary>
    public IEnumerator Run(CourseGenerator courseGenerator, Ball targetBall, CourseHud courseHud)
    {
        generator = courseGenerator;
        ball = targetBall;
        ballVisuals = ball.GetComponent<BallVisuals>();
        hud = courseHud;
        if (font == null && CardStyle.Default != null)
        {
            font = CardStyle.Default.font;
        }

        ScreenFader.Instance.SetAlpha(1f);
        ball.SetFrozen(true);
        Achievements.CheckOutsideRun(); // totals from an older save may already have earned some (before the trophy case is built)
        if (!Build(out Vector2 start))
        {
            yield break;
        }

        ball.Teleport(start);
        ball.ResetStrokes();
        if (ballVisuals != null)
        {
            ballVisuals.ShowBall();
        }

        if (CameraRig.Instance != null)
        {
            CameraRig.Instance.SetReferenceResolution(cameraResolution.x, cameraResolution.y);
            CameraRig.Instance.SnapToTarget();
        }

        HideRunHud();
        hud.ShowClubhouse(SaveData.Gold);

        // Let the new wall colliders settle for a physics step before the ball is live.
        yield return new WaitForFixedUpdate();
        yield return ScreenFader.Instance.FadeIn(fadeDuration);
        ball.SetFrozen(false);
        if (newlyOpened.Count > 0)
        {
            yield return ShowNewCourses();
        }

        int unseen = SaveData.UnseenCount;
        string line = unseen == 0 ? "SINK A FLAG TO TEE OFF"
            : unseen == 1 ? "A NEW TROPHY: SEE THE TROPHY CASE" : $"{unseen} NEW TROPHIES: SEE THE TROPHY CASE";
        hud.ShowBanner("CLUBHOUSE", line, unseen > 0, unseen > 0 ? 2.2f : 1.6f);
    }

    // ------------------------------------------------------------------ building

    private bool Build(out Vector2 start)
    {
        start = Vector2.zero;
        List<string> rows = Rows(string.IsNullOrWhiteSpace(map) ? DefaultMap : map);
        int height = rows.Count;
        int width = 0;
        foreach (string row in rows)
        {
            width = Mathf.Max(width, row.Length);
        }

        LevelLayout layout = new LevelLayout { Width = width, Height = height, Floor = new bool[width, height] };
        Vector2Int? startCell = null;
        Vector2Int? shopCell = null;
        Vector2Int? boardCell = null;
        Vector2Int? trophyCell = null;
        Vector2Int? standCell = null;
        Vector2Int? rackCell = null;
        List<Vector2Int> sand = new List<Vector2Int>();
        List<Vector2Int> trees = new List<Vector2Int>();
        List<Vector2Int> bushes = new List<Vector2Int>();
        List<Vector2Int> bumpers = new List<Vector2Int>();
        List<Vector2Int> gates = new List<Vector2Int>();
        List<KeyValuePair<int, Vector2Int>> flags = new List<KeyValuePair<int, Vector2Int>>();

        for (int r = 0; r < height; r++)
        {
            int y = height - 1 - r;
            for (int x = 0; x < width; x++)
            {
                char c = x < rows[r].Length ? rows[r][x] : '#';
                if (c == '#' || c == ' ')
                {
                    continue;
                }

                Vector2Int cell = new Vector2Int(x, y);
                layout.Floor[x, y] = true;
                switch (c)
                {
                    case 'P': startCell = cell; break;
                    case 'S': shopCell = cell; break;
                    case 'R': boardCell = cell; break;
                    case 'A': trophyCell = cell; break;
                    case 'K': standCell = cell; break;
                    case 'C': rackCell = cell; break;
                    case 's': sand.Add(cell); break;
                    case 'T': trees.Add(cell); break;
                    case 'B': bushes.Add(cell); break;
                    case 'O': bumpers.Add(cell); break;
                    case 'G': gates.Add(cell); break;
                    default:
                        if (c >= '1' && c <= '9')
                        {
                            flags.Add(new KeyValuePair<int, Vector2Int>(c - '1', cell));
                        }

                        break;
                }
            }
        }

        if (startCell == null)
        {
            Debug.LogError("Clubhouse: the map has no 'P' (ball start).", this);
            return false;
        }

        int bayCount = 0;
        foreach (KeyValuePair<int, Vector2Int> flag in flags)
        {
            bayCount = Mathf.Max(bayCount, flag.Key + 1);
        }

        bays = new CourseDefinition[bayCount];
        for (int i = 0; i < bayCount; i++)
        {
            bays[i] = Courses.ForBay(i + 1);
        }

        layout.TeeCell = startCell.Value; // painted as a tee box
        List<Vector2> greens = new List<Vector2>();
        foreach (KeyValuePair<int, Vector2Int> flag in flags)
        {
            greens.Add(LevelLayout.CellCenter(flag.Value));
        }

        generator.BuildHandMade(layout, greens, greenRadius, sand);

        foreach (Vector2Int cell in trees)
        {
            generator.SpawnTree(LevelLayout.CellCenter(cell));
        }

        foreach (Vector2Int cell in bushes)
        {
            generator.SpawnBush(LevelLayout.CellCenter(cell));
        }

        foreach (Vector2Int cell in bumpers)
        {
            generator.SpawnBumper(LevelLayout.CellCenter(cell));
        }

        if (shopCell != null)
        {
            if (layout.IsFloor(shopCell.Value + Vector2Int.up))
            {
                Debug.LogWarning("Clubhouse: the shop 'S' should sit just below a wall; the shop stands on that wall.", this);
            }

            BuildShop(shopCell.Value);
        }

        if (boardCell != null)
        {
            ShopDoor mat = Scoreboard.Build(generator.PropRoot, boardCell.Value, ball, bays, font);
            mat.OnBallEntered += () =>
            {
                if (!busy)
                {
                    StartCoroutine(OpenScoreboard(LevelLayout.CellCenter(boardCell.Value) + Vector2.down));
                }
            };
        }

        if (trophyCell != null)
        {
            ShopDoor mat = TrophyCase.Build(generator.PropRoot, trophyCell.Value, ball, font);
            mat.OnBallEntered += () =>
            {
                if (!busy)
                {
                    StartCoroutine(OpenTrophyCase(LevelLayout.CellCenter(trophyCell.Value) + Vector2.down));
                }
            };
        }

        if (standCell != null)
        {
            ShopDoor mat = SpaceStand.Build(generator.PropRoot, standCell.Value, ball, font);
            mat.OnBallEntered += () =>
            {
                if (!busy)
                {
                    StartCoroutine(OpenStand(SpaceStand.ShowScreen(ball), LevelLayout.CellCenter(standCell.Value) + Vector2.down));
                }
            };
        }

        if (rackCell != null)
        {
            ShopDoor mat = ClubRack.Build(generator.PropRoot, rackCell.Value, ball, font);
            mat.OnBallEntered += () =>
            {
                if (!busy)
                {
                    StartCoroutine(OpenStand(ClubRack.ShowScreen(ball), LevelLayout.CellCenter(rackCell.Value) + Vector2.down));
                }
            };
        }

        newlyOpened.Clear();
        newGates.Clear();
        foreach (KeyValuePair<int, Vector2Int> flag in flags)
        {
            CourseDefinition course = bays[flag.Key];
            BuildCourseFlag(course, flag.Key + 1, flag.Value, layout);
            if (IsLocked(flag.Key))
            {
                ShadeBay(flag.Value, layout, gates);
            }
            else if (SaveData.IsCourseNew(course.id))
            {
                newlyOpened.Add(course);
            }
        }

        foreach (Vector2Int cell in gates)
        {
            BuildGate(cell, layout, flags);
        }

        start = LevelLayout.CellCenter(startCell.Value);
        return true;
    }

    private static List<string> Rows(string text)
    {
        List<string> rows = new List<string>();
        foreach (string line in text.Replace("\r", "").Split('\n'))
        {
            if (line.Trim().Length > 0)
            {
                rows.Add(line.TrimEnd());
            }
        }

        return rows;
    }

    /// <summary>The shop stands on the wall above <paramref name="matCell"/>; its doormat covers that cell.</summary>
    private void BuildShop(Vector2Int matCell)
    {
        float doorX = matCell.x + 0.5f;
        float wallEdge = matCell.y + 1f;

        GameObject go = new GameObject("Pro Shop");
        go.transform.SetParent(generator.PropRoot, false);
        go.transform.position = new Vector2(doorX, wallEdge);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shopSprite;
        ObstacleUtil.SortOnGround(sr, 2);
        WorldLabel.Create(go.transform, "PRO SHOP", ShopBoardCentre, ShopBoardText, sr, font, WorldLabel.Ink);

        ShopDoor door = go.AddComponent<ShopDoor>();
        door.Setup(ball, new Rect(doorX - 0.8f, wallEdge - 1f, 1.6f, 1f));
        door.OnBallEntered += () =>
        {
            if (!busy)
            {
                StartCoroutine(OpenShop());
            }
        };

        shopExit = new Vector2(doorX, wallEdge - 2f);
    }

    /// <summary>A bay with no course built for it yet, or whose course isn't unlocked.</summary>
    private bool IsLocked(int bay) => bay < 0 || bay >= bays.Length || !Courses.IsUnlocked(bays[bay]);

    private void BuildCourseFlag(CourseDefinition course, int number, Vector2Int cell, LevelLayout layout)
    {
        bool locked = !Courses.IsUnlocked(course);
        string name = course != null ? course.displayName : "none";
        Vector2 cupPos = LevelLayout.CellCenter(cell);
        Cup cup = generator.SpawnFlag(cupPos);
        cup.name = $"Flag ({number} {name})";
        if (locked)
        {
            cup.enabled = false; // behind its gate anyway; never sinks the ball
        }
        else
        {
            cup.Configure(captureRadius, captureSpeed, gimmeRadius);
            cup.OnBallHoled += () =>
            {
                if (!busy)
                {
                    StartCoroutine(TeeOff(course));
                }
            };
        }

        // The sign stands on the wall above the bay, like the shop: it needs no collider.
        Vector2Int wall = cell;
        while (layout.IsFloor(wall))
        {
            wall += Vector2Int.up;
        }

        GameObject go = new GameObject($"Sign ({number} {name})");
        go.transform.SetParent(generator.PropRoot, false);
        go.transform.position = new Vector2(cupPos.x + signShift, wall.y);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = signSprite;
        ObstacleUtil.SortOnGround(sr, 2);

        WorldLabel.Create(go.transform, $"{number}  {(locked ? "???" : course.Title)}", SignNameCentre, SignNameText, sr, font, WorldLabel.Ink);
        WorldLabel.Create(go.transform, locked ? "LOCKED" : course.DifficultyLabel, SignDifficultyCentre, SignDifficultyText, sr, font,
                          WorldLabel.Ink);
    }

    /// <summary>
    /// A rake gate that belongs to the nearest course flag: shut while that course is locked, and shut
    /// until the unlock banner when the course opened since the last visit.
    /// </summary>
    private void BuildGate(Vector2Int cell, LevelLayout layout, List<KeyValuePair<int, Vector2Int>> flags)
    {
        int nearest = -1;
        float best = float.MaxValue;
        foreach (KeyValuePair<int, Vector2Int> flag in flags)
        {
            float d = (flag.Value - cell).sqrMagnitude;
            if (d < best)
            {
                best = d;
                nearest = flag.Key;
            }
        }

        bool locked = nearest >= 0 && IsLocked(nearest);
        bool isNew = nearest >= 0 && !locked && newlyOpened.Contains(bays[nearest]);
        if (!locked && !isNew)
        {
            return;
        }

        // Floor on both sides along x means the passage runs left-right, so the gate stands vertical.
        bool vertical = layout.IsFloor(cell + Vector2Int.left) && layout.IsFloor(cell + Vector2Int.right);
        RakeGate gate = generator.SpawnGate(LevelLayout.CellCenter(cell), vertical);
        gate.SetClosed(true);
        if (isNew)
        {
            newGates.Add(gate);
        }
    }

    /// <summary>Darken the floor reachable from a locked flag without passing a gate (its bay).</summary>
    private void ShadeBay(Vector2Int flag, LevelLayout layout, List<Vector2Int> gates)
    {
        HashSet<Vector2Int> blocked = new HashSet<Vector2Int>(gates);
        HashSet<Vector2Int> seen = new HashSet<Vector2Int> { flag };
        Queue<Vector2Int> open = new Queue<Vector2Int>();
        open.Enqueue(flag);
        RectInt bounds = new RectInt(flag, Vector2Int.one);
        Vector2Int[] steps = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        while (open.Count > 0)
        {
            Vector2Int cell = open.Dequeue();
            bounds.SetMinMax(Vector2Int.Min(bounds.min, cell), Vector2Int.Max(bounds.max, cell + Vector2Int.one));
            foreach (Vector2Int step in steps)
            {
                Vector2Int next = cell + step;
                if (layout.IsFloor(next) && !blocked.Contains(next) && seen.Add(next))
                {
                    open.Enqueue(next);
                }
            }

            if (seen.Count > 400)
            {
                Debug.LogWarning("Clubhouse: a locked flag's bay isn't sealed by 'G' gates; not shading it.", this);
                return;
            }
        }

        GameObject go = new GameObject("Locked Shade");
        go.transform.SetParent(generator.PropRoot, false);
        go.transform.position = bounds.center;
        go.transform.localScale = new Vector3(bounds.width, bounds.height, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = WhiteSprite();
        sr.color = lockedShade;
        sr.sortingLayerName = "Ground";
        sr.sortingOrder = 1; // over the fairway, under the cup, flag and gates
    }

    private static Sprite whiteSprite;

    private static Sprite WhiteSprite()
    {
        if (whiteSprite == null)
        {
            Texture2D tex = Texture2D.whiteTexture;
            whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        }

        return whiteSprite;
    }

    /// <summary>The XP and health bars mean nothing in the clubhouse.</summary>
    private static void HideRunHud()
    {
        foreach (HealthBar bar in FindObjectsOfType<HealthBar>())
        {
            bar.gameObject.SetActive(false);
        }

        foreach (ExperienceBar bar in FindObjectsOfType<ExperienceBar>())
        {
            bar.gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------------ shop and tee-off

    private IEnumerator OpenShop()
    {
        busy = true;
        ball.SetFrozen(true);
        yield return ShopScreen.Run(font);
        ClubRack.Refresh(ball); // a club may have been bought or equipped

        // Step back off the mat so the shop doesn't open again straight away.
        ball.Teleport(shopExit);
        ball.SetFrozen(false);
        busy = false;
    }

    private IEnumerator OpenScoreboard(Vector2 exit)
    {
        busy = true;
        ball.SetFrozen(true);
        yield return Scoreboard.ShowScreen(bays);

        // Step back off the mat so the board doesn't open again straight away.
        ball.Teleport(exit);
        ball.SetFrozen(false);
        busy = false;
    }

    private IEnumerator OpenTrophyCase(Vector2 exit)
    {
        busy = true;
        ball.SetFrozen(true);
        yield return TrophyCase.ShowScreen();

        // Step back off the mat so the case doesn't open again straight away.
        ball.Teleport(exit);
        ball.SetFrozen(false);
        busy = false;
    }

    private IEnumerator OpenStand(IEnumerator screen, Vector2 exit)
    {
        busy = true;
        ball.SetFrozen(true);
        yield return screen;

        // Step back off the mat so the stand doesn't open again straight away.
        ball.Teleport(exit);
        ball.SetFrozen(false);
        busy = false;
    }

    /// <summary>A course opened since the last visit: a banner, then its bay's gate lowers.</summary>
    private IEnumerator ShowNewCourses()
    {
        CourseDefinition first = newlyOpened[0];
        string subtitle = newlyOpened.Count == 1 ? $"{first.Title} IS OPEN: BAY {first.bay}" : $"{newlyOpened.Count} NEW COURSES ARE OPEN";
        hud.ShowBanner("NEW COURSE!", subtitle, true, UnlockHold);
        yield return new WaitForSeconds(0.5f);
        foreach (RakeGate gate in newGates)
        {
            if (gate != null)
            {
                gate.SetClosed(false);
            }
        }

        foreach (CourseDefinition course in newlyOpened)
        {
            SaveData.MarkCourseSeen(course.id);
        }

        yield return new WaitForSeconds(UnlockHold - 0.5f);
    }

    private IEnumerator TeeOff(CourseDefinition course)
    {
        busy = true;
        hud.ShowBanner(course.Title, $"{course.DifficultyLabel}  -  TEE OFF!", true, teeOffHold);
        yield return new WaitForSecondsRealtime(teeOffHold);

        GameSession.StartCourse(course);
        yield return ScreenFader.Instance.FadeOut(fadeDuration);
        GameSession.ReloadScene();
    }
}
