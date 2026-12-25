using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; }

    [Header("Transition Timing")]
    public float blackScreenDuration = 1f;
    [Header("References")]
    public ScreenFader screenFader;

    private enum LoadKind { Room, SavedGame, Respawn, Menu }

    private sealed class Request
    {
        public LoadKind Kind;
        public string SceneName, EntranceId;
        public PlayerHealth Source;
        public ScreenFader Fader;
        public float DeathDelay, BlackDelay;
        public PlayerRoomState RoomState;
    }

    private Request active;
    private Request pendingRespawn;
    private bool awaitingScene;
    private PlayerHealth arrivingPlayer;

    public bool IsTransitioning => active != null;
    public bool IsRespawning => active?.Kind == LoadKind.Respawn || pendingRespawn != null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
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

    public static bool CanLoadScene(string sceneName)
    {
        return !string.IsNullOrWhiteSpace(sceneName) &&
            Application.CanStreamedLevelBeLoaded(sceneName);
    }

    private string ResolveSavedGameDestination(
        GameStateManager state,
        string fallbackScene)
    {
        if (state.HasCheckpoint)
        {
            if (CanLoadScene(state.CheckpointSceneName))
                return state.CheckpointSceneName;

            Debug.LogWarning(
                $"Saved checkpoint scene '{state.CheckpointSceneName}' " +
                "is unavailable. Trying an earlier spawn.",
                this
            );
        }

        if (state.HasInitialSpawn)
        {
            if (CanLoadScene(state.InitialSpawnSceneName))
                return state.InitialSpawnSceneName;

            Debug.LogWarning(
                $"Saved initial spawn scene '{state.InitialSpawnSceneName}' " +
                "is unavailable. Trying the starting scene.",
                this
            );
        }

        if (CanLoadScene(state.StartSceneName))
            return state.StartSceneName;

        return fallbackScene;
    }

    public void TransitionToScene(string sceneName, string entranceId)
    {
        if (IsTransitioning)
            return;
        if (!CanLoadScene(sceneName))
        {
            Debug.LogError($"Cannot load room '{sceneName}'.", this);
            return;
        }
        PlayerHealth player = FindInScene<PlayerHealth>(SceneManager.GetActiveScene());
        if (player == null || player.IsDead)
            return;
        PlayerControlLock control = player.GetComponent<PlayerControlLock>();
        if (control != null && control.IsFrozen)
            return;

        TryBegin(new Request
        {
            Kind = LoadKind.Room,
            SceneName = sceneName,
            EntranceId = entranceId,
            Source = player,
            Fader = screenFader,
            BlackDelay = blackScreenDuration
        });
    }

    public bool TryStartSavedGame(int slotIndex, string fallbackScene)
    {
        if (IsTransitioning || slotIndex <= 0 || !CanLoadScene(fallbackScene))
            return false;
        GameStateManager state = GameStateManager.Instance;
        if (state == null)
        {
            Debug.LogError("GameStateManager is missing.", this);
            return false;
        }

        if (!state.TryLoadOrCreateSaveSlot(
            slotIndex,
            fallbackScene))
        {
            Debug.LogError(
                $"Could not start save slot {slotIndex}.",
                this
            );

            return false;
        }

        string destination = ResolveSavedGameDestination(
            state,
            fallbackScene
        );

        return TryBegin(new Request
        {
            Kind = LoadKind.SavedGame,
            SceneName = destination
        });
    }

    public bool TryReturnToMenu(string sceneName)
    {
        if (IsTransitioning || !CanLoadScene(sceneName))
            return false;
        return TryBegin(new Request
        {
            Kind = LoadKind.Menu,
            SceneName = sceneName,
            Source = FindInScene<PlayerHealth>(SceneManager.GetActiveScene())
        });
    }

    public void RequestRespawn(PlayerHealth deadPlayer, float deathDelay,
        float blackDelay, ScreenFader fader)
    {
        if (deadPlayer == null || active?.Kind == LoadKind.Menu)
            return;
        if (active?.Kind == LoadKind.Respawn && active.Source == deadPlayer)
            return;
        if (pendingRespawn != null)
            return;

        Request request = new Request
        {
            Kind = LoadKind.Respawn,
            Source = deadPlayer,
            DeathDelay = deathDelay,
            BlackDelay = blackDelay,
            Fader = fader
        };
        if (IsTransitioning)
        {
            pendingRespawn = request;
            Acquire(deadPlayer, PlayerControlLock.Reason.Respawn);
            return;
        }
        TryBegin(request);
    }

    private bool TryBegin(Request request)
    {
        if (IsTransitioning)
            return false;
        active = request;
        Acquire(request.Source, ReasonFor(request));
        StartCoroutine(ProcessRequests());
        return true;
    }

    private IEnumerator ProcessRequests()
    {
        while (active != null)
        {
            Request request = active;
            if (request.Kind == LoadKind.Respawn)
                PrepareRespawn(request);
            yield return Execute(request);
            active = pendingRespawn;
            pendingRespawn = null;
        }
    }

    private void PrepareRespawn(Request request)
    {
        Scene scene = SceneManager.GetActiveScene();

        if (request.Source == null ||
            request.Source.gameObject.scene != scene)
        {
            request.Source = FindInScene<PlayerHealth>(scene);
        }

        GameStateManager state = GameStateManager.Instance;

        if (state != null &&
            (state.HasCheckpoint || state.HasInitialSpawn))
        {
            request.SceneName = ResolveSavedGameDestination(
                state,
                scene.name
            );
        }
        else
        {
            request.SceneName = scene.name;
        }
    }

    private IEnumerator Execute(Request request)
    {
        bool respawn = request.Kind == LoadKind.Respawn;
        PlayerControlLock.Reason reason = ReasonFor(request);
        arrivingPlayer = null;
        Acquire(request.Source, reason);

        if (respawn)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, request.DeathDelay));
            SetVisible(request.Source, false);
        }
        if (request.Fader != null)
            yield return request.Fader.FadeToBlack();
        if (request.Kind == LoadKind.Room)
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, request.BlackDelay));

        if (!respawn && pendingRespawn != null)
        {
            Acquire(request.Source, PlayerControlLock.Reason.Respawn);
            Release(request.Source, reason);
            yield break;
        }

        if (!CanLoadScene(request.SceneName))
        {
            yield return RecoverFromFailedLoad(request);
            yield break;
        }

        if (request.Kind == LoadKind.Room)
        {
            request.RoomState =
                PlayerRoomState.Capture(request.Source);
        }

        awaitingScene = true;
        AsyncOperation operation = BeginLoad(request.SceneName);
        if (operation == null)
        {
            awaitingScene = false;
            yield return RecoverFromFailedLoad(request);
            yield break;
        }
        yield return operation;
        awaitingScene = false;

        yield return null;
        PlayerHealth player = arrivingPlayer;
        if (request.Kind != LoadKind.Menu)
        {
            if (player == null)
                Debug.LogError($"No active PlayerHealth found in '{request.SceneName}'.", this);
            else if (pendingRespawn == null)
                RestoreArrivalState(request, player);
        }

        if (respawn)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, request.BlackDelay));
            SetVisible(player, true);
        }

        if (request.Fader != null && pendingRespawn == null)
            yield return request.Fader.FadeFromBlack();

        if (pendingRespawn != null)
        {
            if (player != null)
                Acquire(player, PlayerControlLock.Reason.Respawn);
            if (!respawn)
                Release(player, reason);
        }
        else
            Release(player, reason);
        arrivingPlayer = null;
    }

    private AsyncOperation BeginLoad(string sceneName)
    {
        try
        {
            return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        }
        catch (Exception exception)
        {
            Debug.LogError($"Scene load failed for '{sceneName}': {exception.Message}", this);
            return null;
        }
    }

    private IEnumerator RecoverFromFailedLoad(Request request)
    {
        Debug.LogError(
            $"Could not complete scene load '{request.SceneName}'.",
            this
        );

        if (request.Kind == LoadKind.Respawn &&
            request.Source != null)
        {
            PositionPlayer(request, request.Source);
            RestoreArrivalState(request, request.Source);
            SetVisible(request.Source, true);
        }

        if (request.Fader != null && pendingRespawn == null)
            yield return request.Fader.FadeFromBlack();

        Release(request.Source, ReasonFor(request));
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!awaitingScene || active == null || mode != LoadSceneMode.Single ||
            (scene.name != active.SceneName && scene.path != active.SceneName &&
             scene.path != active.SceneName + ".unity"))
            return;
        if (active.Kind == LoadKind.Menu)
            return;

        if (active.Kind == LoadKind.Respawn && GameStateManager.Instance != null)
            GameStateManager.Instance.ClearKilledEnemies();

        arrivingPlayer = FindInScene<PlayerHealth>(scene);

        if (arrivingPlayer == null)
            return;

        Acquire(arrivingPlayer, ReasonFor(active));

        if (active.Kind == LoadKind.Respawn)
            SetVisible(arrivingPlayer, false);

        if (pendingRespawn != null)
        {
            Acquire(
                arrivingPlayer,
                PlayerControlLock.Reason.Respawn
            );
        }

        PositionPlayer(active, arrivingPlayer);
    }

    private void PositionPlayer(Request request, PlayerHealth player)
    {
        Scene scene = player.gameObject.scene;
        Vector3 position = player.transform.position;

        if (request.Kind == LoadKind.Room)
        {
            SceneEntrance match = null;
            bool duplicate = false;

            if (!string.IsNullOrWhiteSpace(request.EntranceId))
            {
                foreach (SceneEntrance entrance in
                    FindObjectsByType<SceneEntrance>())
                {
                    if (entrance.gameObject.scene != scene ||
                        entrance.entranceId != request.EntranceId)
                    {
                        continue;
                    }

                    if (match != null)
                    {
                        duplicate = true;

                        Debug.LogError(
                            $"Duplicate entrance ID '{request.EntranceId}' " +
                            $"in scene '{scene.name}'. " +
                            "Using placed player position.",
                            entrance
                        );

                        break;
                    }

                    match = entrance;
                }
            }

            if (!duplicate)
            {
                if (match != null)
                {
                    position = match.transform.position;
                }
                else
                {
                    Debug.LogWarning(
                        $"No entrance '{request.EntranceId}' " +
                        $"in '{scene.name}'. " +
                        "Using placed player position.",
                        this
                    );
                }
            }
        }
        else
        {
            GameStateManager state = GameStateManager.Instance;
            if (state != null && state.TryGetSavedSpawnPosition(scene.name, out Vector3 savedPosition))
                position = savedPosition;
            else
            {
                SpawnPoint spawn = FindInScene<SpawnPoint>(scene);

                if (spawn != null)
                {
                    position = spawn.transform.position;
                }
                else if (request.Kind == LoadKind.Respawn &&
                         player == request.Source)
                {
                    PlayerHazardRecovery hazardRecovery =
                        player.GetComponent<PlayerHazardRecovery>();

                    if (hazardRecovery != null)
                    {
                        Vector2 safePosition =
                            hazardRecovery.RecoveryPosition;

                        position = new Vector3(
                            safePosition.x,
                            safePosition.y,
                            position.z
                        );
                    }
                }
            }
        }

        player.transform.position = position;
    }

    private void RestoreArrivalState(
        Request request,
        PlayerHealth player)
    {
        bool restoreVitals = request.Kind != LoadKind.Room;
        Vector3 position = player.transform.position;

        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
        }
        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            movement.ResetMomentum();
            if (restoreVitals)
                movement.RefreshUnlockedAbilityState();
        }
        PlayerHazardRecovery recovery = player.GetComponent<PlayerHazardRecovery>();
        if (recovery != null)
            recovery.SetRecoveryPosition(position);

        if (restoreVitals)
        {
            player.ResetToFullHealth();

            PlayerEnergy energy =
                player.GetComponent<PlayerEnergy>();

            if (energy != null)
                energy.RestoreRoomEnergy(0);
        }
        else
        {
            request.RoomState?.Restore(player);
        }
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (T component in UnityEngine.Object.FindObjectsByType<T>())
        {
            if (component.gameObject.scene == scene)
                return component;
        }
        return null;
    }

    private static PlayerControlLock.Reason ReasonFor(Request request) =>
        request.Kind == LoadKind.Respawn ? PlayerControlLock.Reason.Respawn :
        PlayerControlLock.Reason.SceneTransition;

    private static void Acquire(PlayerHealth player, PlayerControlLock.Reason reason)
    {
        if (player == null)
            return;
        PlayerControlLock control = player.GetComponent<PlayerControlLock>();
        if (control != null)
            control.Acquire(reason);
        else
            Debug.LogError("PlayerControlLock is missing.", player);
    }

    private static void Release(PlayerHealth player, PlayerControlLock.Reason reason)
    {
        if (player == null)
            return;
        PlayerControlLock control = player.GetComponent<PlayerControlLock>();
        if (control != null)
            control.Release(reason);
    }

    private static void SetVisible(PlayerHealth player, bool visible)
    {
        if (player == null)
            return;
        foreach (SpriteRenderer renderer in player.GetComponentsInChildren<SpriteRenderer>(true))
            renderer.enabled = visible;
    }
}