using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class RunProgressionState
{
    private readonly HashSet<string> activatedButtons =
        new HashSet<string>(StringComparer.Ordinal);

    private readonly List<string> persistentDefeatedEnemyIds = new List<string>();

    public int MaxHealth { get; private set; } = 100;
    public bool FlightUnlocked { get; private set; }
    public bool DashUnlocked { get; private set; }
    public string StartSceneName { get; private set; }

    public bool HasInitialSpawn { get; private set; }
    public string InitialSpawnSceneName { get; private set; }
    public Vector3 InitialSpawnPosition { get; private set; }
    public bool HasCheckpoint { get; private set; }
    public string CheckpointSceneName { get; private set; }
    public Vector3 CheckpointPosition { get; private set; }

    public void Reset(int startingMaxHealth, string startSceneName)
    {
        SetMaxHealth(startingMaxHealth);
        FlightUnlocked = false;
        DashUnlocked = false;
        StartSceneName = startSceneName;
        HasInitialSpawn = false;
        InitialSpawnSceneName = string.Empty;
        InitialSpawnPosition = Vector3.zero;
        HasCheckpoint = false;
        CheckpointSceneName = string.Empty;
        CheckpointPosition = Vector3.zero;
        activatedButtons.Clear();
        persistentDefeatedEnemyIds.Clear();
    }

    public void SetMaxHealth(int value)
    {
        MaxHealth = Mathf.Max(1, value);
    }

    public bool IsAbilityUnlocked(PlayerAbilityType ability)
    {
        switch (ability)
        {
            case PlayerAbilityType.Flight: return FlightUnlocked;
            case PlayerAbilityType.Dash: return DashUnlocked;
            default: return false;
        }
    }

    public void UnlockAbility(PlayerAbilityType ability)
    {
        switch (ability)
        {
            case PlayerAbilityType.Flight: FlightUnlocked = true; break;
            case PlayerAbilityType.Dash: DashUnlocked = true; break;
        }
    }

    public bool TrySetInitialSpawn(string sceneName, Vector3 position)
    {
        if (string.IsNullOrWhiteSpace(sceneName) || HasInitialSpawn || HasCheckpoint)
            return false;

        InitialSpawnSceneName = sceneName;
        InitialSpawnPosition = position;
        HasInitialSpawn = true;
        return true;
    }

    public bool TrySetCheckpoint(string sceneName, Vector3 position)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return false;

        CheckpointSceneName = sceneName;
        CheckpointPosition = position;
        HasCheckpoint = true;
        return true;
    }

    public bool ActivateButton(string id)
    {
        return !string.IsNullOrWhiteSpace(id) && activatedButtons.Add(id);
    }

    public bool IsButtonActivated(string id)
    {
        return !string.IsNullOrWhiteSpace(id) && activatedButtons.Contains(id);
    }

    public string GetSpawnScene(string fallback)
    {
        if (HasCheckpoint && !string.IsNullOrWhiteSpace(CheckpointSceneName))
            return CheckpointSceneName;
        if (HasInitialSpawn && !string.IsNullOrWhiteSpace(InitialSpawnSceneName))
            return InitialSpawnSceneName;
        return string.IsNullOrWhiteSpace(StartSceneName) ? fallback : StartSceneName;
    }

    public bool TryGetSpawnPosition(string sceneName, out Vector3 position)
    {
        if (HasCheckpoint && string.Equals(sceneName, CheckpointSceneName, StringComparison.Ordinal))
        {
            position = CheckpointPosition;
            return true;
        }
        if (HasInitialSpawn && string.Equals(sceneName, InitialSpawnSceneName, StringComparison.Ordinal))
        {
            position = InitialSpawnPosition;
            return true;
        }
        position = Vector3.zero;
        return false;
    }

    public void Apply(SaveSlotData data)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));

        Reset(data.maxHealth, data.newGameStartSceneName);
        FlightUnlocked = data.flightUnlocked;
        DashUnlocked = data.dashUnlocked;
        HasInitialSpawn = data.hasInitialSpawn;
        InitialSpawnSceneName = data.initialSpawnSceneName;
        InitialSpawnPosition = data.initialSpawnPosition;
        HasCheckpoint = data.hasCheckpoint;
        CheckpointSceneName = data.checkpointSceneName;
        CheckpointPosition = data.checkpointPosition;

        if (data.activatedButtonIds != null)
        {
            foreach (string id in data.activatedButtonIds)
                ActivateButton(id);
        }
        if (data.persistentDefeatedEnemyIds != null)
            persistentDefeatedEnemyIds.AddRange(data.persistentDefeatedEnemyIds);
    }

    public SaveSlotData CreateSaveData(int slotIndex)
    {
        List<string> buttons = new List<string>(activatedButtons);
        buttons.Sort(StringComparer.Ordinal);

        return new SaveSlotData
        {
            slotIndex = slotIndex,
            isInUse = true,
            maxHealth = MaxHealth,
            flightUnlocked = FlightUnlocked,
            dashUnlocked = DashUnlocked,
            newGameStartSceneName = StartSceneName,
            hasInitialSpawn = HasInitialSpawn,
            initialSpawnSceneName = InitialSpawnSceneName,
            initialSpawnPosition = InitialSpawnPosition,
            hasCheckpoint = HasCheckpoint,
            checkpointSceneName = CheckpointSceneName,
            checkpointPosition = CheckpointPosition,
            activatedButtonIds = buttons,
            persistentDefeatedEnemyIds = new List<string>(persistentDefeatedEnemyIds)
        };
    }
}
