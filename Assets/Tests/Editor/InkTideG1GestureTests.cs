using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

[TestFixture]
public class InkTideG1GestureTests
{
    private const float Width = 1000f;

    [Test]
    public void Recognizer_CoversAdrCases()
    {
        AssertTap(0.08f);
        AssertTap(0.199f);
        AssertNothing(0.201f);
        AssertTapMove(0.029f);
        AssertStrokeMove(0.031f);
        AssertFastStroke();
        AssertHoldThenMove();
        AssertLeaveAndReturn();
        AssertCanceled();
        AssertStrokeAndTap();
        AssertTwoStrokes();
        AssertReleaseDoesNotBreakOther();
        AssertFirstSegmentAtTouch();
        AssertPathSum();
        AssertReleasedHoldIsNone();
        AssertReleasedTapAndStroke();
        AssertReleasedCancelIsNone();
    }

    private static void AssertReleasedHoldIsNone()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, new Vector2(10f, 10f), 0f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(12f, 10f), 0.25f);
        Assert.AreEqual(1, rec.Released.Count);
        Assert.AreEqual(StrokeGestureKind.None, rec.Released[0].Kind);
        Assert.AreEqual(0.25f, rec.Released[0].Duration, 1e-4f);
        Assert.AreEqual(2f, rec.Released[0].MaxDist, 1e-4f);
        Assert.AreEqual(0, rec.Taps.Count);
        Assert.AreEqual(0, rec.Strokes.Count);
    }

    private static void AssertReleasedTapAndStroke()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(1, StrokeGesturePhase.Ended, Vector2.zero, 0.08f);
        rec.Handle(2, StrokeGesturePhase.Began, new Vector2(40f, 0f), 1f);
        rec.Handle(2, StrokeGesturePhase.Moved, new Vector2(80f, 0f), 1.04f);
        rec.Handle(2, StrokeGesturePhase.Ended, new Vector2(80f, 0f), 1.08f);
        Assert.AreEqual(2, rec.Released.Count);
        Assert.AreEqual(StrokeGestureKind.Tap, rec.Released[0].Kind);
        Assert.AreEqual(StrokeGestureKind.Stroke, rec.Released[1].Kind);
        Assert.AreEqual(40f, rec.Released[1].MaxDist, 1e-3f);
    }

    private static void AssertReleasedCancelIsNone()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(1, StrokeGesturePhase.Canceled, Vector2.zero, 0.05f);
        Assert.AreEqual(1, rec.Released.Count);
        Assert.AreEqual(StrokeGestureKind.None, rec.Released[0].Kind);
    }

    private static void AssertTap(float duration)
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, new Vector2(10f, 10f), 0f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(10f, 10f), duration);
        Assert.AreEqual(1, rec.Taps.Count);
        Assert.AreEqual(0, rec.Strokes.Count);
    }

    private static void AssertNothing(float duration)
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, new Vector2(10f, 10f), 0f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(10f, 10f), duration);
        Assert.AreEqual(0, rec.Taps.Count);
        Assert.AreEqual(0, rec.Strokes.Count);
    }

    private static void AssertTapMove(float fraction)
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(fraction * Width, 0f), 0.05f);
        Assert.AreEqual(1, rec.Taps.Count);
        Assert.AreEqual(0, rec.Starts.Count);
    }

    private static void AssertStrokeMove(float fraction)
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(fraction * Width, 0f), 0.05f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(fraction * Width, 0f), 0.08f);
        Assert.AreEqual(0, rec.Taps.Count);
        Assert.AreEqual(1, rec.Starts.Count);
    }

    private static void AssertFastStroke()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(40f, 0f), 0.05f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(80f, 0f), 0.10f);
        Assert.AreEqual(1, rec.Starts.Count);
        Assert.AreEqual(0, rec.Taps.Count);
    }

    private static void AssertHoldThenMove()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(1, StrokeGesturePhase.Moved, Vector2.zero, 1f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(40f, 0f), 1.05f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(40f, 0f), 1.1f);
        Assert.AreEqual(1, rec.Starts.Count);
        Assert.AreEqual(0, rec.Taps.Count);
    }

    private static void AssertLeaveAndReturn()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(40f, 0f), 0.05f);
        rec.Handle(1, StrokeGesturePhase.Ended, Vector2.zero, 0.1f);
        Assert.AreEqual(1, rec.Starts.Count);
        Assert.AreEqual(0, rec.Taps.Count);
    }

    private static void AssertCanceled()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(1, StrokeGesturePhase.Canceled, Vector2.zero, 0.05f);
        Assert.AreEqual(0, rec.Taps.Count);
        Assert.AreEqual(0, rec.Starts.Count);
    }

    private static void AssertStrokeAndTap()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(2, StrokeGesturePhase.Began, new Vector2(100f, 100f), 0.01f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(40f, 0f), 0.04f);
        rec.Handle(2, StrokeGesturePhase.Ended, new Vector2(100f, 100f), 0.08f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(50f, 0f), 0.12f);
        Assert.AreEqual(1, rec.Taps.Count);
        Assert.AreEqual(1, rec.Starts.Count);
        Assert.AreEqual(2, rec.Taps[0].Id);
        Assert.AreEqual(1, rec.Starts[0]);
    }

    private static void AssertTwoStrokes()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(2, StrokeGesturePhase.Began, new Vector2(0f, 50f), 0f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(40f, 0f), 0.04f);
        rec.Handle(2, StrokeGesturePhase.Moved, new Vector2(0f, 90f), 0.04f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(80f, 0f), 0.08f);
        rec.Handle(2, StrokeGesturePhase.Moved, new Vector2(0f, 130f), 0.08f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(80f, 0f), 0.1f);
        rec.Handle(2, StrokeGesturePhase.Ended, new Vector2(0f, 130f), 0.1f);
        Assert.AreEqual(2, rec.Starts.Count);
        Assert.GreaterOrEqual(CountSeg(rec, 1), 2);
        Assert.GreaterOrEqual(CountSeg(rec, 2), 2);
    }

    private static void AssertReleaseDoesNotBreakOther()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(2, StrokeGesturePhase.Began, new Vector2(0f, 40f), 0f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(40f, 0f), 0.03f);
        rec.Handle(2, StrokeGesturePhase.Moved, new Vector2(0f, 80f), 0.03f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(40f, 0f), 0.05f);
        rec.Handle(2, StrokeGesturePhase.Moved, new Vector2(0f, 120f), 0.07f);
        rec.Handle(2, StrokeGesturePhase.Ended, new Vector2(0f, 120f), 0.09f);
        Assert.AreEqual(2, rec.Ends.Count);
        Assert.AreEqual(2, rec.Ends[1]);
        Assert.GreaterOrEqual(CountSeg(rec, 2), 2);
    }

    private static void AssertFirstSegmentAtTouch()
    {
        Rec rec = new Rec();
        Vector2 start = new Vector2(12f, 18f);
        rec.Handle(1, StrokeGesturePhase.Began, start, 0f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(50f, 18f), 0.04f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(50f, 18f), 0.06f);
        Assert.AreEqual(start, rec.Segments[0].From);
    }

    private static void AssertPathSum()
    {
        Rec rec = new Rec();
        rec.Handle(1, StrokeGesturePhase.Began, Vector2.zero, 0f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(20f, 0f), 0.02f);
        rec.Handle(1, StrokeGesturePhase.Moved, new Vector2(40f, 10f), 0.04f);
        rec.Handle(1, StrokeGesturePhase.Ended, new Vector2(55f, 10f), 0.06f);
        float sum = 0f;
        for (int i = 0; i < rec.Segments.Count; i++)
        {
            sum += Vector2.Distance(rec.Segments[i].From, rec.Segments[i].To);
        }

        float path = 20f + Vector2.Distance(new Vector2(20f, 0f), new Vector2(40f, 10f)) + 15f;
        Assert.AreEqual(path, sum, 1e-3f);
    }

    private static int CountSeg(Rec rec, int id)
    {
        int n = 0;
        for (int i = 0; i < rec.Segments.Count; i++)
        {
            if (rec.Segments[i].Id == id)
            {
                n++;
            }
        }

        return n;
    }

    private sealed class Rec
    {
        public readonly StrokeGestureRecognizer Recognizer = new StrokeGestureRecognizer();
        public readonly List<(int Id, Vector2 Pos)> Taps = new List<(int, Vector2)>();
        public readonly List<int> Starts = new List<int>();
        public readonly List<int> Ends = new List<int>();
        public readonly List<(int Id, Vector2 From, Vector2 To)> Segments =
            new List<(int, Vector2, Vector2)>();
        public readonly List<int> Strokes = new List<int>();
        public readonly List<(int Id, StrokeGestureKind Kind, float Duration, float MaxDist)> Released =
            new List<(int, StrokeGestureKind, float, float)>();

        public Rec()
        {
            Recognizer.Tapped += (id, pos) => Taps.Add((id, pos));
            Recognizer.StrokeBegan += (id, pos) =>
            {
                Starts.Add(id);
                Strokes.Add(id);
            };
            Recognizer.StrokeMoved += (id, from, to) => Segments.Add((id, from, to));
            Recognizer.StrokeEnded += id => Ends.Add(id);
            Recognizer.Released += (id, kind, duration, maxDist, width) =>
                Released.Add((id, kind, duration, maxDist));
        }

        public void Handle(int id, StrokeGesturePhase phase, Vector2 pos, float time)
        {
            Recognizer.Handle(id, phase, pos, time, Width);
        }
    }
}
