using UnityEngine;

/// <summary>
/// A melee-activated button that opens a matching locked door.
/// 
/// Behavior:
/// - can be activated by the player's melee attack,
/// - only activates once,
/// - stores its activated state in the GameStateManager,
/// - remains activated after respawn/scene reload,
/// - flashes when struck to confirm hit detection.
/// </summary>
public class DoorButton : MonoBehaviour
{
    [Header("Button")]
    public string buttonId;

    private bool isActivated;
    private ButtonFlash buttonFlash;

    public bool IsActivated => isActivated;

    private void Awake()
    {
        buttonFlash = GetComponent<ButtonFlash>();
    }

    private void Start()
    {
        if (string.IsNullOrWhiteSpace(buttonId))
        {
            Debug.LogError(
                $"DoorButton '{name}' has no button ID assigned.",
                this
            );

            return;
        }

        if (GameStateManager.Instance != null && GameStateManager.Instance.IsButtonActivated(buttonId))
        {
            isActivated = true;
        }
    }

    public void Activate()
    {
        if (string.IsNullOrWhiteSpace(buttonId))
            return;

        if (buttonFlash != null)
        {
            buttonFlash.Flash();
        }

        if (isActivated)
            return;

        GameStateManager state = GameStateManager.Instance;

        if (state == null)
        {
            Debug.LogError(
                "DoorButton requires a GameStateManager.",
                this
            );

            return;
        }

        isActivated = true;
        state.SetButtonActivated(buttonId);
    }
}