
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(EnemySpriteTint))]
public class EnemyMark : MonoBehaviour
{
    [Header("Visuals")]
    public Color markColor = Color.green;

    private EnemySpriteTint tint;
    private bool isMarked;
    private Coroutine markCoroutine;

    public bool IsMarked => isMarked;
    public Color MarkColor => markColor;

    private void Awake()
    {
        tint = GetComponent<EnemySpriteTint>();
    }

    public void ApplyMark(float duration)
    {
        if (!isActiveAndEnabled || duration <= 0f)
            return;

        if (markCoroutine != null)
            StopCoroutine(markCoroutine);

        markCoroutine = StartCoroutine(
            MarkRoutine(duration)
        );
    }

    public bool ConsumeMark()
    {
        if (!isMarked)
            return false;

        ClearMark();
        return true;
    }

    private IEnumerator MarkRoutine(float duration)
    {
        SetMarked(true);

        yield return new WaitForSeconds(duration);

        SetMarked(false);
        markCoroutine = null;
    }

    private void SetMarked(bool marked)
    {
        isMarked = marked;

        if (tint != null)
            tint.SetMark(marked ? markColor : (Color?)null);
    }

    private void ClearMark()
    {
        if (markCoroutine != null)
            StopCoroutine(markCoroutine);

        markCoroutine = null;
        SetMarked(false);
    }

    private void OnDisable()
    {
        ClearMark();
    }
}