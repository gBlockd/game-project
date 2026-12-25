using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class PlayerSpriteTint : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private Color baseColor;
    private Color? berserkColor, upgradeColor, damageColor;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        baseColor = spriteRenderer.color;
    }

    public void SetBerserk(Color? color)
    {
        berserkColor = color;
        Refresh();
    }

    public void SetUpgrade(Color? color)
    {
        upgradeColor = color;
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
            spriteRenderer.color = damageColor ?? upgradeColor ?? berserkColor ?? baseColor;
    }
}
