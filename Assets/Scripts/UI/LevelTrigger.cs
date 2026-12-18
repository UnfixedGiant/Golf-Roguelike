using System.Collections.Generic;
using UnityEngine;

public class LevelTrigger : MonoBehaviour
{
    private const int OptionsPerLevel = 3;

    private LevelUpUI levelUpUI;
    private ExperienceController experienceController;

    private BallAbilities ball;

    // Level-ups that arrived while the choice panel was already open.
    private int pendingLevelUps;

    private void Awake()
    {
        levelUpUI = FindObjectOfType<LevelUpUI>();
        experienceController = FindObjectOfType<ExperienceController>();
        ball = FindObjectOfType<BallAbilities>();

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

    // Up to 3 random blessings the ball can gain or upgrade (only the owned ones once it has
    // BallAbilities.MaxBlessings). With nothing left to offer, a heal stands in.
    private void TriggerLevelUp()
    {
        List<AbilityDefinition> pool = ball.OfferPool();

        int optionCount = Mathf.Min(OptionsPerLevel, pool.Count);
        if (optionCount == 0)
        {
            levelUpUI.ShowLevelUpUI(new[] { levelUpUI.SecondWindOption() });
            return;
        }

        LevelUpUI.LevelUpOption[] options = new LevelUpUI.LevelUpOption[optionCount];
        for (int i = 0; i < optionCount; i++)
        {
            int randomIndex = Random.Range(0, pool.Count);
            options[i] = levelUpUI.BlessingOption(pool[randomIndex]);
            pool.RemoveAt(randomIndex);
        }

        levelUpUI.ShowLevelUpUI(options);
    }
}
