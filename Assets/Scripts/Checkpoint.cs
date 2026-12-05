using UnityEngine;
using UnityEngine.SceneManagement;

public class Checkpoint : MonoBehaviour
{
    [Header("Checkpoint")]
    public Transform respawnPoint;

    private CheckpointFlash checkpointFlash;

    private void Awake()
    {
        checkpointFlash = GetComponent<CheckpointFlash>();
    }

    public void Activate(PlayerHealth playerHealth)
    {
        if (playerHealth == null)
            return;

        playerHealth.ResetToFullHealth();

        Vector3 respawnPosition = respawnPoint != null
            ? respawnPoint.position
            : transform.position;

        if (GameStateManager.Instance != null)
        {
            GameStateManager.Instance.SetCheckpoint(
                SceneManager.GetActiveScene().name,
                respawnPosition
            );
        }

        if (checkpointFlash != null)
        {
            checkpointFlash.Flash();
        }
    }
}
