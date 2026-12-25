using UnityEngine;

/// <summary>
/// Determines whether the player is supported by
/// a valid ground surface.
/// </summary>
public static class PlayerGroundProbe
{
    public static bool IsGrounded(
        Collider2D body,
        LayerMask groundLayer)
    {
        if (body == null || !body.enabled)
            return false;

        Rigidbody2D rb = body.attachedRigidbody;

        if (rb == null || !rb.simulated)
            return false;

        if (rb.linearVelocity.y > 0.1f)
            return false;

        ContactFilter2D filter = new ContactFilter2D();

        filter.useTriggers = false;
        filter.SetLayerMask(groundLayer);
        filter.SetNormalAngle(45f, 135f);

        return body.IsTouching(filter);
    }
}