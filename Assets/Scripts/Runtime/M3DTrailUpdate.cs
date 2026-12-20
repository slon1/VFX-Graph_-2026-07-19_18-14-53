using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

/// <summary>
/// One persistent world-space trail texture. Updated once per simulation step.
/// </summary>
public static class M3DTrailUpdate
{
    public const string ExtraBinderWarning = "trail supports one binder per camera";
    public const string MissingBoundsWarning = "trail has no world bounds";
    public const string TexelCapWarning = "trail texel raised to stay within 2048";
    public const string StrokeWidthWarning = "stroke width raised to two texels";

    private const int MaxSide = 2048;

    private static readonly ProfilingSampler Sampler = new ProfilingSampler("M3D.TrailUpdate");
    private static readonly int DecayId = Shader.PropertyToID("_TrailDecay");
    private static readonly int OriginId = Shader.PropertyToID("_TrailOrigin");
    private static readonly int WorldSizeId = Shader.PropertyToID("_TrailWorldSize");
    private static readonly int TexelId = Shader.PropertyToID("_TrailTexelSize");
    private static readonly int SizeScaleId = Shader.PropertyToID("_TrailSizeScale");
    private static readonly int WeightId = Shader.PropertyToID("_TrailSplatWeight");
    private static readonly int StrideId = Shader.PropertyToID("_TrailStride");
    private static readonly int DtSumId = Shader.PropertyToID("_TrailDtSum");
    private static readonly int StrokeWidthId = Shader.PropertyToID("_StrokeWidth");
    private static readonly int StrokeEdgeId = Shader.PropertyToID("_StrokeEdge");
    private static readonly int StrokeMaxLengthId = Shader.PropertyToID("_StrokeMaxLength");

    private static RenderTexture target;
    private static RTHandle handle;
    private static Material decayMaterial;
    private static Material splatMaterial;
    private static Material strokeMaterial;
    private static RenderTexture readback;
    private static RTHandle readbackHandle;
    private static int lastStep = -1;
    private static int lastGeneration = int.MinValue;
    private static int lastMode = -1;
    private static bool warnedExtra;
    private static bool warnedBounds;
    private static bool warnedTexel;
    private static bool warnedStrokeWidth;
    private static float originX;
    private static float originZ;
    private static float worldSize = 1f;

    public static int UpdateCount { get; private set; }

    public static bool HasTexture => handle != null;

    public static int TextureWidth => target != null ? target.width : 0;

    public static int TextureHeight => target != null ? target.height : 0;

    public sealed class Binding
    {
        public bool Enabled;
        public TextureHandle Texture;
        public Vector4 Params;
        public Vector4 Params2;
    }

    private sealed class PassData
    {
        public bool Clear;
        public bool Splat;
        public float Decay;
        public Material DecayMaterial;
        public Material SplatMaterial;
        public ParticleMixRegistry.DrawCall Draw;
        public float SplatWeight;
        public bool Stroke;
        public float StrokeWidth;
    }

    public static RenderTexture Readback
    {
        get => readback;
        set
        {
            if (readbackHandle != null)
            {
                readbackHandle.Release();
                readbackHandle = null;
            }

            readback = value;
            if (value != null)
            {
                readbackHandle = RTHandles.Alloc(value);
            }
        }
    }

    public static void ResetForTests()
    {
        UpdateCount = 0;
        lastStep = -1;
        lastGeneration = int.MinValue;
        lastMode = -1;
        warnedExtra = false;
        warnedBounds = false;
        warnedTexel = false;
        warnedStrokeWidth = false;
        Release();
    }

    public static void Release()
    {
        if (decayMaterial != null)
        {
            CoreUtils.Destroy(decayMaterial);
            decayMaterial = null;
        }

        if (splatMaterial != null)
        {
            CoreUtils.Destroy(splatMaterial);
            splatMaterial = null;
        }

        if (strokeMaterial != null)
        {
            CoreUtils.Destroy(strokeMaterial);
            strokeMaterial = null;
        }

        if (handle != null)
        {
            handle.Release();
            handle = null;
        }

        if (target != null)
        {
            target.Release();
            Object.DestroyImmediate(target);
            target = null;
        }

        lastStep = -1;
        lastGeneration = int.MinValue;
        lastMode = -1;
        ParticleMixStats.NoteTrail(0, 0, 0);
    }

    public static Binding Record(RenderGraph renderGraph, List<ParticleMixRegistry.DrawCall> draws)
    {
        ParticleMixRegistry.DrawCall trail = default;
        int trailBinders = 0;
        for (int i = 0; i < draws.Count; i++)
        {
            if (!draws[i].TrailEnabled)
            {
                continue;
            }

            if (trailBinders == 0)
            {
                trail = draws[i];
            }

            trailBinders++;
        }

        if (trailBinders > 1 && !warnedExtra)
        {
            warnedExtra = true;
            Debug.LogWarning(ExtraBinderWarning);
        }

        if (trailBinders == 0)
        {
            Release();
            return Disabled();
        }

        float extent = Mathf.Max(trail.TrailExtents.x, trail.TrailExtents.z);
        if (extent <= 0f)
        {
            if (!warnedBounds)
            {
                warnedBounds = true;
                Debug.LogWarning(MissingBoundsWarning);
            }

            Release();
            return Disabled();
        }

        bool created = EnsureTarget(trail, extent * 2f);
        int stride = Mathf.Max(1, trail.TrailSampleStride);
        int trailInstances = (trail.InstanceCount + stride - 1) / stride;
        ParticleMixStats.NoteTrail(
            target.width,
            target.height,
            trailInstances,
            trail.TrailMode == TrailMode.Stroke ? "Stroke" : "Soft");
        bool generationChanged = trail.TrailGeneration != lastGeneration;
        bool newStep = generationChanged || trail.TrailStep != lastStep;
        if (!newStep && !created)
        {
            return Enabled(renderGraph, trail);
        }

        if (trail.TrailDt <= 0f && !generationChanged && !created)
        {
            lastStep = trail.TrailStep;
            trail.TrailConfirm?.Invoke(trail.TrailStep, trail.TrailGeneration);
            return Enabled(renderGraph, trail);
        }

        float lifetime = Mathf.Max(trail.TrailLifetime, 1e-4f);
        float decay = trail.TrailDt > 0f ? Mathf.Exp(-trail.TrailDt / lifetime) : 0f;
        bool clear = created || generationChanged;
        bool splat = trail.TrailDt > 0f;
        bool stroke = trail.TrailMode == TrailMode.Stroke;
        Material contribution = stroke ? strokeMaterial : splatMaterial;
        if (decayMaterial == null || contribution == null)
        {
            Release();
            return Disabled();
        }

        float strokeWidth = trail.StrokeWidth;
        if (stroke && strokeWidth < 2f * trail.TrailTexelSize)
        {
            strokeWidth = 2f * trail.TrailTexelSize;
            if (!warnedStrokeWidth)
            {
                warnedStrokeWidth = true;
                Debug.LogWarning(StrokeWidthWarning);
            }
        }

        TextureHandle texture = Import(renderGraph);
        using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(
            "M3D.TrailUpdate", out PassData data, Sampler))
        {
            data.Clear = clear;
            data.Splat = splat;
            data.Decay = decay;
            data.DecayMaterial = decayMaterial;
            data.SplatMaterial = contribution;
            data.Draw = trail;
            data.SplatWeight = (1f - decay) * stride;
            data.Stroke = stroke;
            data.StrokeWidth = strokeWidth;
            builder.SetRenderAttachment(texture, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) =>
            {
                if (pass.Clear)
                {
                    context.cmd.ClearRenderTarget(false, true, Color.clear);
                }
                else
                {
                    pass.DecayMaterial.SetFloat(DecayId, pass.Decay);
                    context.cmd.DrawProcedural(
                        Matrix4x4.identity, pass.DecayMaterial, 0, MeshTopology.Triangles, 3, 1);
                }

                if (!pass.Splat || pass.Draw.Props == null || pass.Draw.InstanceCount <= 0)
                {
                    return;
                }

                pass.SplatMaterial.SetVector(OriginId, new Vector4(originX, originZ, 0f, 0f));
                pass.SplatMaterial.SetFloat(WorldSizeId, worldSize);
                pass.SplatMaterial.SetFloat(TexelId, pass.Draw.TrailTexelSize);
                pass.SplatMaterial.SetFloat(StrideId, Mathf.Max(1, pass.Draw.TrailSampleStride));
                if (pass.Stroke)
                {
                    pass.SplatMaterial.SetFloat(DtSumId, pass.Draw.TrailDt);
                    pass.SplatMaterial.SetFloat(StrokeWidthId, pass.StrokeWidth);
                    pass.SplatMaterial.SetFloat(StrokeEdgeId, pass.Draw.StrokeEdge);
                    pass.SplatMaterial.SetFloat(StrokeMaxLengthId, pass.Draw.StrokeMaxLength);
                }
                else
                {
                    pass.SplatMaterial.SetFloat(SizeScaleId, pass.Draw.TrailSizeScale);
                    pass.SplatMaterial.SetFloat(WeightId, pass.SplatWeight);
                }
                context.cmd.DrawProcedural(
                    Matrix4x4.identity,
                    pass.SplatMaterial,
                    0,
                    MeshTopology.Triangles,
                    6,
                    pass.Draw.InstanceCount,
                    pass.Draw.Props);
            });
        }

        BlitReadback(renderGraph, texture);
        UpdateCount++;
        lastStep = trail.TrailStep;
        lastGeneration = trail.TrailGeneration;
        trail.TrailConfirm?.Invoke(trail.TrailStep, trail.TrailGeneration);
        return Enabled(renderGraph, trail);
    }

    private static Binding Enabled(RenderGraph renderGraph, ParticleMixRegistry.DrawCall trail)
    {
        return new Binding
        {
            Enabled = true,
            Texture = Import(renderGraph),
            Params = new Vector4(originX, originZ, 1f / Mathf.Max(worldSize, 1e-4f), trail.TrailIntensity),
            Params2 = new Vector4(trail.TrailPlaneY, 1f, 0f, 0f),
        };
    }

    private static Binding Disabled()
    {
        ParticleMixStats.NoteTrail(0, 0, 0);
        return new Binding
        {
            Enabled = false,
            Params2 = Vector4.zero,
        };
    }

    private static TextureHandle Import(RenderGraph renderGraph)
    {
        ImportResourceParams importParams = new ImportResourceParams
        {
            clearOnFirstUse = false,
            discardOnLastUse = false,
        };
        return renderGraph.ImportTexture(handle, importParams);
    }

    private static bool EnsureTarget(ParticleMixRegistry.DrawCall trail, float size)
    {
        EnsureMaterials();
        float texel = Mathf.Max(trail.TrailTexelSize, 1e-4f);
        int side = Mathf.CeilToInt(size / texel);
        if (side > MaxSide)
        {
            side = MaxSide;
            if (!warnedTexel)
            {
                warnedTexel = true;
                Debug.LogWarning(TexelCapWarning);
            }
        }

        side = Mathf.Max(1, side);
        bool modeChanged = lastMode >= 0 && lastMode != (int)trail.TrailMode;
        bool created = target == null || target.width != side || target.height != side || modeChanged;
        if (!created)
        {
            originX = trail.TrailCenter.x - size * 0.5f;
            originZ = trail.TrailCenter.z - size * 0.5f;
            worldSize = size;
            lastMode = (int)trail.TrailMode;
            return false;
        }

        if (handle != null)
        {
            handle.Release();
            handle = null;
        }

        if (target != null)
        {
            target.Release();
            Object.DestroyImmediate(target);
        }

        target = new RenderTexture(side, side, 0, GraphicsFormat.R16G16B16A16_SFloat)
        {
            name = "M3D.Trail",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave,
        };
        target.Create();
        handle = RTHandles.Alloc(target);
        originX = trail.TrailCenter.x - size * 0.5f;
        originZ = trail.TrailCenter.z - size * 0.5f;
        worldSize = size;
        lastStep = -1;
        lastMode = (int)trail.TrailMode;
        return true;
    }

    private static void EnsureMaterials()
    {
        if (decayMaterial == null)
        {
            Shader shader = Shader.Find("M3D/TrailDecay");
            if (shader != null)
            {
                decayMaterial = new Material(shader)
                {
                    name = "M3D_TrailDecay",
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }
        }

        if (splatMaterial == null)
        {
            Shader shader = Shader.Find("M3D/TrailSplat");
            if (shader != null)
            {
                splatMaterial = new Material(shader)
                {
                    name = "M3D_TrailSplat",
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }
        }

        if (strokeMaterial == null)
        {
            Shader shader = Shader.Find("M3D/TrailStroke");
            if (shader != null)
            {
                strokeMaterial = new Material(shader)
                {
                    name = "M3D_TrailStroke",
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }
        }
    }

    private static void BlitReadback(RenderGraph renderGraph, TextureHandle texture)
    {
        if (readback == null || readbackHandle == null)
        {
            return;
        }

        TextureHandle destination = renderGraph.ImportTexture(readbackHandle);
        renderGraph.AddBlitPass(
            texture,
            destination,
            Vector2.one,
            Vector2.zero,
            filterMode: RenderGraphUtils.BlitFilterMode.ClampNearest,
            passName: "M3D.TrailReadback");
    }
}
