using System.Collections.Generic;
using UnityEngine;

public class LevelTrigger : MonoBehaviour
{
    private const int OptionsPerLevel = 3;

    private LevelUpUI levelUpUI;
    private ExperienceController experienceController;

    // Level-ups that arrived while the choice panel was already open.
    private int pendingLevelUps;

    private readonly AbilityType[] allAbilities =
    {
        AbilityType.FireExplo,
        AbilityType.IceNova,
        // AbilityType.IceNovasomething: placeholder card text, left out of the pool until it is
        // designed (the Phase 5 blessings rework replaces this list).
    };

    private void Awake()
    {
        levelUpUI = FindObjectOfType<LevelUpUI>();
        experienceController = FindObjectOfType<ExperienceController>();

        experienceController.OnLevelUp.AddListener(QueueLevelUp);
        levelUpUI.OnOptionChosen += ShowNextLevelUp;
    }

    private void OnDestroy()
    {
        if (experienceController != null)
        {
            experienceController.OnLevelUp.RemoveListener(QueueLevelUp);
        }

        if (levelUpUI != null)
        {
            levelUpUI.OnOptionChosen -= ShowNextLevelUp;
        }
    }

    private void QueueLevelUp()
    {
        pendingLevelUps++;

        if (!levelUpUI.IsOpen)
        {
            ShowNextLevelUp();
        }
    }

    private void ShowNextLevelUp()
    {
        if (pendingLevelUps <= 0)
        {
            return;
        }

        pendingLevelUps--;
        TriggerLevelUp();
    }

    // Choosing up to 3 random abilities that the player can level.
    private void TriggerLevelUp()
    {
        List<AbilityType> pool = new List<AbilityType>(allAbilities);

        int optionCount = Mathf.Min(OptionsPerLevel, pool.Count);
        LevelUpUI.LevelUpOption[] options = new LevelUpUI.LevelUpOption[optionCount];

        for (int i = 0; i < optionCount; i++)
        {
            int randomIndex = Random.Range(0, pool.Count);

            options[i] = levelUpUI.AbilityOptions(pool[randomIndex]);

            pool.RemoveAt(randomIndex);
        }

        levelUpUI.ShowLevelUpUI(options);
    }
}
