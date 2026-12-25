using System;
using UnityEngine;

public class LockedDoor : MonoBehaviour
{
    [Header("Door")]
    public string buttonId;

    private GameStateManager state;

    private void OnEnable()
    {
        BindToState();
    }

    private void Start()
    {
        if (string.IsNullOrWhiteSpace(buttonId))
        {
            Debug.LogError(
                $"LockedDoor '{name}' has no button ID assigned.",
                this
            );

            return;
        }

        BindToState();
    }

    private void BindToState()
    {
        if (string.IsNullOrWhiteSpace(buttonId))
            return;

        if (state == null)
        {
            state = GameStateManager.Instance;
            if (state == null)
                return;
            state.ButtonActivated += OnButtonActivated;
        }
        UpdateDoorState();
    }

    private void OnDisable()
    {
        if (state != null)
            state.ButtonActivated -= OnButtonActivated;
        state = null;
    }

    private void OnButtonActivated(string id)
    {
        if (string.Equals(buttonId, id, StringComparison.Ordinal))
            UpdateDoorState();
    }

    public void UpdateDoorState()
    {
        if (GameStateManager.Instance != null &&
            GameStateManager.Instance.IsButtonActivated(buttonId))
            gameObject.SetActive(false);
    }
}
