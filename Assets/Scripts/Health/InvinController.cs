using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InvinController : MonoBehaviour
{
    private HealthController healthController;

    private void Awake()
    {
        healthController = GetComponent<HealthController>();

    }

    public void StartInvin(float invinsibilityDuration)
    {
        // Blessing hits don't start invincibility frames (see HealthController.TakeDamage).
        if (healthController != null && healthController.TakingBlessingDamage)
        {
            return;
        }

        StartCoroutine(InvinCoroutine(invinsibilityDuration));
    }

    private IEnumerator InvinCoroutine(float invinsibilityDuration)
    {
        healthController.IsInvincible = true;
        yield return new WaitForSeconds(invinsibilityDuration);
        healthController.IsInvincible = false;
    }
}
