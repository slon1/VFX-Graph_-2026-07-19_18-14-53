using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Proves a persistent RGBA16F target survives RenderGraph import, and that
/// Blend Zero SrcColor multiplies it. Off unless a test turns it on.
/// </summary>
public static class M3DTrailPersistProbe
{
    public static bool Enabled;
    public static bool Seed;
    public static float Factor = 0.5f;
    public static Color SeedColor = new Color(0.5f, 0.25f, 0.125f, 1f);

    public static RenderTexture Target => target;

    public static bool Ready => handle != null && material != null;

    internal static RTHandle Handle => handle;

    internal static Material Material => material;

    private static RenderTexture target;
    private static RTHandle handle;
    private static Material material;

    public static void Ensure()
    {
        if (handle != null && material != null)
        {
            return;
        }

        if (target == null)
        {
            target = new RenderTexture(64, 64, 0, GraphicsFormat.R16G16B16A16_SFloat)
            {
                name = "M3D.TrailPersistProbe",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            target.Create();
            handle = RTHandles.Alloc(target);
        }

        if (material == null)
        {
            Shader shader = Shader.Find("M3D/TrailPersistProbe");
            if (shader != null)
            {
                material = new Material(shader)
                {
                    name = "M3D_TrailPersistProbe",
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }
        }
    }

    public static void Release()
    {
        Enabled = false;
        Seed = false;
        if (material != null)
        {
            CoreUtils.Destroy(material);
            material = null;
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
    }
}

public sealed class M3DTrailPersistProbePass : ScriptableRenderPass
{
    private static readonly ProfilingSampler Sampler = new ProfilingSampler("M3D.TrailPersistProbe");

    private sealed class ProbeData
    {
        public bool Seed;
        public float Factor;
        public Color SeedColor;
        public Material Material;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        if (!M3DTrailPersistProbe.Enabled || !M3DTrailPersistProbe.Ready)
        {
            return;
        }

        ImportResourceParams importParams = new ImportResourceParams
        {
            clearOnFirstUse = false,
            discardOnLastUse = false,
        };
        TextureHandle texture = renderGraph.ImportTexture(M3DTrailPersistProbe.Handle, importParams);
        using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<ProbeData>(
            "M3D.TrailPersistProbe", out ProbeData data, Sampler))
        {
            data.Seed = M3DTrailPersistProbe.Seed;
            data.Factor = M3DTrailPersistProbe.Factor;
            data.SeedColor = M3DTrailPersistProbe.SeedColor;
            data.Material = M3DTrailPersistProbe.Material;
            AccessFlags access = data.Seed ? AccessFlags.Write : AccessFlags.ReadWrite;
            builder.SetRenderAttachment(texture, 0, access);
            builder.SetRenderFunc(static (ProbeData pass, RasterGraphContext context) =>
            {
                if (pass.Seed)
                {
                    context.cmd.ClearRenderTarget(false, true, pass.SeedColor);
                    return;
                }

                pass.Material.SetFloat("_ProbeFactor", pass.Factor);
                context.cmd.DrawProcedural(
                    Matrix4x4.identity, pass.Material, 0, MeshTopology.Triangles, 3, 1);
            });
        }
    }
}
