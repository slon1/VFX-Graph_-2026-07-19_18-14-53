using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Weighted color accumulation (ADR-066). Empty registry skips the pass and the texture.
/// </summary>
public sealed class M3DParticleMixFeature : ScriptableRendererFeature
{
    private static readonly int MixTargetSizeId = Shader.PropertyToID("_MixTargetSize");

    private static readonly ProfilingSampler AccumSampler = new ProfilingSampler("M3D.MixAccum");
    private static readonly ProfilingSampler ResolveSampler = new ProfilingSampler("M3D.MixResolve");

    public static bool Float16BlendSupported { get; private set; }

    public static int LastRecordedPassCount { get; private set; }

    public static void ResetRecordedCountForTests()
    {
        LastRecordedPassCount = -1;
    }

    public static int LastFeatureFrame { get; private set; } = -1;

    public static int LastCameraMsaaSamples { get; private set; }

    private static RenderTexture accumReadback;
    private static RTHandle accumReadbackHandle;

    /// <summary>
    /// Test readback of the raw accumulation texture. Null in Play.
    /// </summary>
    public static RenderTexture AccumReadback
    {
        get => accumReadback;
        set
        {
            if (accumReadbackHandle != null)
            {
                accumReadbackHandle.Release();
                accumReadbackHandle = null;
            }

            accumReadback = value;
            if (value != null)
            {
                accumReadbackHandle = RTHandles.Alloc(value);
            }
        }
    }

    [SerializeField] private RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingTransparents;

    private MixPass pass;
    private M3DTrailPersistProbePass probePass;
    private Material resolveMaterial;

    public override void Create()
    {
        GraphicsFormatUsage usage = GraphicsFormatUsage.Blend | GraphicsFormatUsage.Render;
        Float16BlendSupported = SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, usage);
        pass = new MixPass();
        probePass = new M3DTrailPersistProbePass();
        Shader resolve = Shader.Find("M3D/ParticleMixResolve");
        if (resolve != null)
        {
            resolveMaterial = new Material(resolve) { name = "M3D_ParticleMixResolve", hideFlags = HideFlags.HideAndDontSave };
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (resolveMaterial != null)
        {
            CoreUtils.Destroy(resolveMaterial);
            resolveMaterial = null;
        }

        M3DTrailPersistProbe.Release();
        M3DTrailUpdate.Release();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        CameraType cameraType = renderingData.cameraData.cameraType;
        if (cameraType != CameraType.Game && cameraType != CameraType.SceneView)
        {
            return;
        }

        if (M3DTrailPersistProbe.Enabled && probePass != null)
        {
            M3DTrailPersistProbe.Ensure();
            if (M3DTrailPersistProbe.Ready)
            {
                probePass.renderPassEvent = injectionPoint;
                renderer.EnqueuePass(probePass);
            }
        }

        if (!Float16BlendSupported || resolveMaterial == null || pass == null || ParticleMixRegistry.Count == 0)
        {
            LastRecordedPassCount = 0;
            return;
        }

        pass.renderPassEvent = injectionPoint;
        pass.Setup(resolveMaterial);
        renderer.EnqueuePass(pass);
    }

    private sealed class MixPass : ScriptableRenderPass
    {
        private readonly List<ParticleMixRegistry.DrawCall> draws = new List<ParticleMixRegistry.DrawCall>();
        private Material resolveMaterial;

        private sealed class AccumData
        {
            public ParticleMixRegistry.DrawCall[] Draws;
            public int Width;
            public int Height;
        }

        private sealed class ResolveData
        {
            public TextureHandle Accum;
            public Material Material;
            public float Gain;
            public M3DTrailUpdate.Binding Trail;
        }

        public void Setup(Material material)
        {
            resolveMaterial = material;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            ParticleMixRegistry.CopyDraws(draws);
            if (draws.Count == 0 || resolveMaterial == null)
            {
                LastRecordedPassCount = 0;
                M3DTrailUpdate.Release();
                return;
            }

            M3DTrailUpdate.Binding trail = M3DTrailUpdate.Record(renderGraph, draws);

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            LastCameraMsaaSamples = cameraData.cameraTargetDescriptor.msaaSamples;
            int fullWidth = Mathf.Max(1, cameraData.cameraTargetDescriptor.width);
            int fullHeight = Mathf.Max(1, cameraData.cameraTargetDescriptor.height);
            int recorded = 0;
            int index = 0;
            while (index < draws.Count)
            {
                ParticleMixResolution resolution = draws[index].Resolution;
                float gain = draws[index].Gain;
                int end = index + 1;
                while (end < draws.Count
                    && draws[end].Resolution == resolution
                    && Mathf.Approximately(draws[end].Gain, gain))
                {
                    end++;
                }

                int width = resolution == ParticleMixResolution.Full ? fullWidth : Mathf.Max(1, fullWidth / 2);
                int height = resolution == ParticleMixResolution.Full ? fullHeight : Mathf.Max(1, fullHeight / 2);
                TextureDesc desc = new TextureDesc(width, height)
                {
                    colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                    depthBufferBits = DepthBits.None,
                    msaaSamples = MSAASamples.None,
                    clearBuffer = true,
                    clearColor = Color.clear,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "M3D.MixAccum",
                };
                TextureHandle accum = renderGraph.CreateTexture(desc);
                ParticleMixRegistry.DrawCall[] slice = new ParticleMixRegistry.DrawCall[end - index];
                for (int i = index; i < end; i++)
                {
                    slice[i - index] = draws[i];
                }

                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<AccumData>(
                    "M3D.MixAccum", out AccumData accumData, AccumSampler))
                {
                    accumData.Draws = slice;
                    accumData.Width = width;
                    accumData.Height = height;
                    builder.SetRenderAttachment(accum, 0, AccessFlags.Write);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (AccumData data, RasterGraphContext context) =>
                    {
                        context.cmd.SetGlobalVector(
                            MixTargetSizeId,
                            new Vector4(data.Width, data.Height, 1f / data.Width, 1f / data.Height));
                        ParticleMixRegistry.DrawCall[] batch = data.Draws;
                        for (int i = 0; i < batch.Length; i++)
                        {
                            ParticleMixRegistry.DrawCall draw = batch[i];
                            if (draw.AccumMaterial == null || draw.InstanceCount <= 0)
                            {
                                continue;
                            }

                            context.cmd.DrawProcedural(
                                Matrix4x4.identity,
                                draw.AccumMaterial,
                                0,
                                MeshTopology.Triangles,
                                6,
                                draw.InstanceCount,
                                draw.Props);
                        }
                    });
                }

                BlitAccumReadback(renderGraph, accum);

                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<ResolveData>(
                    "M3D.MixResolve", out ResolveData resolveData, ResolveSampler))
                {
                    resolveData.Accum = accum;
                    resolveData.Material = resolveMaterial;
                    resolveData.Gain = gain;
                    resolveData.Trail = trail;
                    builder.UseTexture(accum, AccessFlags.Read);
                    if (trail.Enabled)
                    {
                        builder.UseTexture(trail.Texture, AccessFlags.Read);
                    }

                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (ResolveData data, RasterGraphContext context) =>
                    {
                        data.Material.SetFloat("_MixGain", data.Gain);
                        data.Material.SetTexture("_AccumTex", data.Accum);
                        if (data.Trail != null && data.Trail.Enabled)
                        {
                            data.Material.SetTexture("_TrailTex", data.Trail.Texture);
                            data.Material.SetVector("_TrailParams", data.Trail.Params);
                            data.Material.SetVector("_TrailParams2", data.Trail.Params2);
                        }
                        else
                        {
                            data.Material.SetVector("_TrailParams2", Vector4.zero);
                        }
                        context.cmd.DrawProcedural(
                            Matrix4x4.identity, data.Material, 0, MeshTopology.Triangles, 3, 1);
                    });
                }

                NoteStats(cameraData, slice, width, height);
                recorded += 2;
                index = end;
            }

            LastRecordedPassCount = recorded;
            LastFeatureFrame = Time.frameCount;
        }

        private static void BlitAccumReadback(RenderGraph renderGraph, TextureHandle accum)
        {
            if (accumReadback == null || accumReadbackHandle == null)
            {
                return;
            }

            TextureHandle destination = renderGraph.ImportTexture(accumReadbackHandle);
            renderGraph.AddBlitPass(
                accum,
                destination,
                Vector2.one,
                Vector2.zero,
                filterMode: RenderGraphUtils.BlitFilterMode.ClampNearest,
                passName: "M3D.MixAccumReadback");
        }

        private static void NoteStats(
            UniversalCameraData cameraData, ParticleMixRegistry.DrawCall[] slice, int width, int height)
        {
            float m11 = Mathf.Abs(cameraData.camera.projectionMatrix.m11);
            float pixelWorld = m11 > 1e-8f ? 2f / (m11 * height) : 0f;
            int instances = 0;
            float overdraw = 0f;
            int area = width * height;
            for (int i = 0; i < slice.Length; i++)
            {
                instances += slice[i].InstanceCount;
                if (pixelWorld <= 0f || area <= 0)
                {
                    continue;
                }

                float sizePx = slice[i].WorldSize / pixelWorld;
                overdraw += slice[i].InstanceCount * sizePx * sizePx / area;
            }

            ParticleMixStats.Note(instances, width, height, overdraw);
        }
    }
}
