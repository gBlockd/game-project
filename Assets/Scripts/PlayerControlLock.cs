
using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class PlayerControlLock : MonoBehaviour
{
    [Flags]
    public enum Reason
    {
        None = 0,
        Pause = 1 << 0,
        HazardRecovery = 1 << 1,
        SceneTransition = 1 << 2,
        Respawn = 1 << 3,
        UpgradeFeedback = 1 << 4
    }

    private Reason activeLocks = Reason.None;

    private Rigidbody2D rb;
    private PlayerInput playerInput;
    private PlayerMovement movement;
    private PlayerAttack attack;
    private PlayerProjectileAttack projectileAttack;

    private bool inputWasEnabled;
    private bool movementWasEnabled;
    private bool attackWasEnabled;
    private bool projectileAttackWasEnabled;
    private bool physicsWasSimulated;

    public bool IsInputLocked =>
        activeLocks != Reason.None;

    public bool IsFrozen =>
        (activeLocks & ~Reason.Pause) != Reason.None;
    
    public bool HasLock(Reason reason)
    {
        return reason != Reason.None &&
            (activeLocks & reason) == reason;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        playerInput = GetComponent<PlayerInput>();
        movement = GetComponent<PlayerMovement>();
        attack = GetComponent<PlayerAttack>();
        projectileAttack =
            GetComponent<PlayerProjectileAttack>();
    }

    public void Acquire(Reason reason)
    {
        SetLock(reason, true);
    }

    public void Release(Reason reason)
    {
        SetLock(reason, false);
    }

    private void SetLock(Reason reason, bool locked)
    {
        bool wasInputLocked = IsInputLocked;
        bool wasFrozen = IsFrozen;

        if (locked)
            activeLocks |= reason;
        else
            activeLocks &= ~reason;

        if (!wasInputLocked && IsInputLocked)
        {
            if (playerInput != null)
            {
                inputWasEnabled = playerInput.enabled;
                playerInput.enabled = false;
            }

            ClearInputState();
        }

        if (!wasFrozen && IsFrozen)
            Freeze();

        if (wasFrozen && !IsFrozen)
            Unfreeze();

        if (wasInputLocked && !IsInputLocked)
        {
            if (playerInput != null)
                playerInput.enabled = inputWasEnabled;

            ClearInputState();
        }
    }

    public void ClearInputState()
    {
        if (movement != null)
            movement.ClearInputState();

        if (attack != null)
            attack.ClearInputState();

        if (projectileAttack != null)
            projectileAttack.ClearInputState();
    }

    private void Freeze()
    {
        if (movement != null)
        {
            movementWasEnabled = movement.enabled;
            movement.ResetMomentum();
            movement.enabled = false;
        }

        if (attack != null)
        {
            attackWasEnabled = attack.enabled;
            attack.CancelActiveHitbox();
            attack.enabled = false;
        }

        if (projectileAttack != null)
        {
            projectileAttackWasEnabled =
                projectileAttack.enabled;

            projectileAttack.enabled = false;
        }

        if (rb != null)
        {
            physicsWasSimulated = rb.simulated;

            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.simulated = false;
        }
    }

    private void Unfreeze()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.simulated = physicsWasSimulated;
        }

        if (movement != null)
            movement.enabled = movementWasEnabled;

        if (attack != null)
            attack.enabled = attackWasEnabled;

        if (projectileAttack != null)
        {
            projectileAttack.enabled =
                projectileAttackWasEnabled;
        }

        ClearInputState();
    }
}
