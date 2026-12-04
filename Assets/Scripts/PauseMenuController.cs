using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class PauseMenuController : MonoBehaviour
{
    [Header("Panels")]
    public GameObject pauseMenuPanel;
    public GameObject defaultPausePanel;
    public GameObject optionsPanel;

    [Header("Buttons")]
    public GameObject firstPauseButton;
    public GameObject firstOptionsButton;

    [Header("Scene Flow")]
    public string mainMenuSceneName = "Start_Menu";

    [Header("Input")]
    public bool listenForEscapeKey = true;
    public bool disableGameplayPlayerInput = true;

    private readonly List<PlayerControlLock> pausedPlayers =
    new List<PlayerControlLock>();

    private bool isPaused;
    private int lastPauseToggleFrame = -1;
    private float previousTimeScale = 1f;
    private CursorLockMode previousCursorLockMode;
    private bool previousCursorVisible;

    public bool IsPaused => isPaused;

    private void Awake()
    {
        HidePauseMenuImmediate();
    }

    private void Update()
    {
        if (!listenForEscapeKey || Keyboard.current == null)
            return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            TogglePause();
        }
    }

    /// <summary>
    /// Optional Input System callback for a Pause action.
    ///
    /// This is useful if you add a Pause action to PlayerControls. Leave
    /// listenForEscapeKey enabled unless this script is guaranteed to keep
    /// receiving the Pause action while gameplay PlayerInput is disabled.
    /// </summary>
    public void OnPause(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            TogglePause();
        }
    }

    public void TogglePause()
    {
        if (lastPauseToggleFrame == Time.frameCount)
            return;

        lastPauseToggleFrame = Time.frameCount;

        if (isPaused)
        {
            ResumeGame();
        }
        else
        {
            PauseGame();
        }
    }

    public void PauseGame()
    {
        if (isPaused ||
            (SceneTransitionManager.Instance != null &&
            SceneTransitionManager.Instance.IsTransitioning))
        {
            return;
        }

        isPaused = true;
        previousTimeScale = Time.timeScale;
        previousCursorLockMode = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        ClearGameplayInputBuffers();

        if (disableGameplayPlayerInput)
        {
            DisableGameplayInput();
        }

        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        ShowPauseRoot();
        ShowDefaultPauseMenu();
    }

    public void ResumeGame()
    {
        if (!isPaused)
            return;

        HidePauseMenuImmediate();
        RestoreGameplayInput();
        ClearGameplayInputBuffers();

        Time.timeScale = Mathf.Approximately(previousTimeScale, 0f) ? 1f : previousTimeScale;
        Cursor.lockState = previousCursorLockMode;
        Cursor.visible = previousCursorVisible;

        isPaused = false;
    }

    public void ShowDefaultPauseMenu()
    {
        if (defaultPausePanel != null)
        {
            defaultPausePanel.SetActive(true);
        }

        if (optionsPanel != null)
        {
            optionsPanel.SetActive(false);
        }

        SelectButton(firstPauseButton);
    }

    public void ShowOptions()
    {
        if (defaultPausePanel != null)
        {
            defaultPausePanel.SetActive(false);
        }

        if (optionsPanel != null)
        {
            optionsPanel.SetActive(true);
        }

        SelectButton(firstOptionsButton);
    }


    public void ExitToMainMenu()
    {
        SceneTransitionManager flow =
            SceneTransitionManager.Instance;

        if (flow == null)
        {
            Debug.LogError(
                "SceneTransitionManager is missing."
            );
            return;
        }

        if (!flow.TryReturnToMenu(mainMenuSceneName))
            return;

        HidePauseMenuImmediate();
        RestoreGameplayInput();
        ClearGameplayInputBuffers();

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        isPaused = false;
    }


    private void OnDestroy()
    {
        if (!isPaused)
            return;

        RestoreGameplayInput();
        Time.timeScale = Mathf.Approximately(previousTimeScale, 0f) ? 1f : previousTimeScale;
    }

    private void ShowPauseRoot()
    {
        if (pauseMenuPanel == null)
        {
            Debug.LogWarning("Pause Menu Panel is not assigned on PauseMenuController.");
            return;
        }

        pauseMenuPanel.SetActive(true);
    }

    private void HidePauseMenuImmediate()
    {
        if (optionsPanel != null)
        {
            optionsPanel.SetActive(false);
        }

        if (defaultPausePanel != null)
        {
            defaultPausePanel.SetActive(true);
        }

        if (pauseMenuPanel != null)
        {
            pauseMenuPanel.SetActive(false);
        }
    }

    private void DisableGameplayInput()
    {
        pausedPlayers.Clear();

        PlayerControlLock[] players =
            FindObjectsByType<PlayerControlLock>();

        foreach (PlayerControlLock player in players)
        {
            player.Acquire(PlayerControlLock.Reason.Pause);
            pausedPlayers.Add(player);
        }
    }

    private void RestoreGameplayInput()
    {
        foreach (PlayerControlLock player in pausedPlayers)
        {
            if (player != null)
            {
                player.Release(
                    PlayerControlLock.Reason.Pause
                );
            }
        }

        pausedPlayers.Clear();
    }

    private void ClearGameplayInputBuffers()
    {
        PlayerControlLock[] players =
            FindObjectsByType<PlayerControlLock>();

        foreach (PlayerControlLock player in players)
        {
            player.ClearInputState();
        }
    }

    private void SelectButton(GameObject button)
    {
        if (button == null || EventSystem.current == null)
            return;

        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(button);
    }
}
