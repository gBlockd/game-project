
using System.Collections.Generic;
using UnityEngine;

public sealed class AttackTelegraphGroup
{
    private readonly List<AttackTelegraphLine> activeLines =
        new List<AttackTelegraphLine>();

    public void ShowTracking(
        GameObject prefab,
        Transform owner,
        Transform origin,
        Transform target,
        float length,
        float duration,
        float angleOffsetDegrees,
        Color? color = null,
        float width = 0.08f
    )
    {
        if (prefab == null ||
            owner == null ||
            origin == null ||
            target == null)
        {
            return;
        }

        activeLines.RemoveAll(line => line == null);

        GameObject telegraphObject = Object.Instantiate(
            prefab,
            origin.position,
            Quaternion.identity
        );

        AttackTelegraphLine line =
            telegraphObject.GetComponent<AttackTelegraphLine>();

        if (line == null)
        {
            Debug.LogError(
                $"Telegraph prefab '{prefab.name}' is missing " +
                "AttackTelegraphLine.",
                prefab
            );

            Object.Destroy(telegraphObject);
            return;
        }

        line.SetOwner(owner);

        line.InitializeTracking(
            origin,
            target,
            length,
            duration,
            angleOffsetDegrees,
            color ?? Color.white,
            width
        );

        activeLines.Add(line);
    }

    public void Clear()
    {
        foreach (AttackTelegraphLine line in activeLines)
        {
            if (line != null)
            {
                Object.Destroy(line.gameObject);
            }
        }

        activeLines.Clear();
    }
}
