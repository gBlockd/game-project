using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerEnergy), typeof(PlayerHealth))]
public class PlayerHealingAbility : MonoBehaviour
{
    [Min(1)] public int healAmountPerTick = 1;
    [Min(0.01f)] public float healTickInterval = 0.2f;
    [Min(0.01f)] public float healDuration = 10f;

    private PlayerEnergy energy;
    private PlayerHealth health;
    private PlayerBerserkAbility berserk;
    private PlayerControlLock controlLock;
    private PlayerCapabilities capabilities;

    private double remainingTime;
    private double timeUntilTick;
    private int activeAmount;
    private float activeInterval;

    public bool IsHealing => remainingTime > 0f;
    public bool IsAvailable => capabilities != null &&
        capabilities.Has(PlayerCapability.Energy | PlayerCapability.Healing);

    // Values only: no reference to the outgoing player or its coroutines.
    internal readonly struct RoomState
    {
        public readonly double RemainingTime, TimeUntilTick;
        public readonly float Interval;
        public readonly int Amount;

        public RoomState(double remainingTime, double timeUntilTick, int amount, float interval)
        {
            RemainingTime = remainingTime;
            TimeUntilTick = timeUntilTick;
            Amount = amount;
            Interval = interval;
        }
    }

    private void Awake()
    {
        energy = GetComponent<PlayerEnergy>();
        health = GetComponent<PlayerHealth>();
        berserk = GetComponent<PlayerBerserkAbility>();
        controlLock = GetComponent<PlayerControlLock>();
    }

    private void OnEnable()
    {
        health.Died += CancelHealing;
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
            CancelHealing();
    }

    private void OnCapabilitiesChanged(PlayerCapability available)
    {
        if (!IsAvailable)
            CancelHealing();
    }

    private void OnDisable()
    {
        if (health != null)
            health.Died -= CancelHealing;
        if (capabilities != null)
            capabilities.Changed -= OnCapabilitiesChanged;
        capabilities = null;
        CancelHealing();
    }

    public void OnHeal(InputAction.CallbackContext context)
    {
        if (context.started)
            TryStartHealing();
    }

    public bool TryStartHealing()
    {
        if (!isActiveAndEnabled || !IsAvailable || IsHealing || health.IsDead ||
            (controlLock != null && controlLock.IsInputLocked) ||
            (berserk != null && berserk.IsActive) ||
            health.CurrentHealth >= health.MaxHealth || healAmountPerTick <= 0 ||
            !(healTickInterval > 0f) || float.IsInfinity(healTickInterval) ||
            !(healDuration > 0f) || float.IsInfinity(healDuration))
            return false;

        if (!energy.TryConsumeCharge())
            return false;

        activeAmount = healAmountPerTick;
        activeInterval = healTickInterval;
        remainingTime = healDuration;
        timeUntilTick = activeInterval;
        health.Heal(activeAmount); // Preserve the original immediate first tick.
        return true;
    }

    private void Update()
    {
        if (!IsHealing)
            return;
        if (health.IsDead || !IsAvailable)
        {
            CancelHealing();
            return;
        }
        if (controlLock != null && controlLock.HasLock(PlayerControlLock.Reason.SceneTransition))
            return;

        double elapsed = System.Math.Min(Time.deltaTime, remainingTime);
        // Resolve scheduled ticks, but never add a tick at/after expiration.
        while (timeUntilTick <= elapsed && timeUntilTick < remainingTime)
        {
            elapsed -= timeUntilTick;
            remainingTime -= timeUntilTick;
            timeUntilTick = activeInterval;
            health.Heal(activeAmount);
        }

        remainingTime -= elapsed;
        timeUntilTick -= elapsed;
        if (remainingTime <= 0f)
            CancelHealing();
    }

    internal RoomState CaptureRoomState() => IsHealing
        ? new RoomState(remainingTime, timeUntilTick, activeAmount, activeInterval)
        : default;

    internal void RestoreRoomState(RoomState state)
    {
        CancelHealing();
        if (!isActiveAndEnabled || !IsAvailable || health.IsDead ||
            !(state.RemainingTime > 0f) || !(state.Interval > 0f) || state.Amount <= 0)
            return;

        remainingTime = state.RemainingTime;
        timeUntilTick = System.Math.Max(0d, state.TimeUntilTick);
        activeAmount = state.Amount;
        activeInterval = state.Interval;
        // Do not consume a charge or apply a new immediate tick on restoration.
    }

    public void CancelHealing()
    {
        remainingTime = 0f;
        timeUntilTick = 0f;
        activeAmount = 0;
        activeInterval = 0f;
    }
}
