using UnityEngine;

public static class PlayerGroundProbe
{
    public struct Settings
    {
        public float WallDistance, WallHeightMultiplier;
        public LayerMask GroundLayer;
    }

    private static void GetWallBox(Bounds bounds, Settings settings, int direction,
        out Vector2 center, out Vector2 size)
    {
        size = new Vector2(settings.WallDistance,
            bounds.size.y * settings.WallHeightMultiplier);
        float x = direction > 0
            ? bounds.max.x + settings.WallDistance * 0.5f
            : bounds.min.x - settings.WallDistance * 0.5f;
        center = new Vector2(x, bounds.center.y);
    }

    public static bool IsGrounded(
    Collider2D body,
    Settings settings)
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
        filter.SetLayerMask(settings.GroundLayer);
        filter.SetNormalAngle(45f, 135f);

        return body.IsTouching(filter);
    }

    public static bool IsAgainstWall(Collider2D body, Settings settings, int direction)
    {
        if (body == null)
            return false;
        GetWallBox(body.bounds, settings, direction, out Vector2 center, out Vector2 size);
        return Physics2D.OverlapBox(center, size, 0f, settings.GroundLayer);
    }

    public static void DrawGizmos(Collider2D body, Settings settings)
    {
        if (body == null)
            return;
        Bounds bounds = body.bounds;
        GetWallBox(bounds, settings, -1, out Vector2 leftCenter, out Vector2 leftSize);
        GetWallBox(bounds, settings, 1, out Vector2 rightCenter, out Vector2 rightSize);

        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(leftCenter, leftSize);
        Gizmos.DrawWireCube(rightCenter, rightSize);
    }
}
