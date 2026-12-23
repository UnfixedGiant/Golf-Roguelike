using System;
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
    BunnySlope,         // snowdrifts and ice patches
    Rink,               // bumpers and a tree in a room that's all ice
}

/// <summary>
/// A hole's fixed identity (PLAN.md 9b): its name (hole intro banner and the tee sign), a set
/// piece that is always built, obstacle kinds it favours (x3 weight), an enemy kind it makes more
/// likely, and an optional tint. Layouts stay random per run; the identity doesn't. Each course
/// lists its cards (CourseDefinition.holeCards, PLAN.md 9a).
/// </summary>
[Serializable]
public class HoleCard
{
    public int Hole;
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
                case SetPiece.BunnySlope: return new[] { ObstacleKind.Sand, ObstacleKind.Sand, ObstacleKind.IceSheet, ObstacleKind.IceSheet };
                case SetPiece.Rink: return new[] { ObstacleKind.Bumper, ObstacleKind.Tree, ObstacleKind.Bumper };
                default: return new ObstacleKind[0];
            }
        }
    }
}
