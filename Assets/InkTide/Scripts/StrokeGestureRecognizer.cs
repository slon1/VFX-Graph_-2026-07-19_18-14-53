using System;
using UnityEngine;

public enum StrokeGesturePhase
{
    Began = 0,
    Moved = 1,
    Ended = 2,
    Canceled = 3,
}

public enum StrokeGestureKind
{
    None = 0,
    Tap = 1,
    Stroke = 2,
}

/// <summary>
/// Finger-independent tap/stroke recognizer (ADR-070 §3.8). No Unity input types.
/// </summary>
public sealed class StrokeGestureRecognizer
{
    public const int MaxFingers = 10;
    private const int MaxPathPoints = 64;

    private readonly float tapSeconds;
    private readonly float moveFraction;
    private readonly Finger[] fingers = new Finger[MaxFingers];

    public event Action<int, Vector2> Tapped;
    public event Action<int, Vector2> StrokeBegan;
    public event Action<int, Vector2, Vector2> StrokeMoved;
    public event Action<int> StrokeEnded;
    public event Action<int, StrokeGestureKind, float, float, float> Released;

    public StrokeGestureRecognizer(float tapSeconds = 0.2f, float moveFraction = 0.03f)
    {
        this.tapSeconds = tapSeconds;
        this.moveFraction = moveFraction;
        for (int i = 0; i < MaxFingers; i++)
        {
            fingers[i] = new Finger();
        }
    }

    public void Handle(int id, StrokeGesturePhase phase, Vector2 position, float time, float screenWidth)
    {
        Finger finger = Find(id);
        if (phase == StrokeGesturePhase.Began)
        {
            if (finger != null)
            {
                Finish(finger, StrokeGesturePhase.Canceled, position, time, screenWidth);
            }

            finger = Alloc(id);
            if (finger == null)
            {
                return;
            }

            finger.Active = true;
            finger.Id = id;
            finger.Start = position;
            finger.Last = position;
            finger.StartTime = time;
            finger.MaxDist = 0f;
            finger.Stroking = false;
            finger.PathCount = 1;
            finger.Path[0] = position;
            return;
        }

        if (finger == null)
        {
            return;
        }

        if (phase == StrokeGesturePhase.Moved)
        {
            Track(finger, position, screenWidth);
            return;
        }

        Finish(finger, phase, position, time, screenWidth);
    }

    private void Track(Finger finger, Vector2 position, float screenWidth)
    {
        float dist = Vector2.Distance(position, finger.Start);
        if (dist > finger.MaxDist)
        {
            finger.MaxDist = dist;
        }

        if (!finger.Stroking)
        {
            Append(finger, position);
            if (finger.MaxDist >= moveFraction * Mathf.Max(screenWidth, 1f))
            {
                finger.Stroking = true;
                StrokeBegan?.Invoke(finger.Id, finger.Start);
                for (int i = 1; i < finger.PathCount; i++)
                {
                    StrokeMoved?.Invoke(finger.Id, finger.Path[i - 1], finger.Path[i]);
                }
            }

            finger.Last = position;
            return;
        }

        if ((position - finger.Last).sqrMagnitude > 0f)
        {
            StrokeMoved?.Invoke(finger.Id, finger.Last, position);
            finger.Last = position;
        }
    }

    private void Finish(Finger finger, StrokeGesturePhase phase, Vector2 position, float time, float screenWidth)
    {
        if (phase != StrokeGesturePhase.Canceled)
        {
            Track(finger, position, screenWidth);
        }

        float duration = time - finger.StartTime;
        StrokeGestureKind kind = StrokeGestureKind.None;
        if (finger.Stroking)
        {
            StrokeEnded?.Invoke(finger.Id);
            kind = StrokeGestureKind.Stroke;
        }
        else if (phase != StrokeGesturePhase.Canceled)
        {
            if (duration <= tapSeconds && finger.MaxDist < moveFraction * Mathf.Max(screenWidth, 1f))
            {
                Tapped?.Invoke(finger.Id, finger.Start);
                kind = StrokeGestureKind.Tap;
            }
        }

        Released?.Invoke(finger.Id, kind, duration, finger.MaxDist, screenWidth);
        finger.Active = false;
    }

    private Finger Find(int id)
    {
        for (int i = 0; i < MaxFingers; i++)
        {
            if (fingers[i].Active && fingers[i].Id == id)
            {
                return fingers[i];
            }
        }

        return null;
    }

    private Finger Alloc(int id)
    {
        for (int i = 0; i < MaxFingers; i++)
        {
            if (!fingers[i].Active)
            {
                return fingers[i];
            }
        }

        return null;
    }

    private static void Append(Finger finger, Vector2 position)
    {
        if (finger.PathCount > 0 && (finger.Path[finger.PathCount - 1] - position).sqrMagnitude <= 0f)
        {
            return;
        }

        if (finger.PathCount >= MaxPathPoints)
        {
            finger.Path[MaxPathPoints - 1] = position;
            return;
        }

        finger.Path[finger.PathCount] = position;
        finger.PathCount++;
    }

    private sealed class Finger
    {
        public bool Active;
        public int Id;
        public Vector2 Start;
        public Vector2 Last;
        public float StartTime;
        public float MaxDist;
        public bool Stroking;
        public int PathCount;
        public readonly Vector2[] Path = new Vector2[MaxPathPoints];
    }
}
