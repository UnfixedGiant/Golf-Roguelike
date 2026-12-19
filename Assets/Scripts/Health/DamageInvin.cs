using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DamageInvin : MonoBehaviour
{
    [SerializeField] private float invinsibilityDuration;
    private InvinController invinController;

    /// <summary>Seconds of invincibility after a hit (CourseGenerator shortens the ball's on later holes).</summary>
    public float Duration
    {
        get => invinsibilityDuration;
        set => invinsibilityDuration = Mathf.Max(0f, value);
    }

    void Awake()
    {
        invinController = GetComponent<InvinController>();
    }
    public void StartInvin()
    {
        invinController.StartInvin(invinsibilityDuration);
    }
}
