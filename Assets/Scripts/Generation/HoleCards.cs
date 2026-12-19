using UnityEngine;

/// <summary>The signature feature a hole card always builds (ObstaclePlanner.PlaceSetPiece).</summary>
public enum SetPiece
{
    None,
    OpeningDrive,       // a bunker pair and a tree
    Copse,              // tree clusters with a beehive
    MillPond,           // a big pond crossed by a footbridge
    RabbitRun,          // two warren pairs
    MushroomHollow,     // bounce mushrooms and a bumper
    TimberYard,         // rotten logs with a hollow-log shortcut
    OldMill,            // a windmill fed by a creek
    SprinklerLawn,      // a row of sprinklers on a slope
    BabblingBrook,      // creeks in up to three rooms
    GroundskeepersYard, // a mower lane, a slope and ball washers
    HiveGrove,          // beehives in a bush maze
    Gauntlet,           // slopes running into water, with a bumper
    IslandGreen,        // the cup ringed by water, with one bridge
    Ricochet,           // bumpers and mushrooms
    DeepWoods,          // dense trees and a beehive, darker light
    LongHaul,           // a creek, a windmill and a bunker
}

/// <summary>
/// A hole's fixed identity (PLAN.md 9b): its name (hole intro banner and the tee sign), a set
/// piece that is always built, obstacle kinds it favours (x3 weight), an enemy kind it makes more
/// likely, and an optional tint. Layouts stay random per run; the identity doesn't.
/// </summary>
public class HoleCard
{
    public string Name;
    public SetPiece Piece;
    public ObstacleKind Favoured;
    public EnemyKind Bias;
    /// <summary>Multiplied into the ground's colour (white: none).</summary>
    public Color Tint = Color.white;

    /// <summary>The obstacles the set piece places in its room, in order (MillPond and IslandGreen add their water first).</summary>
    public ObstacleKind[] Items
    {
        get
        {
            switch (Piece)
            {
                case SetPiece.OpeningDrive: return new[] { ObstacleKind.Sand, ObstacleKind.Sand, ObstacleKind.Tree };
                case SetPiece.Copse: return new[] { ObstacleKind.Beehive, ObstacleKind.Tree, ObstacleKind.Tree, ObstacleKind.Bush };
                case SetPiece.MillPond: return new[] { ObstacleKind.Bush, ObstacleKind.Bush };
                case SetPiece.RabbitRun: return new[] { ObstacleKind.Warren, ObstacleKind.Warren };
                case SetPiece.MushroomHollow: return new[] { ObstacleKind.Mushroom, ObstacleKind.Mushroom, ObstacleKind.Bumper, ObstacleKind.Mushroom };
                case SetPiece.TimberYard: return new[] { ObstacleKind.HollowLog, ObstacleKind.RottenLog, ObstacleKind.RottenLog, ObstacleKind.RottenLog };
                case SetPiece.OldMill: return new[] { ObstacleKind.Windmill, ObstacleKind.Creek };
                case SetPiece.SprinklerLawn: return new[] { ObstacleKind.Slope, ObstacleKind.Sprinkler, ObstacleKind.Sprinkler, ObstacleKind.Sprinkler };
                case SetPiece.BabblingBrook: return new[] { ObstacleKind.Creek, ObstacleKind.Bush };
                case SetPiece.GroundskeepersYard: return new[] { ObstacleKind.Mower, ObstacleKind.Slope };
                case SetPiece.HiveGrove: return new[] { ObstacleKind.Beehive, ObstacleKind.Beehive, ObstacleKind.Bush, ObstacleKind.Bush, ObstacleKind.Bush };
                case SetPiece.Gauntlet: return new[] { ObstacleKind.Slope, ObstacleKind.Water, ObstacleKind.Slope, ObstacleKind.Bumper };
                case SetPiece.Ricochet: return new[] { ObstacleKind.Bumper, ObstacleKind.Mushroom, ObstacleKind.Bumper, ObstacleKind.Mushroom };
                case SetPiece.DeepWoods: return new[] { ObstacleKind.Beehive, ObstacleKind.Tree, ObstacleKind.Tree, ObstacleKind.Tree };
                case SetPiece.LongHaul: return new[] { ObstacleKind.Creek, ObstacleKind.Windmill, ObstacleKind.Sand };
                default: return new ObstacleKind[0];
            }
        }
    }
}

/// <summary>
/// The Forest's hole cards, by hole number. Boss holes (3, 6, 9, 12, 15, 18, 23) have none: their
/// arena is their identity. Course 2 gets its own table with the course framework (PLAN.md 9a).
/// </summary>
public static class HoleCards
{
    public static HoleCard Forest(int hole)
    {
        switch (hole)
        {
            case 1: return Card("Opening Drive", SetPiece.OpeningDrive, ObstacleKind.Sand | ObstacleKind.Tree);
            case 2: return Card("The Copse", SetPiece.Copse, ObstacleKind.Tree | ObstacleKind.Bush);
            case 4: return Card("Mill Pond", SetPiece.MillPond, ObstacleKind.Water | ObstacleKind.Creek);
            case 5: return Card("Rabbit Run", SetPiece.RabbitRun, ObstacleKind.Warren, EnemyKind.Gopher);
            case 7: return Card("Mushroom Hollow", SetPiece.MushroomHollow, ObstacleKind.Mushroom | ObstacleKind.Bumper);
            case 8: return Card("Timber Yard", SetPiece.TimberYard, ObstacleKind.RottenLog | ObstacleKind.HollowLog);
            case 10: return Card("The Old Mill", SetPiece.OldMill, ObstacleKind.Windmill | ObstacleKind.Creek);
            case 11: return Card("Sprinkler Lawn", SetPiece.SprinklerLawn, ObstacleKind.Sprinkler | ObstacleKind.Slope);
            case 13: return Card("Babbling Brook", SetPiece.BabblingBrook, ObstacleKind.Creek | ObstacleKind.Water);
            case 14: return Card("Groundskeeper's Yard", SetPiece.GroundskeepersYard, ObstacleKind.Mower | ObstacleKind.Slope);
            case 16: return Card("Hive Grove", SetPiece.HiveGrove, ObstacleKind.Beehive | ObstacleKind.Bush);
            case 17: return Card("The Gauntlet", SetPiece.Gauntlet, ObstacleKind.Slope | ObstacleKind.Water | ObstacleKind.Bumper);
            case 19: return Card("Island Green", SetPiece.IslandGreen, ObstacleKind.Water);
            case 20: return Card("Ricochet", SetPiece.Ricochet, ObstacleKind.Bumper | ObstacleKind.Mushroom);
            case 21:
            {
                HoleCard woods = Card("Deep Woods", SetPiece.DeepWoods, ObstacleKind.Tree | ObstacleKind.Beehive);
                woods.Tint = new Color(0.78f, 0.86f, 0.8f, 1f);
                return woods;
            }
            case 22: return Card("Long Haul", SetPiece.LongHaul, ObstacleKind.Creek | ObstacleKind.Windmill);
            default: return null;
        }
    }

    private static HoleCard Card(string name, SetPiece piece, ObstacleKind favoured, EnemyKind bias = EnemyKind.None)
    {
        return new HoleCard { Name = name, Piece = piece, Favoured = favoured, Bias = bias };
    }
}
