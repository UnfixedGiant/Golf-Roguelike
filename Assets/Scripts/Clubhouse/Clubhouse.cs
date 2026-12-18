using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The main menu, played as a level. The ball starts on the clubhouse grounds:
///  - roll onto the pro shop's doormat to open the shop (banked gold; stock comes later)
///  - sink the ball at a course flag to start a run on that course; the sign beside each flag
///    shows the course's name and difficulty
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
        "##########################\n" +
        "##########################\n" +
        "##########################\n" +
        "##########################\n" +
        "##...S..................##\n" +
        "##......................##\n" +
        "##..B......ss.......1...##\n" +
        "##........sss...........##\n" +
        "##................O.....##\n" +
        "##....................T.##\n" +
        "##..P...................##\n" +
        "##..........T.......B...##\n" +
        "##########################";

    [Header("Courses")]
    [Tooltip("Course 1 tees off from the map's '1' flag, course 2 from '2', and so on.")]
    [SerializeField] private CourseInfo[] courses = { new CourseInfo() };

    [Header("Grounds")]
    [Tooltip("Top row first. # wall, . fairway, P ball start, S pro shop (the doormat cell; the shop " +
             "stands on the wall above it), 1-9 course flags, T tree, B bush, O bumper, s sand.")]
    [SerializeField, TextArea(8, 30)] private string map = DefaultMap;
    [Tooltip("Putting green painted around each course flag.")]
    [SerializeField] private float greenRadius = 2.2f;
    [Tooltip("Where each course's sign stands, relative to its cup.")]
    [SerializeField] private Vector2 signOffset = new Vector2(-2.75f, 0f);
    [Tooltip("Pixel-perfect reference resolution here (the courses use 288x160): shows more of the grounds.")]
    [SerializeField] private Vector2Int cameraResolution = new Vector2Int(384, 216);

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
    private static readonly Vector2 ShopBoardCentre = new Vector2(0f, 2.31f);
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

    public IReadOnlyList<CourseInfo> Courses => courses;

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
        hud.ShowBanner("CLUBHOUSE", "SINK A FLAG TO TEE OFF", false, 1.6f);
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
        List<Vector2Int> sand = new List<Vector2Int>();
        List<Vector2Int> trees = new List<Vector2Int>();
        List<Vector2Int> bushes = new List<Vector2Int>();
        List<Vector2Int> bumpers = new List<Vector2Int>();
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
                    case 's': sand.Add(cell); break;
                    case 'T': trees.Add(cell); break;
                    case 'B': bushes.Add(cell); break;
                    case 'O': bumpers.Add(cell); break;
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

        foreach (KeyValuePair<int, Vector2Int> flag in flags)
        {
            if (flag.Key < courses.Length && courses[flag.Key] != null)
            {
                BuildCourseFlag(courses[flag.Key], flag.Value);
            }
            else
            {
                Debug.LogWarning($"Clubhouse: flag '{flag.Key + 1}' on the map has no course in the Courses list.", this);
            }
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

    private void BuildCourseFlag(CourseInfo course, Vector2Int cell)
    {
        Vector2 cupPos = LevelLayout.CellCenter(cell);
        Cup cup = generator.SpawnFlag(cupPos);
        cup.name = $"Flag ({course.name})";
        cup.Configure(captureRadius, captureSpeed, gimmeRadius);
        cup.OnBallHoled += () =>
        {
            if (!busy)
            {
                StartCoroutine(TeeOff(course));
            }
        };

        GameObject go = new GameObject($"Sign ({course.name})");
        go.transform.SetParent(generator.PropRoot, false);
        go.transform.position = cupPos + signOffset;
        ObstacleUtil.MakeSolid(go);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = signSprite;
        ObstacleUtil.SortOnGround(sr, 2);
        BoxCollider2D board = go.AddComponent<BoxCollider2D>();
        board.offset = SignBoardCentre;
        board.size = SignBoardSize;

        WorldLabel.Create(go.transform, course.Title, SignNameCentre, SignNameText, sr, font, WorldLabel.Ink);
        WorldLabel.Create(go.transform, course.DifficultyLabel, SignDifficultyCentre, SignDifficultyText, sr, font, WorldLabel.Ink);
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

        List<KeyValuePair<string, string>> rows = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("BANKED GOLD", SaveData.Gold.ToString()),
            new KeyValuePair<string, string>("RUNS PLAYED", SaveData.RunsPlayed.ToString()),
            new KeyValuePair<string, string>("STOCK", "ARRIVING SOON"),
        };

        ChoiceScreen screen = ChoiceScreen.Shared;
        yield return screen.ShowResults("PRO SHOP", "GOLD FROM EVERY RUN IS BANKED HERE", rows, "BACK OUTSIDE", true);
        yield return screen.Hide();

        // Step back off the mat so the shop doesn't open again straight away.
        ball.Teleport(shopExit);
        ball.SetFrozen(false);
        busy = false;
    }

    private IEnumerator TeeOff(CourseInfo course)
    {
        busy = true;
        hud.ShowBanner(course.Title, $"{course.DifficultyLabel}  -  TEE OFF!", true, teeOffHold);
        yield return new WaitForSecondsRealtime(teeOffHold);

        GameSession.StartCourse(course);
        yield return ScreenFader.Instance.FadeOut(fadeDuration);
        GameSession.ReloadScene();
    }
}
