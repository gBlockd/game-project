using UnityEngine;

public static class PlayerGroundProbe
{
    public struct Settings
    {
        public float GroundDistance, GroundHeight, GroundWidthMultiplier;
        public float WallDistance, WallHeightMultiplier;
        public LayerMask GroundLayer;
    }

    private static void GetGroundBox(Bounds bounds, Settings settings,
        out Vector2 center, out Vector2 size)
    {
        size = new Vector2(bounds.size.x * settings.GroundWidthMultiplier,
            settings.GroundHeight);
        center = new Vector2(bounds.center.x, bounds.min.y - settings.GroundDistance);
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

    public static bool IsGrounded(Collider2D body, Settings settings)
    {
        if (body == null)
            return false;
        GetGroundBox(body.bounds, settings, out Vector2 center, out Vector2 size);
        return Physics2D.OverlapBox(center, size, 0f, settings.GroundLayer);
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
        GetGroundBox(bounds, settings, out Vector2 groundCenter, out Vector2 groundSize);
        GetWallBox(bounds, settings, -1, out Vector2 leftCenter, out Vector2 leftSize);
        GetWallBox(bounds, settings, 1, out Vector2 rightCenter, out Vector2 rightSize);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(groundCenter, groundSize);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(leftCenter, leftSize);
        Gizmos.DrawWireCube(rightCenter, rightSize);
    }
}
