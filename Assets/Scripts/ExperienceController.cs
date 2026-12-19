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

    /// <summary>Scales all experience gained (Quick Study favor).</summary>
    public float ExperienceMultiplier { get; set; } = 1f;

    public UnityEvent OnLevelUp;
    public UnityEvent OnExperienceGained;


    public void AddExperience(float amountToAdd)
    {
        currentExperience += amountToAdd * ExperienceMultiplier;

        // A big chunk of XP can be worth more than one level, so keep levelling
        // until the remainder no longer fills the bar.
        bool levelledUp = false;
        while (currentExperience >= experienceToNextLevel)
        {
            currentExperience -= experienceToNextLevel;
            CurrentLevel++;
            experienceToNextLevel *= 1.15f;
            levelledUp = true;
            OnLevelUp.Invoke();
        }

        if (!levelledUp)
        {
            OnExperienceGained.Invoke();
        }
    }
}
