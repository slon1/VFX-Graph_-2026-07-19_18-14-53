using System.Globalization;
using UnityEngine;

/// <summary>CPU overdraw estimate. No GPU readback.</summary>
public static class ParticleMixStats
{
    public static bool LoggingEnabled { get; set; }

    public static int LastInstanceCount { get; private set; }

    public static int LastWidth { get; private set; }

    public static int LastHeight { get; private set; }

    public static float LastOverdraw { get; private set; }

    public static int LastTrailWidth { get; private set; }

    public static int LastTrailHeight { get; private set; }

    public static int LastTrailInstances { get; private set; }

    public static string LastTrailMode { get; private set; } = "";

    public static void NoteTrail(int width, int height, int instances, string mode = "")
    {
        LastTrailWidth = width;
        LastTrailHeight = height;
        LastTrailInstances = instances;
        LastTrailMode = mode ?? "";
    }

    public static void Note(int instances, int width, int height, float overdraw)
    {
        LastInstanceCount = instances;
        LastWidth = width;
        LastHeight = height;
        LastOverdraw = overdraw;
        if (!LoggingEnabled || Time.frameCount % 120 != 0)
        {
            return;
        }

        Debug.Log(
            "M3D_MIXSTATS instances=" + instances +
            " accum=" + width + "x" + height +
            " overdraw=" + overdraw.ToString("F4", CultureInfo.InvariantCulture) +
            " trail=" + LastTrailWidth + "x" + LastTrailHeight +
            " trailInstances=" + LastTrailInstances +
            " trailMode=" + LastTrailMode);
    }
}
