using UnityEngine;

public class MainMenuController : MonoBehaviour
{
    [Header("Panels")]
    public GameObject mainMenuPanel;
    public GameObject saveSlotPanel;
    public GameObject optionsPanel;

    [Header("Save Slots")]
    public string firstGameplaySceneName;

    public void ShowMainMenu()
    {
        mainMenuPanel.SetActive(true);
        saveSlotPanel.SetActive(false);
        optionsPanel.SetActive(false);
    }

    public void ShowSaveSlots()
    {
        mainMenuPanel.SetActive(false);
        saveSlotPanel.SetActive(true);
        optionsPanel.SetActive(false);
    }

    public void ShowOptions()
    {
        mainMenuPanel.SetActive(false);
        saveSlotPanel.SetActive(false);
        optionsPanel.SetActive(true);
    }

    public void StartSaveSlot1() => StartSaveSlot(1);
    public void StartSaveSlot2() => StartSaveSlot(2);
    public void StartSaveSlot3() => StartSaveSlot(3);
    public void StartFreshSaveSlot1() => StartFreshSaveSlot(1);
    public void StartFreshSaveSlot2() => StartFreshSaveSlot(2);
    public void StartFreshSaveSlot3() => StartFreshSaveSlot(3);
    public void ClearSaveSlot1() => ClearSaveSlot(1);
    public void ClearSaveSlot2() => ClearSaveSlot(2);
    public void ClearSaveSlot3() => ClearSaveSlot(3);

    public void StartSaveSlot(int slotIndex)
    {
        if (!CanStartSlot(slotIndex, out SceneTransitionManager flow))
            return;
        flow.TryStartSavedGame(slotIndex, firstGameplaySceneName);
    }

    public void StartFreshSaveSlot(int slotIndex)
    {
        if (!CanStartSlot(slotIndex, out SceneTransitionManager flow))
            return;
        if (!GameStateManager.Instance.DeleteSaveSlot(slotIndex))
            return;
        flow.TryStartSavedGame(slotIndex, firstGameplaySceneName);
    }

    public void ClearSaveSlot(int slotIndex)
    {
        if (slotIndex <= 0 ||
            (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning))
            return;
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.DeleteSaveSlot(slotIndex);
        else
            SaveSystem.TryDeleteSlot(slotIndex);
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    private bool CanStartSlot(int slotIndex, out SceneTransitionManager flow)
    {
        flow = SceneTransitionManager.Instance;
        if (slotIndex <= 0)
            return false;
        if (flow == null || GameStateManager.Instance == null)
        {
            Debug.LogError("The GameManager prefab must provide both scene flow and game state.", this);
            return false;
        }
        if (flow.IsTransitioning)
            return false;
        if (!SceneTransitionManager.CanLoadScene(firstGameplaySceneName))
        {
            Debug.LogWarning("First Gameplay Scene Name must identify a loadable scene.", this);
            return false;
        }
        return true;
    }
}
