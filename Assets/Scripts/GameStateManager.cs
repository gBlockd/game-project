using System;
using UnityEngine;
using UnityEngine.Serialization;

public class GameStateManager : MonoBehaviour
{
    public static GameStateManager Instance { get; private set; }

    [Header("Starting Player Health")]
    [FormerlySerializedAs("currentHealth")]
    [SerializeField] private int startingCurrentHealth = 100;
    [FormerlySerializedAs("maxHealth")]
    [SerializeField, Min(1)] private int startingMaxHealth = 100;

    [Header("Initial Abilities (Direct Scene Startup)")]
    [FormerlySerializedAs("flightUnlocked")]
    [SerializeField] private bool startWithFlightUnlocked;
    [FormerlySerializedAs("dashUnlocked")]
    [SerializeField] private bool startWithDashUnlocked;

    private readonly RunProgressionState progression =
        new RunProgressionState();
    private readonly RunLifeState life =
        new RunLifeState();
    public PlayerCapabilities Capabilities { get; } =
        new PlayerCapabilities();

    private int activeSaveSlotIndex = -1;
    public int currentHealth => life.CurrentHealth;
    public int maxHealth => progression.MaxHealth;

    public int ActiveSaveSlotIndex => activeSaveSlotIndex;
    public bool HasActiveSaveSlot => activeSaveSlotIndex > 0;
    public bool HasFlightAbility =>
        Capabilities.Has(PlayerCapability.Flight);
    public bool HasDashAbility =>
        Capabilities.Has(PlayerCapability.Dash);
    public bool HasInitialSpawn => progression.HasInitialSpawn;
    public string InitialSpawnSceneName => progression.InitialSpawnSceneName;
    public Vector3 InitialSpawnPosition => progression.InitialSpawnPosition;
    public bool HasCheckpoint => progression.HasCheckpoint;
    public string CheckpointSceneName => progression.CheckpointSceneName;
    public Vector3 CheckpointPosition => progression.CheckpointPosition;

    public event Action<string> ButtonActivated;

    private void RefreshLegacyCapabilities()
    {
        // Mechanics that currently have no unlock requirement.
        PlayerCapability available =
            PlayerCapability.Dive |
            PlayerCapability.Energy |
            PlayerCapability.Healing |
            PlayerCapability.Berserk |
            PlayerCapability.Projectile |
            PlayerCapability.RangedMelee |
            PlayerCapability.ProjectileMark |
            PlayerCapability.MarkCombo |
            PlayerCapability.MarkCooldownRefresh |
            PlayerCapability.MarkEnergyBonus;

        // Mechanics currently unlocked through the flight pickup.
        if (progression.FlightUnlocked)
        {
            available |= PlayerCapability.Flight |
                         PlayerCapability.Glide;
        }

        // Mechanics currently unlocked through the dash pickup.
        if (progression.DashUnlocked)
        {
            available |= PlayerCapability.Dash |
                         PlayerCapability.EnergyDash;
        }

        Capabilities.Replace(available);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        progression.Reset(startingMaxHealth, string.Empty);
        life.SetHealth(startingCurrentHealth, progression.MaxHealth);
        if (startWithFlightUnlocked)
            progression.UnlockAbility(PlayerAbilityType.Flight);

        if (startWithDashUnlocked)
            progression.UnlockAbility(PlayerAbilityType.Dash);

        RefreshLegacyCapabilities();

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;
        Instance = null;
    }

    public bool SaveSlotExists(int slotIndex)
    {
        return SaveSystem.SaveSlotExists(slotIndex);
    }


    public bool TryLoadOrCreateSaveSlot(
        int slotIndex,
        string fallbackStartSceneName)
    {
        if (slotIndex <= 0)
            return false;

        SaveSystem.LoadResult result =
            SaveSystem.TryLoadSlot(
                slotIndex,
                out SaveSlotData data
            );

        switch (result)
        {
            case SaveSystem.LoadResult.Failed:
                return false;

            case SaveSystem.LoadResult.Missing:
                if (!SaveSystem.TryCreateNewSlot(
                    slotIndex,
                    fallbackStartSceneName,
                    Mathf.Max(1, startingMaxHealth),
                    out data))
                {
                    return false;
                }
                break;
        }

        if (string.IsNullOrWhiteSpace(
            data.newGameStartSceneName))
        {
            data.newGameStartSceneName =
                fallbackStartSceneName;
        }

        progression.Apply(data);
        life.Reset(progression.MaxHealth);
        activeSaveSlotIndex = data.slotIndex;

        RefreshLegacyCapabilities();

        return true;
    }


    public bool DeleteSaveSlot(int slotIndex)
    {
        if (!SaveSystem.TryDeleteSlot(slotIndex))
            return false;

        if (activeSaveSlotIndex == slotIndex)
        {
            string fallback = progression.StartSceneName;

            activeSaveSlotIndex = -1;

            progression.Reset(startingMaxHealth, fallback);
            life.Reset(progression.MaxHealth);

            RefreshLegacyCapabilities();
        }
        return true;
    }

    public bool SaveCurrentSlot()
    {
        if (!HasActiveSaveSlot)
            return false;

        return SaveSystem.TrySaveSlot(
            progression.CreateSaveData(
                activeSaveSlotIndex
            )
        );
    }

    public void SetHealth(int newCurrentHealth, int newMaxHealth)
    {
        progression.SetMaxHealth(newMaxHealth);
        life.SetHealth(newCurrentHealth, progression.MaxHealth);
    }

    public void ResetHealthToFull()
    {
        life.SetHealth(progression.MaxHealth, progression.MaxHealth);
    }

    public void RegisterKilledEnemy(string enemyId) => life.RegisterKilledEnemy(enemyId);
    public bool IsEnemyKilled(string enemyId) => life.IsEnemyKilled(enemyId);
    public void ClearKilledEnemies() => life.ClearKilledEnemies();
    public void UnlockFlight() => UnlockAbility(PlayerAbilityType.Flight);
    public void UnlockDash() => UnlockAbility(PlayerAbilityType.Dash);
    public void UnlockAbility(PlayerAbilityType abilityType)
    {
        progression.UnlockAbility(abilityType);

        RefreshLegacyCapabilities();
    }
    public bool IsAbilityUnlocked(PlayerAbilityType abilityType) => progression.IsAbilityUnlocked(abilityType);

    public void SetInitialSpawn(
    string sceneName,
    Vector3 respawnPosition)
    {
        if (!progression.TrySetInitialSpawn(
            sceneName, respawnPosition))
        {
            return;
        }

        if (HasActiveSaveSlot && !SaveCurrentSlot())
        {
            Debug.LogWarning(
                "Initial spawn registered in memory, " +
                "but could not be saved to disk."
            );
        }
    }

    public void SetCheckpoint(
        string sceneName,
        Vector3 respawnPosition)
    {
        if (!progression.TrySetCheckpoint(
            sceneName, respawnPosition))
        {
            return;
        }

        if (HasActiveSaveSlot && !SaveCurrentSlot())
        {
            Debug.LogWarning(
                "Checkpoint activated in memory, " +
                "but could not be saved to disk."
            );
        }
    }

    public void SetButtonActivated(string buttonId)
    {
        if (progression.ActivateButton(buttonId))
            ButtonActivated?.Invoke(buttonId);
    }

    public bool IsButtonActivated(string buttonId) => progression.IsButtonActivated(buttonId);

    public string GetSceneNameForCurrentSave(string fallbackStartSceneName)
    {
        return progression.GetSpawnScene(fallbackStartSceneName);
    }

    public bool TryGetSavedSpawnPosition(string sceneName, out Vector3 position)
    {
        return progression.TryGetSpawnPosition(sceneName, out position);
    }
}
