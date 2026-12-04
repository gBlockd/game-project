using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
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

    private readonly RunProgressionState progression = new RunProgressionState();
    private readonly RunLifeState life = new RunLifeState();

    private int activeSaveSlotIndex = -1;
    private bool shouldApplySavedSpawnOnNextSceneLoad;
    public int currentHealth => life.CurrentHealth;
    public int maxHealth => progression.MaxHealth;

    public int ActiveSaveSlotIndex => activeSaveSlotIndex;
    public bool HasActiveSaveSlot => activeSaveSlotIndex > 0;
    public bool HasFlightAbility => progression.FlightUnlocked;
    public bool HasDashAbility => progression.DashUnlocked;
    public bool HasInitialSpawn => progression.HasInitialSpawn;
    public string InitialSpawnSceneName => progression.InitialSpawnSceneName;
    public Vector3 InitialSpawnPosition => progression.InitialSpawnPosition;
    public bool HasCheckpoint => progression.HasCheckpoint;
    public string CheckpointSceneName => progression.CheckpointSceneName;
    public Vector3 CheckpointPosition => progression.CheckpointPosition;

    public event Action<string> ButtonActivated;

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
            UnlockFlight();
        if (startWithDashUnlocked)
            UnlockDash();

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    public bool SaveSlotExists(int slotIndex)
    {
        return SaveSystem.SaveSlotExists(slotIndex);
    }

    public void LoadOrCreateSaveSlot(int slotIndex, string fallbackStartSceneName)
    {
        if (slotIndex <= 0)
        {
            Debug.LogWarning("Save slot index must be greater than zero.");
            return;
        }

        SaveSlotData data = SaveSystem.LoadSlot(slotIndex);
        if (data == null)
        {
            data = SaveSystem.CreateNewSlot(slotIndex, fallbackStartSceneName,
                Mathf.Max(1, startingMaxHealth));
        }
        else if (string.IsNullOrWhiteSpace(data.newGameStartSceneName) &&
                 !string.IsNullOrWhiteSpace(fallbackStartSceneName))
        {
            data.newGameStartSceneName = fallbackStartSceneName;
            SaveSystem.SaveSlot(data);
        }

        progression.Apply(data);
        life.Reset(progression.MaxHealth);
        activeSaveSlotIndex = data.slotIndex;
        shouldApplySavedSpawnOnNextSceneLoad = false;
    }

    public bool DeleteSaveSlot(int slotIndex)
    {
        if (!SaveSystem.TryDeleteSlot(slotIndex))
            return false;

        if (activeSaveSlotIndex == slotIndex)
        {
            string fallback = progression.StartSceneName;
            activeSaveSlotIndex = -1;
            shouldApplySavedSpawnOnNextSceneLoad = false;
            progression.Reset(startingMaxHealth, fallback);
            life.Reset(progression.MaxHealth);
        }
        return true;
    }

    public bool SaveCurrentSlot()
    {
        if (!HasActiveSaveSlot)
            return false;

        SaveSystem.SaveSlot(progression.CreateSaveData(activeSaveSlotIndex));
        return true;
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
    public void UnlockAbility(PlayerAbilityType abilityType) => progression.UnlockAbility(abilityType);
    public bool IsAbilityUnlocked(PlayerAbilityType abilityType) => progression.IsAbilityUnlocked(abilityType);

    public void SetInitialSpawn(string sceneName, Vector3 respawnPosition)
    {
        if (progression.TrySetInitialSpawn(sceneName, respawnPosition))
            SaveCurrentSlot();
    }

    public void SetCheckpoint(string sceneName, Vector3 respawnPosition)
    {
        if (progression.TrySetCheckpoint(sceneName, respawnPosition))
            SaveCurrentSlot();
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

    public void ApplySavedSpawnAfterNextSceneLoad()
    {
        shouldApplySavedSpawnOnNextSceneLoad = true;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!shouldApplySavedSpawnOnNextSceneLoad)
            return;
        shouldApplySavedSpawnOnNextSceneLoad = false;
        StartCoroutine(ApplySavedSpawnAfterSceneLoad(scene));
    }

    private IEnumerator ApplySavedSpawnAfterSceneLoad(Scene scene)
    {
        yield return null;

        PlayerHealth player = FindAnyObjectByType<PlayerHealth>();
        if (player == null)
            yield break;

        bool hasSpawnPosition = progression.TryGetSpawnPosition(scene.name, out Vector3 spawnPosition);
        if (!hasSpawnPosition)
        {
            SpawnPoint defaultSpawnPoint = FindAnyObjectByType<SpawnPoint>();
            if (defaultSpawnPoint != null)
            {
                spawnPosition = defaultSpawnPoint.transform.position;
                hasSpawnPosition = true;
            }
        }
        if (!hasSpawnPosition)
            yield break;

        player.transform.position = spawnPosition;
        ResetPlayerMotion(player.gameObject);
        RestorePlayerVitals(player);
    }

    private void ResetPlayerMotion(GameObject playerObject)
    {
        Rigidbody2D rb = playerObject.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
        PlayerMovement movement = playerObject.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            movement.ResetMomentum();
            movement.RefreshUnlockedAbilityState();
        }
    }

    private void RestorePlayerVitals(PlayerHealth player)
    {
        player.ResetToFullHealth();
        PlayerEnergy playerEnergy = player.GetComponent<PlayerEnergy>();
        if (playerEnergy != null)
            playerEnergy.FillEnergyToMax();
    }
}
