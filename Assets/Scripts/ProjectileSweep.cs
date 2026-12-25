using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sweeps the current circle or capsule shape before moving a transform-driven attack.
/// Returning true from a contact handler stops the sweep; false allows piercing.
/// </summary>
public sealed class ProjectileSweep
{
    private readonly int targetLayerMask;
    private readonly Collider2D body;
    private readonly CircleCollider2D circle;
    private readonly CapsuleCollider2D capsule;
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
    private static readonly Comparison<RaycastHit2D> ByDistance =
        (a, b) => a.distance.CompareTo(b.distance);

    public ProjectileSweep(Collider2D body)
        : this(body, Physics2D.AllLayers)
    {
    }

    public ProjectileSweep(
        Collider2D body,
        int targetLayerMask)
    {
        this.body = body;
        this.targetLayerMask = targetLayerMask;

        circle = body as CircleCollider2D;
        capsule = body as CapsuleCollider2D;

        if (circle == null && capsule == null)
        {
            Debug.LogError(
                "ProjectileSweep requires a CircleCollider2D " +
                "or CapsuleCollider2D.",
                body
            );
        }
    }

    public void Move(Vector2 displacement, Func<Collider2D, bool> tryContact)
    {
        if (body == null || !body.enabled || !body.gameObject.activeInHierarchy ||
            tryContact == null || (circle == null && capsule == null))
            return;

        Transform pose = body.transform;
        Vector2 origin = pose.TransformPoint(body.offset);
        Vector3 scale = pose.lossyScale;
        float sx = Mathf.Abs(scale.x);
        float sy = Mathf.Abs(scale.y);
        float angle = pose.eulerAngles.z;
        float radius = circle != null ? circle.radius * Mathf.Max(sx, sy) : 0f;
        Vector2 size = capsule != null
            ? Vector2.Scale(capsule.size, new Vector2(sx, sy)) : Vector2.zero;

        ContactFilter2D filter =
            new ContactFilter2D { useTriggers = true };

        int collisionMask =
            Physics2D.GetLayerCollisionMask(
                body.gameObject.layer
            );

        filter.SetLayerMask(
            collisionMask & targetLayerMask
        );

        // Explicitly handle spawn overlaps and stationary attacks.
        overlaps.Clear();
        if (circle != null)
            Physics2D.OverlapCircle(origin, radius, filter, overlaps);
        else
            Physics2D.OverlapCapsule(origin, size, capsule.direction, angle, filter, overlaps);

        foreach (Collider2D other in overlaps)
        {
            if (CanContact(other) && tryContact(other))
                return;
        }

        float distance = displacement.magnitude;
        if (distance <= 0f)
            return;

        Vector2 direction = displacement / distance;
        hits.Clear();
        if (circle != null)
            Physics2D.CircleCast(origin, radius, direction, filter, hits, distance);
        else
            Physics2D.CapsuleCast(origin, size, capsule.direction, angle,
                direction, filter, hits, distance);

        // A wall or target earlier on the path must resolve before one farther away.
        hits.Sort(ByDistance);
        foreach (RaycastHit2D hit in hits)
        {
            if (!CanContact(hit.collider) || !tryContact(hit.collider))
                continue;

            if (body != null)
                pose.position += (Vector3)(direction * Mathf.Clamp(hit.distance, 0f, distance));
            return;
        }

        if (body != null)
            pose.position += (Vector3)displacement;
    }

    private bool CanContact(Collider2D other)
    {
        if (body == null || other == null || other == body || !other.enabled ||
            !other.gameObject.activeInHierarchy)
            return false;

        Rigidbody2D ownBody = body.attachedRigidbody;
        if (ownBody != null && other.attachedRigidbody == ownBody)
            return false;

        return !Physics2D.GetIgnoreCollision(body, other);
    }
}
