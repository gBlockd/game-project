using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class EnemySpriteTint : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private Color baseColor;

    private Color? markColor;
    private Color? damageColor;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        baseColor = spriteRenderer.color;
    }

    public void SetMark(Color? color)
    {
        markColor = color;
        Refresh();
    }

    public void SetDamage(Color? color)
    {
        damageColor = color;
        Refresh();
    }

    private void Refresh()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color =
                damageColor ??
                markColor ??
                baseColor;
        }
    }
}