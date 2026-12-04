using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerEnergy : MonoBehaviour
{
    [Header("Energy")]
    public int energyPerCharge = 100;
    public int maxCharges = 1;
    public int meleeHitEnergy = 5;
    public int projectileHitEnergy = 3;
    public int markedComboBonusEnergy = 3;

    private int currentEnergy;
    private PlayerCapabilities capabilities;
    private readonly HashSet<object> gainBlockers = new HashSet<object>();

    public bool IsAvailable => isActiveAndEnabled && capabilities != null &&
        capabilities.Has(PlayerCapability.Energy);
    public int EnergyPerCharge => Mathf.Max(0, energyPerCharge);
    public int MaxCharges => Mathf.Max(0, maxCharges);
    public int MaxEnergy => (int)Math.Min(int.MaxValue, (long)EnergyPerCharge * MaxCharges);
    public int CurrentEnergy => IsAvailable ? Mathf.Clamp(currentEnergy, 0, MaxEnergy) : 0;
    public int CurrentCharges => EnergyPerCharge > 0 ? CurrentEnergy / EnergyPerCharge : 0;
    public bool HasFullCharge => CurrentCharges > 0;
    public bool CanGainEnergy => IsAvailable && gainBlockers.Count == 0;

    public float CurrentChargeFill
    {
        get
        {
            if (EnergyPerCharge <= 0 || CurrentEnergy <= 0)
                return 0f;
            int remainder = CurrentEnergy % EnergyPerCharge;
            return remainder == 0 ? 1f : remainder / (float)EnergyPerCharge;
        }
    }

    private void Awake() => BindCapabilities();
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
        OnCapabilitiesChanged(capabilities != null ? capabilities.Current : PlayerCapability.None);
    }

    private void OnCapabilitiesChanged(PlayerCapability available)
    {
        if ((available & PlayerCapability.Energy) == 0)
            currentEnergy = 0;
    }

    private void OnDestroy()
    {
        if (capabilities != null)
            capabilities.Changed -= OnCapabilitiesChanged;
    }

    // Independent effects can block ordinary gain without blocking one another's cleanup.
    public void SetGainBlocked(object source, bool blocked)
    {
        if (source == null)
            return;
        if (blocked)
            gainBlockers.Add(source);
        else
            gainBlockers.Remove(source);
    }

    public void AddEnergy(int amount)
    {
        if (amount <= 0 || !CanGainEnergy)
            return;
        currentEnergy = (int)Math.Min(MaxEnergy, (long)CurrentEnergy + amount);
    }

    public void FillEnergyToMax()
    {
        if (IsAvailable)
            currentEnergy = MaxEnergy;
    }

    public bool TryConsumeEnergy(int amount)
    {
        if (!IsAvailable || amount <= 0 || CurrentEnergy < amount)
            return false;
        currentEnergy = CurrentEnergy - amount;
        return true;
    }

    public bool TryConsumeCharge() => TryConsumeEnergy(EnergyPerCharge);
}
