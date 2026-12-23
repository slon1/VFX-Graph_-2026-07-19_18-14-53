using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

[TestFixture]
public class InkTideG1MeterTests
{
    [Test]
    public void SecondLoop_WhileBusy_IsSkipped()
    {
        GameObject host = new GameObject("G1Meter");
        host.SetActive(false);
        try
        {
            LoopRetentionMeter meter = host.AddComponent<LoopRetentionMeter>();
            host.SetActive(true);
            DrawClosedLoop(meter, 1, Vector2.zero, 8f);
            Assert.IsTrue(meter.Busy);

            LogAssert.Expect(LogType.Log, "INK_LOOP skip n=1 reason=busy");
            DrawClosedLoop(meter, 1, new Vector2(20f, 0f), 8f);
            Assert.IsTrue(meter.Busy);
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    private static void DrawClosedLoop(LoopRetentionMeter meter, int id, Vector2 center, float radius)
    {
        const int samples = 32;
        Vector3 first = Point(center, radius, 0f);
        meter.BeginStroke(id, first);
        for (int i = 1; i <= samples; i++)
        {
            float angle = (i / (float)samples) * Mathf.PI * 2f;
            meter.AddStrokePoint(id, Point(center, radius, angle));
        }

        meter.EndStroke(id);
    }

    private static Vector3 Point(Vector2 center, float radius, float angle)
    {
        return new Vector3(
            center.x + Mathf.Cos(angle) * radius,
            0f,
            center.y + Mathf.Sin(angle) * radius);
    }
}
