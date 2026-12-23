using UnityEngine;

/// <summary>
/// Closed loop on the XZ plane. Angle 0 is +X from the center. Direction +1 is counter-clockwise.
/// </summary>
public static class LoopPath
{
    public static Vector2 Point(Vector2 center, float radius, float direction, float duration, float time)
    {
        float span = duration > 1e-5f ? duration : 1e-5f;
        float u = Mathf.Clamp01(time / span);
        float angle = (direction < 0f ? -1f : 1f) * u * Mathf.PI * 2f;
        return new Vector2(
            center.x + radius * Mathf.Cos(angle),
            center.y + radius * Mathf.Sin(angle));
    }
}
