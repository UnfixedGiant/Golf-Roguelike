using UnityEngine;
using TMPro;

public class LevelNumber : MonoBehaviour
{
    [SerializeField] private ExperienceController xpController;

    [SerializeField] private TMP_Text messageText;

    private void Start()
    {
        xpController.OnLevelUp.AddListener(Refresh);
        Refresh();
    }

    private void OnDestroy()
    {
        if (xpController != null)
        {
            xpController.OnLevelUp.RemoveListener(Refresh);
        }
    }

    // Only update the text when the level actually changes instead of every frame.
    private void Refresh()
    {
        messageText.SetText(xpController.CurrentLevel.ToString());
    }
}
