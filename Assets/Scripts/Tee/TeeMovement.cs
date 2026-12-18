using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

public class TeeEnemy : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float rotationSpeed = 200f;
    [SerializeField] private float dashSpeed = 12f;
    [SerializeField] private float dashDuration = 0.2f;
    [SerializeField] private float dashCooldown = 1.5f;
    [Tooltip("Telegraph: the tee stops, squashes and shakes for this long before dashing.")]
    [SerializeField] private float windupDuration = 0.25f;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 25f;
    private ExperienceController playerXPController;



    private Rigidbody2D rb;
    private InDashRange inDashRange;
    private Vector2 targetDirection;

    private bool isDashing = false;
    private bool dashOnCooldown = false;

    /// <summary>True for the whole attack (wind-up and dash); rotation is locked meanwhile.</summary>
    public bool IsAttacking => isDashing;
    /// <summary>True only while moving fast (after the wind-up).</summary>
    public bool IsDashing { get; private set; }
    /// <summary>True during the telegraph before a dash.</summary>
    public bool IsWindingUp { get; private set; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        inDashRange = GetComponent<InDashRange>();
        playerXPController = FindObjectOfType<ExperienceController>();
    }

private void FixedUpdate()
{
    targetDirection = inDashRange.DirectionToPlayer;

    if (isDashing) return; // wind-up + dash: direction and facing are locked

    RotateTowardsTarget();

    if (inDashRange.DashRange && !dashOnCooldown)
    {
        rb.velocity = Vector2.zero; // stop moving before dash
        StartCoroutine(Dash());
    }
    else if (!inDashRange.DashRange) // only chase when outside dash range
    {
        rb.velocity = -transform.up * moveSpeed;
    }
    else
    {
        // in dash range but on cooldown — stop and wait
        rb.velocity = Vector2.zero;
    }
}

    private void RotateTowardsTarget()
    {
        if (targetDirection == Vector2.zero) return;

        Quaternion targetRotation = Quaternion.LookRotation(transform.forward, targetDirection);
        Quaternion flipped = targetRotation * Quaternion.Euler(0, 0, 180f);
        Quaternion rotation = Quaternion.RotateTowards(transform.rotation, flipped, rotationSpeed * Time.deltaTime);
        rb.SetRotation(rotation);
    }

    private IEnumerator Dash()
    {
        isDashing = true;
        dashOnCooldown = true;

        // Lock the direction at the start of the wind-up and face it, so the telegraph
        // shows exactly where the dash will go (and gives the player time to move).
        Vector2 dashDirection = targetDirection;
        if (dashDirection != Vector2.zero)
        {
            rb.SetRotation(Mathf.Atan2(dashDirection.y, dashDirection.x) * Mathf.Rad2Deg + 90f);
        }

        IsWindingUp = true;
        float elapsed = 0f;
        while (elapsed < windupDuration)
        {
            rb.velocity = Vector2.zero;
            rb.angularVelocity = 0f;
            elapsed += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }
        IsWindingUp = false;

        IsDashing = true;
        elapsed = 0f;

        while (elapsed < dashDuration)
        {
            rb.velocity = dashDirection * dashSpeed;
            elapsed += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }

        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0f;
        IsDashing = false;
        isDashing = false;

        yield return new WaitForSeconds(dashCooldown);
        dashOnCooldown = false;
    }

    private void OnDisable()
    {
        // Coroutines stop when the tee is disabled; don't come back stuck mid-attack.
        StopAllCoroutines();
        isDashing = false;
        dashOnCooldown = false;
        IsDashing = false;
        IsWindingUp = false;
    }

    public void AddXP()
    {
        playerXPController.AddExperience(experienceReward);
    }


}
