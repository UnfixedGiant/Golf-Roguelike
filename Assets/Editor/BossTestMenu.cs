using UnityEditor;

/// <summary>
/// Golf > Test Boss: start a run straight on a boss hole with the chosen boss (see BossTest). Outside
/// Play mode it enters Play mode with the open scene (have the game scene open); in Play mode it
/// restarts the run from wherever the game is. Test runs save nothing.
/// </summary>
public static class BossTestMenu
{
    private const string Root = "Golf/Test Boss/";

    [MenuItem(Root + "Golf Cart (hole 9)", false, 1)]
    private static void GolfCart() => Launch(9, BossKind.GolfCart);

    [MenuItem(Root + "Golf Cart, hard (hole 18)", false, 2)]
    private static void GolfCartHard() => Launch(18, BossKind.GolfCart);

    [MenuItem(Root + "The Snowplow (hole 9)", false, 3)]
    private static void Snowplow() => Launch(9, BossKind.Snowplow);

    [MenuItem(Root + "The Snowplow, hard (hole 18)", false, 4)]
    private static void SnowplowHard() => Launch(18, BossKind.Snowplow);

    [MenuItem(Root + "Tee Rex (hole 3)", false, 20)]
    private static void TeeRex() => Launch(3, BossKind.TeeRex);

    [MenuItem(Root + "Gopher Queen (hole 3)", false, 21)]
    private static void GopherQueen() => Launch(3, BossKind.GopherQueen);

    [MenuItem(Root + "Windsock (hole 3)", false, 22)]
    private static void Windsock() => Launch(3, BossKind.Windsock);

    [MenuItem(Root + "Lighthouse (hole 6)", false, 23)]
    private static void Lighthouse() => Launch(6, BossKind.Lighthouse);

    [MenuItem(Root + "The Snow Baron (hole 3)", false, 24)]
    private static void SnowBaron() => Launch(3, BossKind.SnowBaron);

    [MenuItem(Root + "The Emperor (hole 3)", false, 25)]
    private static void Emperor() => Launch(3, BossKind.Emperor);

    [MenuItem(Root + "Two bosses (hole 24)/Tee Rex + Gopher Queen", false, 40)]
    private static void FinaleTeeRexGopherQueen() => Launch(24, BossKind.TeeRex, BossKind.GopherQueen);

    [MenuItem(Root + "Two bosses (hole 24)/Tee Rex + Windsock", false, 41)]
    private static void FinaleTeeRexWindsock() => Launch(24, BossKind.TeeRex, BossKind.Windsock);

    [MenuItem(Root + "Two bosses (hole 24)/Tee Rex + Lighthouse", false, 42)]
    private static void FinaleTeeRexLighthouse() => Launch(24, BossKind.TeeRex, BossKind.Lighthouse);

    [MenuItem(Root + "Two bosses (hole 24)/Gopher Queen + Windsock", false, 43)]
    private static void FinaleGopherQueenWindsock() => Launch(24, BossKind.GopherQueen, BossKind.Windsock);

    [MenuItem(Root + "Two bosses (hole 24)/Gopher Queen + Lighthouse", false, 44)]
    private static void FinaleGopherQueenLighthouse() => Launch(24, BossKind.GopherQueen, BossKind.Lighthouse);

    [MenuItem(Root + "Two bosses (hole 24)/Windsock + Lighthouse", false, 45)]
    private static void FinaleWindsockLighthouse() => Launch(24, BossKind.Windsock, BossKind.Lighthouse);

    [MenuItem(Root + "Two bosses (hole 24)/Emperor + Windsock", false, 46)]
    private static void FinaleEmperorWindsock() => Launch(24, BossKind.Emperor, BossKind.Windsock);

    [MenuItem(Root + "Two bosses (hole 24)/Emperor + Lighthouse", false, 47)]
    private static void FinaleEmperorLighthouse() => Launch(24, BossKind.Emperor, BossKind.Lighthouse);

    [MenuItem(Root + "Two bosses (hole 24)/Snow Baron + Windsock", false, 48)]
    private static void FinaleSnowBaronWindsock() => Launch(24, BossKind.SnowBaron, BossKind.Windsock);

    [MenuItem(Root + "Two bosses (hole 24)/Snow Baron + Lighthouse", false, 49)]
    private static void FinaleSnowBaronLighthouse() => Launch(24, BossKind.SnowBaron, BossKind.Lighthouse);

    [MenuItem(Root + "Two bosses (hole 24)/Emperor + Snow Baron", false, 50)]
    private static void FinaleEmperorSnowBaron() => Launch(24, BossKind.Emperor, BossKind.SnowBaron);

    private static void Launch(int hole, params BossKind[] kinds)
    {
        if (EditorApplication.isPlaying)
        {
            BossTest.Restart(hole, kinds);
            return;
        }

        // Statics are wiped on entering Play mode, so the request waits in SessionState for BossTest.
        SessionState.SetString(BossTest.PendingKey, hole + ":" + string.Join(",", kinds));
        EditorApplication.EnterPlaymode();
    }
}
