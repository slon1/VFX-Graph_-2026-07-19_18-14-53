using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trail grid from the first enabled BoxBounds pass. P8 worlds are the XZ plane.
/// </summary>
public static class TrailBounds
{
    public static bool TryGet(EffectAsset effect, out Vector3 center, out Vector3 extents)
    {
        center = default;
        extents = default;
        if (effect == null)
        {
            return false;
        }

        IReadOnlyList<SimPass> passes = effect.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is BoxBoundsPass box && box.Enabled)
            {
                center = box.Center;
                extents = box.Extents;
                return extents.x > 0f && extents.z > 0f;
            }
        }

        return false;
    }
}
