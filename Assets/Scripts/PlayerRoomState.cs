/// <summary>
/// In-memory transfer of selected player state for one ordinary room transition.
/// Not saved to disk. Does not hold references to the old player or its components.
/// </summary>
internal sealed class PlayerRoomState
{
    private bool hasMovement;
    private float flightTime;
    private int dashCharges;
    private int energy;
    private PlayerHealingAbility.RoomState healing;
    private float berserkTime;

    private PlayerRoomState() { }

    public static PlayerRoomState Capture(PlayerHealth player)
    {
        if (player == null || player.IsDead)
            return null;

        var state = new PlayerRoomState();
        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            state.hasMovement = true;
            movement.CaptureRoomResources(out state.flightTime, out state.dashCharges);
        }

        PlayerEnergy energyComponent = player.GetComponent<PlayerEnergy>();
        if (energyComponent != null)
            state.energy = energyComponent.CurrentEnergy;

        PlayerHealingAbility healingComponent = player.GetComponent<PlayerHealingAbility>();
        if (healingComponent != null)
            state.healing = healingComponent.CaptureRoomState();

        PlayerBerserkAbility berserk = player.GetComponent<PlayerBerserkAbility>();
        if (berserk != null)
            state.berserkTime = berserk.CaptureRoomState();

        return state;
    }

    public void Restore(PlayerHealth player)
    {
        if (player == null || player.IsDead)
            return;

        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        if (hasMovement && movement != null)
            movement.RestoreRoomResources(flightTime, dashCharges);

        PlayerEnergy energyComponent = player.GetComponent<PlayerEnergy>();
        if (energyComponent != null)
            energyComponent.RestoreRoomEnergy(energy);

        // Restoration bypasses activation costs and restrictions on starting a new ability.
        // In particular, an existing heal may coexist with an existing berserk effect.
        PlayerHealingAbility healingComponent = player.GetComponent<PlayerHealingAbility>();
        if (healingComponent != null)
            healingComponent.RestoreRoomState(healing);

        PlayerBerserkAbility berserk = player.GetComponent<PlayerBerserkAbility>();
        if (berserk != null)
            berserk.RestoreRoomState(berserkTime);
    }
}
