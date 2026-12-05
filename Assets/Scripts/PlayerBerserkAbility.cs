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
    private PlayerCombat combat;
    private float remainingTime;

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
            (controlLock != null && controlLock.IsInputLocked) ||
            !(berserkDuration > 0f) || float.IsInfinity(berserkDuration))
            return false;
        if (!energy.TryConsumeCharge())
            return false;

        BeginEffect(berserkDuration);
        return true;
    }

    private void BeginEffect(float duration)
    {
        remainingTime = duration;
        IsActive = true;
        combat.SetRangedMeleeForced(this, true);
        combat.SetProjectileBlocked(this, true);
        energy.SetGainBlocked(this, true);
        if (tint != null)
            tint.SetBerserk(berserkColor);
    }

    private void Update()
    {
        if (!IsActive)
            return;
        if (health.IsDead || !IsAvailable)
        {
            CancelBerserk();
            return;
        }
        if (controlLock != null && controlLock.HasLock(PlayerControlLock.Reason.SceneTransition))
            return;

        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
            CancelBerserk();
    }

    internal float CaptureRoomState() => IsActive ? remainingTime : 0f;

    internal void RestoreRoomState(float duration)
    {
        CancelBerserk();
        if (!isActiveAndEnabled || !IsAvailable || health.IsDead || combat == null ||
            !(duration > 0f) || float.IsInfinity(duration))
            return;

        // Restore the effect without spending a second charge or restarting its duration.
        BeginEffect(duration);
    }

    public void CancelBerserk()
    {
        remainingTime = 0f;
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
