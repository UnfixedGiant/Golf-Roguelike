using System;
using UnityEngine;

/// <summary>A course the player can tee off on from the clubhouse (shown on the sign above its bay).</summary>
[Serializable]
public class CourseInfo
{
    public string name = "Forest";
    [Min(1)] public int difficulty = 1;
    [Tooltip("Not playable yet: its bay's gate stays shut and its sign reads LOCKED.")]
    public bool locked;

    public string Title => locked ? "???" : name.ToUpperInvariant();
    public string DifficultyLabel => locked ? "LOCKED" : $"DIFFICULTY {difficulty}";
}
