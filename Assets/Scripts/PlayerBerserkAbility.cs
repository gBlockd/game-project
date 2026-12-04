using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerEnergy), typeof(PlayerHealth), typeof(PlayerSpriteTint))]
public class PlayerBerserkAbility : MonoBehaviour
{
    [Min(0.01f)] public float berserkDuration = 5f;
    public Color berserkColor = Color.red;

    private PlayerEnergy energy;
    private PlayerHealth health;
    private PlayerControlLock controlLock;
    private PlayerSpriteTint tint;
    private PlayerCapabilities capabilities;
    private Coroutine routine;
    private PlayerCombat combat;

    public bool IsActive { get; private set; }
    public bool IsAvailable => capabilities != null &&
        capabilities.Has(PlayerCapability.Energy | PlayerCapability.Berserk);

    private void Awake()
    {
        energy = GetComponent<PlayerEnergy>();
        health = GetComponent<PlayerHealth>();
        controlLock = GetComponent<PlayerControlLock>();
        tint = GetComponent<PlayerSpriteTint>();
        combat = GetComponent<PlayerCombat>();
    }

    private void OnEnable()
    {
        health.Died += CancelBerserk;
        BindCapabilities();
    }

    private void Start() => BindCapabilities();

    private void BindCapabilities()
    {
        PlayerCapabilities source = GameStateManager.Instance != null
            ? GameStateManager.Instance.Capabilities : null;
        if (capabilities != source)
        {
            if (capabilities != null)
                capabilities.Changed -= OnCapabilitiesChanged;
            capabilities = source;
            if (capabilities != null)
                capabilities.Changed += OnCapabilitiesChanged;
        }
        if (!IsAvailable)
            CancelBerserk();
    }

    private void OnCapabilitiesChanged(PlayerCapability available)
    {
        if (!IsAvailable)
            CancelBerserk();
    }

    private void OnDisable()
    {
        if (health != null)
            health.Died -= CancelBerserk;
        if (capabilities != null)
            capabilities.Changed -= OnCapabilitiesChanged;
        capabilities = null;
        CancelBerserk();
    }

    public void OnBoostAttack(InputAction.CallbackContext context)
    {
        if (context.started)
            TryStartBerserk();
    }

    public bool TryStartBerserk()
    {
        if (!isActiveAndEnabled || !IsAvailable || IsActive || health.IsDead || combat == null ||
            (controlLock != null && controlLock.IsInputLocked) || berserkDuration <= 0f)
            return false;
        if (!energy.TryConsumeCharge())
            return false;

        IsActive = true;
        combat.SetRangedMeleeForced(this, true);
        combat.SetProjectileBlocked(this, true);
        energy.SetGainBlocked(this, true);
        tint.SetBerserk(berserkColor);
        routine = StartCoroutine(BerserkRoutine(berserkDuration));
        return true;
    }

    private IEnumerator BerserkRoutine(float duration)
    {
        yield return new WaitForSeconds(duration);
        FinishBerserk();
    }

    public void CancelBerserk()
    {
        if (routine != null)
            StopCoroutine(routine);
        FinishBerserk();
    }

    private void FinishBerserk()
    {
        routine = null;
        if (!IsActive)
            return;
        IsActive = false;
        if (combat != null)
        {
            combat.SetRangedMeleeForced(this, false);
            combat.SetProjectileBlocked(this, false);
        }
        if (energy != null)
            energy.SetGainBlocked(this, false);
        if (tint != null)
            tint.SetBerserk(null);
    }
}
