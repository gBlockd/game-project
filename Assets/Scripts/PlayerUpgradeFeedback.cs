using System.Collections;
using UnityEngine;

[RequireComponent(typeof(PlayerSpriteTint), typeof(PlayerControlLock))]
public class PlayerUpgradeFeedback : MonoBehaviour
{
    [Header("Upgrade Feedback")]
    public float freezeDuration = 0.75f;
    public Color flashColor = Color.green;
    public int flashCount = 3;
    public float flashInterval = 0.12f;

    private PlayerSpriteTint tint;
    private PlayerControlLock controlLock;
    private bool isPlayingFeedback;
    private Coroutine routine;

    private void Awake()
    {
        tint = GetComponent<PlayerSpriteTint>();
        controlLock = GetComponent<PlayerControlLock>();
    }

    public void PlayUpgradeFeedback()
    {
        if (!isActiveAndEnabled || isPlayingFeedback || controlLock == null)
            return;
        isPlayingFeedback = true;
        controlLock.Acquire(PlayerControlLock.Reason.UpgradeFeedback);
        routine = StartCoroutine(UpgradeFeedbackRoutine());
        if (!isPlayingFeedback)
            routine = null;
    }

    private IEnumerator UpgradeFeedbackRoutine()
    {
        float elapsed = 0f;
        int flashesCompleted = 0;
        float interval = Mathf.Max(0.01f, flashInterval);

        while (elapsed < freezeDuration)
        {
            if (tint != null && flashesCompleted < flashCount)
            {
                tint.SetUpgrade(flashColor);
                yield return new WaitForSeconds(interval);
                tint.SetUpgrade(null);
                yield return new WaitForSeconds(interval);
                elapsed += interval * 2f;
                flashesCompleted++;
            }
            else
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }
        FinishFeedback();
    }

    private void FinishFeedback()
    {
        routine = null;
        if (!isPlayingFeedback)
            return;
        isPlayingFeedback = false;
        if (tint != null)
            tint.SetUpgrade(null);
        if (controlLock != null)
            controlLock.Release(PlayerControlLock.Reason.UpgradeFeedback);
    }

    private void OnDisable()
    {
        if (routine != null)
            StopCoroutine(routine);
        FinishFeedback();
    }
}
