using UnityEngine;
using UnityEngine.Events;

public class ExperienceController : MonoBehaviour
{
    [SerializeField] private float currentExperience;
    [SerializeField] private float experienceToNextLevel;

    public float ExperienceProgressPercentage
    {
        get
        {
            return currentExperience / experienceToNextLevel;
        }
    }

    public int CurrentLevel { get; private set; } = 1;

    /// <summary>Scales all experience gained (Quick Study favor). The course's multiplier (RunState.CourseExperience) applies on top.</summary>
    public float ExperienceMultiplier { get; set; } = 1f;

    private bool exactGain;

    public UnityEvent OnLevelUp;
    public UnityEvent OnExperienceGained;


    /// <summary>
    /// Fill the bar to the next level exactly (no XP multiplier), so the level-up fires once and its
    /// card pick opens (the Head Start upgrade).
    /// </summary>
    public void GainLevel()
    {
        float missing = Mathf.Max(0f, experienceToNextLevel - currentExperience);
        exactGain = true;
        AddExperience(missing);
        exactGain = false;
    }

    public void AddExperience(float amountToAdd)
    {
        currentExperience += exactGain ? amountToAdd : amountToAdd * ExperienceMultiplier * RunState.CourseExperience;

        // A big chunk of XP can be worth more than one level, so keep levelling
        // until the remainder no longer fills the bar.
        bool levelledUp = false;
        while (currentExperience >= experienceToNextLevel)
        {
            currentExperience -= experienceToNextLevel;
            CurrentLevel++;
            experienceToNextLevel *= 1.175f; // at 1.1 five blessings were evolved by hole 15
            levelledUp = true;
            OnLevelUp.Invoke();
        }

        if (!levelledUp)
        {
            OnExperienceGained.Invoke();
        }
    }
}
