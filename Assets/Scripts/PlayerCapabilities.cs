
using System;

[Flags]
public enum PlayerCapability
{
    None = 0,
    Flight = 1 << 0,
    Glide = 1 << 1,
    Dive = 1 << 2,
    Dash = 1 << 3,
    Energy = 1 << 4,
    EnergyDash = 1 << 5,
    Healing = 1 << 6,
    Berserk = 1 << 7,
    Projectile = 1 << 8,
    RangedMelee = 1 << 9,
    ProjectileMark = 1 << 10,
    MarkCombo = 1 << 11,
    MarkCooldownRefresh = 1 << 12,
    MarkEnergyBonus = 1 << 13
}

public sealed class PlayerCapabilities
{
    public PlayerCapability Current { get; private set; }

    public event Action<PlayerCapability> Changed;

    public bool Has(PlayerCapability capability)
    {
        return capability != PlayerCapability.None &&
            (Current & capability) == capability;
    }

    internal void Replace(PlayerCapability capabilities)
    {
        if (Current == capabilities)
            return;

        Current = capabilities;

        Changed?.Invoke(Current);
    }
}
