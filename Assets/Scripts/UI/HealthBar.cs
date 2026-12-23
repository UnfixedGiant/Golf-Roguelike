using UnityEngine;
using UnityEngine.UI;

public class HealthBar : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private HealthController playerHealthController;
    [SerializeField] private RectMask2D rectMask;

    [Header("Fill Region (fraction of the bar art's width)")]
    [SerializeField, Range(0f, 1f)] private float fillStart = 9f / 48f;
    [SerializeField, Range(0f, 1f)] private float fillEnd = 46f / 48f;

    [Header("Animation")]
    [SerializeField] private float fillSpeed = 14f;
    [Tooltip("The trail shows how much was just lost, then drains after this delay.")]
    [SerializeField] private float trailDelay = 0.35f;
    [SerializeField] private float trailDrainPerSecond = 0.8f;
    [SerializeField] private Color trailColor = new Color(1f, 1f, 1f, 0.45f);

    private RectMask2D trailMask;
    private RectMask2D shieldMask; // Grace's shield, over the health; made the first time there is one
    private float fullWidth;
    private float shown;
    private float trail;
    private float trailHoldUntil;

    private void Start()
    {
        fullWidth = rectMask.GetComponent<RectTransform>().rect.width;
        trailMask = UIBarUtility.CloneBehind(rectMask, trailColor, "Damage Trail");

        shown = trail = playerHealthController.RemainingHealthPercentage;
        playerHealthController.OnDamaged.AddListener(HoldTrail);
        playerHealthController.OnDeath.AddListener(HoldTrail);
        Apply();
    }

    private void OnDestroy()
    {
        if (playerHealthController != null)
        {
            playerHealthController.OnDamaged.RemoveListener(HoldTrail);
            playerHealthController.OnDeath.RemoveListener(HoldTrail);
        }
    }

    private void HoldTrail()
    {
        trailHoldUntil = Time.unscaledTime + trailDelay;
    }

    // Unscaled time so the bar keeps animating while the game is paused or in hit-stop.
    private void Update()
    {
        float target = playerHealthController.RemainingHealthPercentage;
        float dt = Time.unscaledDeltaTime;

        shown = UIBarUtility.Smooth(shown, target, fillSpeed, dt);

        if (trail < shown)
        {
            trail = shown; // healing: no trail
        }
        else if (Time.unscaledTime >= trailHoldUntil)
        {
            trail = Mathf.MoveTowards(trail, shown, trailDrainPerSecond * dt);
        }

        Apply();
    }

    private void Apply()
    {
        float shield = playerHealthController.Shield;
        if (shield > 0f && shieldMask == null)
        {
            shieldMask = UIBarUtility.CloneBehind(rectMask, ChoiceScreen.Gold, "Shield");
            shieldMask.transform.SetSiblingIndex(rectMask.transform.GetSiblingIndex() + 1);
        }

        if (shieldMask != null)
        {
            shieldMask.gameObject.SetActive(shield > 0f);
            UIBarUtility.SetFill(shieldMask, fullWidth, fillStart, fillEnd, shield / playerHealthController.MaximumHealth);
        }

        UIBarUtility.SetFill(rectMask, fullWidth, fillStart, fillEnd, shown);
        UIBarUtility.SetFill(trailMask, fullWidth, fillStart, fillEnd, trail);
    }
}
