using System;
using UnityEngine;

/// <summary>A course the player can tee off on from the clubhouse (shown on the sign by its flag).</summary>
[Serializable]
public class CourseInfo
{
    public string name = "Forest";
    [Min(1)] public int difficulty = 1;

    public string Title => name.ToUpperInvariant();
    public string DifficultyLabel => $"DIFFICULTY {difficulty}";
}
