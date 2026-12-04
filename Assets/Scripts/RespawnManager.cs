using UnityEngine;

public class RespawnManager : MonoBehaviour
{
    public static RespawnManager Instance { get; private set; }

    [Header("Respawn Timing")]
    public float deathFreezeDuration = 1f;
    public float blackScreenDuration = 2f;
    [Header("References")]
    public ScreenFader screenFader;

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
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void HandlePlayerDeath(PlayerHealth deadPlayer)
    {
        if (deadPlayer == null)
            return;
        SceneTransitionManager flow = SceneTransitionManager.Instance;
        if (flow == null)
        {
            Debug.LogError("SceneTransitionManager is missing; cannot respawn.", this);
            return;
        }
        flow.RequestRespawn(deadPlayer, deathFreezeDuration,
            blackScreenDuration, screenFader);
    }
}
