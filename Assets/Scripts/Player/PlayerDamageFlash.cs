using System.Collections;
using UnityEngine;

[RequireComponent(typeof(PlayerSpriteTint))]
public class PlayerDamageFlash : MonoBehaviour
{
    [Header("Flash Settings")]
    public Color flashColor = Color.white;
    public float flashDuration = 0.1f;

    private PlayerSpriteTint tint;
    private Coroutine flashCoroutine;

    private void Awake() => tint = GetComponent<PlayerSpriteTint>();

    public void Flash()
    {
        if (!isActiveAndEnabled || tint == null)
            return;
        if (flashCoroutine != null)
            StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        tint.SetDamage(flashColor);
        yield return new WaitForSeconds(flashDuration);
        tint.SetDamage(null);
        flashCoroutine = null;
    }

    private void OnDisable()
    {
        if (flashCoroutine != null)
            StopCoroutine(flashCoroutine);
        flashCoroutine = null;
        if (tint != null)
            tint.SetDamage(null);
    }
}
