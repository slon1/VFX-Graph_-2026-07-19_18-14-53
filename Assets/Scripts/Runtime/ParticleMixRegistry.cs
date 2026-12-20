using System.Collections.Generic;

/// <summary>
/// Mix binders that the renderer feature draws. Alpha and Additive binders stay out.
/// </summary>
public static class ParticleMixRegistry
{
    public struct DrawCall
    {
        public UnityEngine.Material AccumMaterial;
        public UnityEngine.MaterialPropertyBlock Props;
        public int InstanceCount;
        public float Gain;
        public ParticleMixResolution Resolution;
        public float WorldSize;
        public bool TrailEnabled;
        public float TrailLifetime;
        public float TrailIntensity;
        public float TrailSizeScale;
        public float TrailTexelSize;
        public int TrailSampleStride;
        public float TrailPlaneY;
        public TrailMode TrailMode;
        public float StrokeWidth;
        public float StrokeEdge;
        public float StrokeMaxLength;
        public float TrailDt;
        public int TrailStep;
        public int TrailGeneration;
        public UnityEngine.Vector3 TrailCenter;
        public UnityEngine.Vector3 TrailExtents;
        public System.Action<int, int> TrailConfirm;
    }

    private static readonly List<PrimitiveParticleBinder> Entries = new List<PrimitiveParticleBinder>();

    public static int Count => Entries.Count;

    public static void Register(PrimitiveParticleBinder binder)
    {
        if (binder == null || Entries.Contains(binder))
        {
            return;
        }

        Entries.Add(binder);
    }

    public static void Unregister(PrimitiveParticleBinder binder)
    {
        Entries.Remove(binder);
    }

    public static void CopyDraws(List<DrawCall> destination)
    {
        destination.Clear();
        for (int i = 0; i < Entries.Count; i++)
        {
            if (Entries[i].TryCopyDraw(out DrawCall draw))
            {
                destination.Add(draw);
            }
        }
    }
}
