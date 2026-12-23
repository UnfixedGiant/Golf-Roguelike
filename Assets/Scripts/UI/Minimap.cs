using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The hole's minimap, built at runtime in the course HUD's top-right corner (the scorecard sits
/// below it). The map is a texture at 1 px per tile, drawn at 6 screen px per art px like the other
/// HUD art, inside a frame showing a 40x26-tile window that follows the ball.
///   - A floor cell is revealed once it has been on screen.
///   - Rooms joined to a seen room by a fairway show as a dim outline with a "?" until seen.
///   - Locked rooms not yet cleared (and the boss arena) get a red outline; closed gates show red.
///   - The flag shows from the start; outside the window it sticks to the frame's edge.
///   - M opens and closes the full map: the whole revealed hole, scaled up in the middle of the screen.
/// Hidden behind choice screens and the pause menu; it fades back while a boss fight's camera is
/// zoomed out. Only created during a run (not in the clubhouse).
/// </summary>
public class Minimap : MonoBehaviour
{
    private const float PixelScale = 6f;   // screen px per art px (1920x1080 reference)
    private const int WindowTilesX = 40;
    private const int WindowTilesY = 26;
    private const int FrameBorder = 3;     // Map_Frame's 9-slice border, in art px
    private const float Margin = 28f;      // same corner margin as the scorecard
    private const float FullMaxWidth = 1500f;
    private const float FullMaxHeight = 820f;
    private const int FullMaxScale = 16;
    private const float BossFightAlpha = 0.4f;
    private const float FadeSpeed = 6f;

    // Opaque: the project renders in linear space, where even 95% alpha lets the bright turf show through.
    private static readonly Color Background = new Color32(0x22, 0x20, 0x34, 0xff);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    private static readonly Color32 Floor = new Color32(0x4b, 0x69, 0x2f, 0xff);
    private static readonly Color32 CurrentRoom = new Color32(0x6a, 0xa0, 0x34, 0xff);
    private static readonly Color32 Locked = new Color32(0xd9, 0x57, 0x63, 0xff);
    private static readonly Color32 Unknown = new Color32(0x69, 0x6a, 0x6a, 0xff);

    /// <summary>One way of drawing the map: the corner minimap, or the full map behind M.</summary>
    private class MapView
    {
        public RectTransform Root;
        public CanvasGroup Group;
        public RectTransform Viewport;
        public RectTransform Content;
        public RawImage Map;
        public Image Ball;
        public Image Flag;
        public Image Skull;
        public readonly List<Image> Unknown = new List<Image>();
        public readonly Dictionary<int, (RewardKind Kind, Image Icon)> Rewards = new Dictionary<int, (RewardKind Kind, Image Icon)>();
        public float Scale; // screen px per tile
    }

    private Ball ball;
    private CourseGenerator generator;
    private HudArt art;
    private MapView mini;
    private MapView full;

    private LevelLayout layout;
    private Texture2D texture;
    private Color32[] pixels;
    private bool[,] revealed;
    private int[,] roomOf;
    private bool[] roomSeen;
    private int[] roomCodes;       // 0 nothing to show, 1 locked room waiting, 2 gates closed
    private int[] nextCodes;
    private List<int>[] neighbours;
    private int arenaRoom = -1;
    private Vector2 arenaEntrance;
    private int currentRoom = -1;
    private readonly HashSet<int> rewardRooms = new HashSet<int>();
    private bool dirty;

    /// <summary>The full map is up (M).</summary>
    public bool FullMapOpen { get; set; }

    /// <summary>Height of the corner minimap, frame included (the scorecard goes below it).</summary>
    public static float Height => (WindowTilesY + 2 * FrameBorder) * PixelScale;

    public static Minimap Create(Transform hudCanvas, Ball ball, CourseGenerator generator)
    {
        GameObject go = new GameObject("Minimap", typeof(RectTransform));
        go.transform.SetParent(hudCanvas, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        Minimap map = go.AddComponent<Minimap>();
        map.ball = ball;
        map.generator = generator;
        map.art = HudArt.Default;
        map.Build();
        return map;
    }

    private void Build()
    {
        mini = BuildView("Corner Map", transform, PixelScale);
        mini.Root.anchorMin = mini.Root.anchorMax = mini.Root.pivot = new Vector2(1f, 1f);
        mini.Root.anchoredPosition = new Vector2(-Margin, -Margin);
        mini.Root.sizeDelta = new Vector2(WindowTilesX + 2 * FrameBorder, WindowTilesY + 2 * FrameBorder) * PixelScale;

        full = BuildView("Full Map", transform, PixelScale);
        full.Root.anchorMin = full.Root.anchorMax = full.Root.pivot = new Vector2(0.5f, 0.5f);
        full.Root.anchoredPosition = Vector2.zero;
        mini.Group.alpha = 0f;
        full.Group.alpha = 0f;
    }

    private void OnDestroy()
    {
        if (texture != null)
        {
            Destroy(texture);
        }
    }

    // ------------------------------------------------------------------ new hole

    /// <summary>Start over on the hole the generator just built.</summary>
    public void SetHole(LevelLayout newLayout)
    {
        layout = newLayout;
        if (layout == null)
        {
            return;
        }

        int w = layout.Width;
        int h = layout.Height;
        if (texture == null || texture.width != w || texture.height != h)
        {
            if (texture != null)
            {
                Destroy(texture);
            }

            texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Minimap",
            };
            pixels = new Color32[w * h];
        }

        revealed = new bool[w, h];
        roomSeen = new bool[layout.Rooms.Count];
        roomCodes = new int[layout.Rooms.Count];
        nextCodes = new int[layout.Rooms.Count];
        currentRoom = -1;
        FullMapOpen = false;
        BuildRoomLookup();
        FindNeighbours();
        FindArena();

        // The full map: the whole hole at the biggest whole scale that fits the middle of the screen.
        int scale = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(FullMaxWidth / w, FullMaxHeight / h)), 1, FullMaxScale);
        full.Scale = scale;
        full.Root.sizeDelta = new Vector2(w * scale, h * scale) + Vector2.one * (2 * FrameBorder * PixelScale);

        foreach (MapView view in new[] { mini, full })
        {
            view.Map.texture = texture;
            view.Content.sizeDelta = new Vector2(w, h) * view.Scale;
            float dot = Mathf.Max(2f * PixelScale, view.Scale);
            view.Ball.rectTransform.sizeDelta = new Vector2(dot, dot);
        }

        dirty = true;
    }

    private void BuildRoomLookup()
    {
        roomOf = new int[layout.Width, layout.Height];
        for (int x = 0; x < layout.Width; x++)
        {
            for (int y = 0; y < layout.Height; y++)
            {
                roomOf[x, y] = -1;
            }
        }

        for (int r = 0; r < layout.Rooms.Count; r++)
        {
            RectInt room = layout.Rooms[r];
            for (int x = room.xMin; x < room.xMax; x++)
            {
                for (int y = room.yMin; y < room.yMax; y++)
                {
                    if (x >= 0 && y >= 0 && x < layout.Width && y < layout.Height)
                    {
                        roomOf[x, y] = r;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Rooms are joined when a fairway (floor outside every room) runs between their doorways, or
    /// when one room's doorway opens straight into another.
    /// </summary>
    private void FindNeighbours()
    {
        int w = layout.Width;
        int h = layout.Height;
        int[,] fairway = new int[w, h];
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                fairway[x, y] = -1;
            }
        }

        // Label each fairway (connected floor outside the rooms).
        int labels = 0;
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        Vector2Int[] steps = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!layout.Floor[x, y] || roomOf[x, y] >= 0 || fairway[x, y] >= 0)
                {
                    continue;
                }

                fairway[x, y] = labels;
                queue.Enqueue(new Vector2Int(x, y));
                while (queue.Count > 0)
                {
                    Vector2Int cell = queue.Dequeue();
                    foreach (Vector2Int step in steps)
                    {
                        Vector2Int next = cell + step;
                        if (layout.IsFloor(next) && roomOf[next.x, next.y] < 0 && fairway[next.x, next.y] < 0)
                        {
                            fairway[next.x, next.y] = labels;
                            queue.Enqueue(next);
                        }
                    }
                }

                labels++;
            }
        }

        neighbours = new List<int>[layout.Rooms.Count];
        List<int>[] roomsOnFairway = new List<int>[labels];
        for (int i = 0; i < labels; i++)
        {
            roomsOnFairway[i] = new List<int>();
        }

        for (int r = 0; r < layout.Rooms.Count; r++)
        {
            neighbours[r] = new List<int>();
            foreach (Vector2Int door in Doorways(layout.Rooms[r]))
            {
                if (roomOf[door.x, door.y] >= 0)
                {
                    Link(r, roomOf[door.x, door.y]);
                }
                else if (fairway[door.x, door.y] >= 0 && !roomsOnFairway[fairway[door.x, door.y]].Contains(r))
                {
                    roomsOnFairway[fairway[door.x, door.y]].Add(r);
                }
            }
        }

        foreach (List<int> rooms in roomsOnFairway)
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                for (int j = i + 1; j < rooms.Count; j++)
                {
                    Link(rooms[i], rooms[j]);
                }
            }
        }
    }

    private void Link(int a, int b)
    {
        if (a == b)
        {
            return;
        }

        if (!neighbours[a].Contains(b)) neighbours[a].Add(b);
        if (neighbours[b] != null && !neighbours[b].Contains(a)) neighbours[b].Add(a);
    }

    /// <summary>Floor cells just outside the room's edge (where CourseGenerator puts rake gates).</summary>
    private IEnumerable<Vector2Int> Doorways(RectInt room)
    {
        for (int x = room.xMin; x < room.xMax; x++)
        {
            if (layout.IsFloor(x, room.yMin - 1)) yield return new Vector2Int(x, room.yMin - 1);
            if (layout.IsFloor(x, room.yMax)) yield return new Vector2Int(x, room.yMax);
        }

        for (int y = room.yMin; y < room.yMax; y++)
        {
            if (layout.IsFloor(room.xMin - 1, y)) yield return new Vector2Int(room.xMin - 1, y);
            if (layout.IsFloor(room.xMax, y)) yield return new Vector2Int(room.xMax, y);
        }
    }

    private void FindArena()
    {
        arenaRoom = -1;
        BossRoom boss = generator != null ? generator.BossArena : null;
        if (boss == null)
        {
            return;
        }

        arenaRoom = layout.RoomAt(Vector2Int.FloorToInt(boss.Rect.center));
        Vector2 sum = Vector2.zero;
        int count = 0;
        foreach (Vector2Int door in Doorways(boss.Rect))
        {
            sum += LevelLayout.CellCenter(door);
            count++;
        }

        arenaEntrance = count > 0 ? sum / count : boss.Rect.center;
    }

    // ------------------------------------------------------------------ every frame

    private void LateUpdate()
    {
        if (layout == null || ball == null)
        {
            return;
        }

        // The ball is frozen while holes change over, when the camera may still show the last hole.
        if (!ball.IsFrozen)
        {
            RevealOnScreen();
        }

        Vector2 ballPos = ball.transform.position;
        Vector2Int ballCell = Vector2Int.FloorToInt(ballPos);
        int room = layout.IsFloor(ballCell) ? roomOf[ballCell.x, ballCell.y] : -1;
        if (room != currentRoom)
        {
            currentRoom = room;
            dirty = true;
        }

        UpdateRoomCodes();
        if (dirty)
        {
            Redraw();
            dirty = false;
        }

        UpdateVisibility();
        ScrollCornerMap(ballPos);
        PlaceMarkers(mini, ballPos, true);
        if (full.Group.alpha > 0f)
        {
            PlaceMarkers(full, ballPos, false);
        }
    }

    private void RevealOnScreen()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        Vector3 min = cam.ViewportToWorldPoint(new Vector3(0f, 0f, 0f));
        Vector3 max = cam.ViewportToWorldPoint(new Vector3(1f, 1f, 0f));
        int x0 = Mathf.Max(0, Mathf.FloorToInt(min.x));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(min.y));
        int x1 = Mathf.Min(layout.Width - 1, Mathf.FloorToInt(max.x));
        int y1 = Mathf.Min(layout.Height - 1, Mathf.FloorToInt(max.y));

        for (int x = x0; x <= x1; x++)
        {
            for (int y = y0; y <= y1; y++)
            {
                if (!layout.Floor[x, y] || revealed[x, y])
                {
                    continue;
                }

                revealed[x, y] = true;
                dirty = true;
                if (roomOf[x, y] >= 0)
                {
                    roomSeen[roomOf[x, y]] = true;
                }
            }
        }
    }

    private void UpdateRoomCodes()
    {
        System.Array.Clear(nextCodes, 0, nextCodes.Length);
        for (int i = 0; i < generator.Encounters.Count; i++)
        {
            RoomController room = generator.Encounters[i];
            if (room != null && room.Index >= 0 && room.Index < nextCodes.Length)
            {
                nextCodes[room.Index] = room.State == RoomController.RoomState.Waiting ? 1
                    : room.State == RoomController.RoomState.Fighting ? 2 : 0;
            }
        }

        BossRoom boss = generator.BossArena;
        if (arenaRoom >= 0 && boss != null)
        {
            nextCodes[arenaRoom] = boss.State == BossRoom.BossState.Waiting ? 1
                : boss.State == BossRoom.BossState.Defeated ? 0 : 2;
        }

        for (int i = 0; i < roomCodes.Length; i++)
        {
            if (roomCodes[i] != nextCodes[i])
            {
                roomCodes[i] = nextCodes[i];
                dirty = true;
            }
        }
    }

    private bool IsKnown(int room)
    {
        if (roomSeen[room])
        {
            return true;
        }

        foreach (int other in neighbours[room])
        {
            if (roomSeen[other])
            {
                return true;
            }
        }

        return false;
    }

    // ------------------------------------------------------------------ drawing

    private void Redraw()
    {
        int w = layout.Width;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < layout.Height; y++)
            {
                bool lit = revealed[x, y];
                pixels[y * w + x] = !lit ? Clear : currentRoom >= 0 && roomOf[x, y] == currentRoom ? CurrentRoom : Floor;
            }
        }

        for (int r = 0; r < layout.Rooms.Count; r++)
        {
            if (roomSeen[r])
            {
                if (roomCodes[r] > 0)
                {
                    DrawOutline(layout.Rooms[r], Locked, roomCodes[r] == 2);
                }
            }
            else if (IsKnown(r))
            {
                DrawOutline(layout.Rooms[r], Unknown, false);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false);
    }

    /// <summary>The wall ring round a room; doorways too when its gates are closed.</summary>
    private void DrawOutline(RectInt room, Color32 colour, bool gatesClosed)
    {
        for (int x = room.xMin - 1; x <= room.xMax; x++)
        {
            for (int y = room.yMin - 1; y <= room.yMax; y++)
            {
                bool inside = x >= room.xMin && x < room.xMax && y >= room.yMin && y < room.yMax;
                if (inside || x < 0 || y < 0 || x >= layout.Width || y >= layout.Height)
                {
                    continue;
                }

                if (!layout.Floor[x, y] || gatesClosed)
                {
                    pixels[y * layout.Width + x] = colour;
                }
            }
        }
    }

    // ------------------------------------------------------------------ placing things

    private void UpdateVisibility()
    {
        bool blocked = ChoiceScreen.AnyOpen || PauseMenu.IsPaused || ShopScreen.IsOpen;
        if (!blocked && Input.GetKeyDown(KeyCode.M))
        {
            FullMapOpen = !FullMapOpen;
        }

        bool showFull = !blocked && FullMapOpen;
        BossRoom boss = generator.BossArena;
        bool bossZoom = boss != null && (boss.State == BossRoom.BossState.Intro || boss.State == BossRoom.BossState.Fighting);

        float miniTarget = blocked || showFull ? 0f : bossZoom ? BossFightAlpha : 1f;
        float fullTarget = showFull ? 1f : 0f;
        float step = FadeSpeed * Time.unscaledDeltaTime;
        mini.Group.alpha = Mathf.MoveTowards(mini.Group.alpha, miniTarget, step);
        full.Group.alpha = Mathf.MoveTowards(full.Group.alpha, fullTarget, step * 2f);
    }

    /// <summary>The 40x26 window follows the ball in whole tiles and stops at the hole's edges.</summary>
    private void ScrollCornerMap(Vector2 ballPos)
    {
        float ox = WindowOrigin(ballPos.x, layout.Width, WindowTilesX);
        float oy = WindowOrigin(ballPos.y, layout.Height, WindowTilesY);
        mini.Content.anchoredPosition = new Vector2(-ox, -oy) * PixelScale;
    }

    private static float WindowOrigin(float ball, int mapSize, int window)
    {
        if (mapSize <= window)
        {
            return -Mathf.Floor((window - mapSize) * 0.5f); // small hole: centre it
        }

        return Mathf.Clamp(Mathf.Round(ball - window * 0.5f), 0f, mapSize - window);
    }

    private void PlaceMarkers(MapView view, Vector2 ballPos, bool clampFlag)
    {
        float s = view.Scale;

        // Ball: a blinking white dot on whole map pixels.
        view.Ball.rectTransform.anchoredPosition = new Vector2(Mathf.Round(ballPos.x), Mathf.Round(ballPos.y)) * s;
        view.Ball.color = new Color(1f, 1f, 1f, Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.5f ? 1f : 0.35f);

        // Flag: always shown; on the corner map it sticks to the frame's edge when out of the window.
        Vector2 flag = view.Content.anchoredPosition + LevelLayout.CellCenter(layout.CupCell) * s;
        if (clampFlag)
        {
            Vector2 half = view.Flag.rectTransform.sizeDelta * 0.5f;
            Vector2 size = view.Viewport.rect.size;
            Vector2 clamped = new Vector2(Mathf.Clamp(flag.x, half.x, size.x - half.x), Mathf.Clamp(flag.y, half.y, size.y - half.y));
            view.Flag.color = clamped == flag ? Color.white : new Color(1f, 1f, 1f, 0.75f);
            flag = clamped;
        }

        view.Flag.rectTransform.anchoredPosition = flag;

        // Skull over the boss arena's entrance, once the arena is known, until the boss is beaten.
        BossRoom boss = generator.BossArena;
        bool skull = arenaRoom >= 0 && boss != null && boss.State != BossRoom.BossState.Defeated && IsKnown(arenaRoom);
        view.Skull.gameObject.SetActive(skull);
        if (skull)
        {
            view.Skull.rectTransform.anchoredPosition = arenaEntrance * s;
        }

        // A side room's reward (its doorway sign's icon) once the room is known, until it's picked up.
        rewardRooms.Clear();
        for (int i = 0; i < generator.Encounters.Count; i++)
        {
            RoomController room = generator.Encounters[i];
            if (room != null && room.Reward != RewardKind.None && !room.RewardCollected
                && room.Index >= 0 && room.Index < layout.Rooms.Count && IsKnown(room.Index))
            {
                rewardRooms.Add(room.Index);
                if (!view.Rewards.TryGetValue(room.Index, out (RewardKind Kind, Image Icon) mark) || mark.Kind != room.Reward)
                {
                    if (mark.Icon != null)
                    {
                        Destroy(mark.Icon.gameObject);
                    }

                    mark = (room.Reward, Icon(view.Content, RewardMapIcon(room.Reward)));
                    mark.Icon.transform.SetSiblingIndex(0); // under the ball dot
                    view.Rewards[room.Index] = mark;
                }

                mark.Icon.gameObject.SetActive(true);
                mark.Icon.rectTransform.anchoredPosition = layout.Rooms[room.Index].center * s;
            }
        }

        foreach (KeyValuePair<int, (RewardKind Kind, Image Icon)> pair in view.Rewards)
        {
            if (!rewardRooms.Contains(pair.Key))
            {
                pair.Value.Icon.gameObject.SetActive(false);
            }
        }

        // "?" on rooms that are known but not seen yet (a reward mark stands in for it).
        for (int r = 0; r < layout.Rooms.Count; r++)
        {
            bool show = !roomSeen[r] && r != layout.GreenRoom && IsKnown(r) // the flag already marks the green
                        && !rewardRooms.Contains(r);
            if (r >= view.Unknown.Count)
            {
                if (!show)
                {
                    continue;
                }

                while (view.Unknown.Count <= r)
                {
                    view.Unknown.Add(Icon(view.Content, "Map_Unknown"));
                }
            }

            Image icon = view.Unknown[r];
            icon.gameObject.SetActive(show);
            if (show)
            {
                icon.rectTransform.anchoredPosition = layout.Rooms[r].center * s;
            }
        }

        for (int r = layout.Rooms.Count; r < view.Unknown.Count; r++)
        {
            view.Unknown[r].gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------------ building helpers

    private MapView BuildView(string name, Transform parent, float scale)
    {
        MapView view = new MapView { Scale = scale };
        view.Root = NewRect(name, parent);
        view.Group = view.Root.gameObject.AddComponent<CanvasGroup>();
        view.Group.blocksRaycasts = false;
        view.Group.interactable = false;

        float inset = FrameBorder * PixelScale;
        view.Viewport = NewRect("Viewport", view.Root);
        view.Viewport.anchorMin = Vector2.zero;
        view.Viewport.anchorMax = Vector2.one;
        view.Viewport.offsetMin = new Vector2(inset, inset);
        view.Viewport.offsetMax = new Vector2(-inset, -inset);
        Image background = view.Viewport.gameObject.AddComponent<Image>();
        background.color = Background;
        background.raycastTarget = false;
        view.Viewport.gameObject.AddComponent<RectMask2D>();

        view.Content = NewRect("Map", view.Viewport);
        view.Content.anchorMin = view.Content.anchorMax = view.Content.pivot = Vector2.zero;
        view.Map = view.Content.gameObject.AddComponent<RawImage>();
        view.Map.raycastTarget = false;

        view.Skull = Icon(view.Content, "Map_Skull");
        view.Skull.gameObject.SetActive(false);
        view.Ball = NewRect("Ball", view.Content).gameObject.AddComponent<Image>();
        view.Ball.raycastTarget = false;
        view.Ball.rectTransform.anchorMin = view.Ball.rectTransform.anchorMax = Vector2.zero;
        view.Flag = Icon(view.Viewport, "Map_Flag");

        RectTransform frameRect = NewRect("Frame", view.Root);
        frameRect.anchorMin = Vector2.zero;
        frameRect.anchorMax = Vector2.one;
        frameRect.offsetMin = frameRect.offsetMax = Vector2.zero;
        Image frame = frameRect.gameObject.AddComponent<Image>();
        frame.sprite = art != null ? art.Find("Map_Frame") : null;
        frame.type = Image.Type.Sliced;
        frame.fillCenter = false;
        frame.raycastTarget = false;
        if (frame.sprite != null)
        {
            // Slice borders at PixelScale screen px per art px.
            frame.pixelsPerUnitMultiplier = 100f / (frame.sprite.pixelsPerUnit * PixelScale);
        }
        else
        {
            frame.enabled = false;
        }

        return view;
    }

    private static string RewardMapIcon(RewardKind kind)
    {
        string name = RoomRewards.IconName(kind);
        return name != null ? "Map_" + name : "Map_Unknown";
    }

    private Image Icon(Transform parent, string spriteName)
    {
        Image image = NewRect(spriteName, parent).gameObject.AddComponent<Image>();
        image.sprite = art != null ? art.Find(spriteName) : null;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = image.sprite != null ? image.sprite.rect.size * PixelScale : Vector2.one * 7f * PixelScale;
        return image;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
}
