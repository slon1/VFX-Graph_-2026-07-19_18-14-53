using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Marks passes that read SimContext.SpatialHash; validated to sit after the builder (ADR-034 §1).</summary>
public interface ISpatialHashConsumer
{
}

/// <summary>Marks field-neighbor collect or convolve passes (ADR-061 §2.6).</summary>
public interface IFieldNeighborPass
{
}

/// <summary>
/// Builds the XZ spatial hash and a cell-sorted snapshot of position/heading/teamId (ADR-034).
/// Owns the SpatialHashSet; six kernels per Execute, repeated <see cref="RepeatCount"/> times.
/// </summary>
[Serializable]
public sealed class BuildSpatialHashPass : SimPass, IDisposable
{
    private const int ThreadGroupSize = 64;

    [SerializeField] private Vector3 center = Vector3.zero;
    [SerializeField] private Vector3 extents = new Vector3(16f, 0f, 16f);
    [SerializeField, Min(1e-3f)] private float minCellSize = 2f;
    [SerializeField] private bool wrap = true;
    [SerializeField, Min(1)] private int refreshInterval = 1;
    [SerializeField] private bool useConditionalWrap;
    [SerializeField] private bool diagnosticUnused;

    [NonSerialized] private SpatialHashSet hash;
    [NonSerialized] private int executeIndex;
    [NonSerialized] private KernelHandle clearKernel;
    [NonSerialized] private KernelHandle countKernel;
    [NonSerialized] private KernelHandle scanBlocksKernel;
    [NonSerialized] private KernelHandle scanBlockSumsKernel;
    [NonSerialized] private KernelHandle addOffsetsKernel;
    [NonSerialized] private KernelHandle scatterKernel;
    [NonSerialized] private KernelHandle packedScatterKernel;
    [NonSerialized] private KernelHandle velocityScatterKernel;

    public Vector3 Center
    {
        get => center;
        set => center = value;
    }

    public Vector3 Extents
    {
        get => extents;
        set => extents = value;
    }

    public float MinCellSize
    {
        get => minCellSize;
        set => minCellSize = value;
    }

    public bool Wrap
    {
        get => wrap;
        set => wrap = value;
    }

    /// <summary>Replace the integer modulo in the hash wrap with one add or subtract. Off keeps the modulo.</summary>
    public bool UseConditionalWrap
    {
        get => useConditionalWrap;
        set => useConditionalWrap = value;
    }

    /// <summary>Build the hash even when no sorted consumer reads it. Field collect stays unsorted.</summary>
    public bool DiagnosticUnused
    {
        get => diagnosticUnused;
        set => diagnosticUnused = value;
    }

    /// <summary>Rebuild every Kth Execute. 1 is the historical every-frame build (ADR-061 §2.5).</summary>
    public int RefreshInterval
    {
        get => refreshInterval;
        set => refreshInterval = value < 1 ? 1 : value;
    }

    /// <summary>How many times one Execute rebuilds the hash. 1 leaves the frame unchanged.</summary>
    public int RepeatCount { get; set; } = 1;

    internal SpatialHashSet Hash => hash;

    public override string DisplayName => "Build Spatial Hash";
    public override PassCategory Category => PassCategory.Emit;
    public override System.Collections.Generic.IReadOnlyList<AttributeId> Reads => AttrSets.PositionHeadingTeam;
    public override System.Collections.Generic.IReadOnlyList<AttributeId> Writes => AttrSets.None;

    public override void Initialize(SimContext context)
    {
        if (context.SpatialHash != null)
        {
            throw new InvalidOperationException(
                "SimulationWorld: only one enabled 'Build Spatial Hash' pass per effect.");
        }

        executeIndex = 0;
        clearKernel = context.FindKernel("HashClear");
        countKernel = context.FindKernel("HashCount");
        scanBlocksKernel = context.FindKernel("HashScanBlocks");
        scanBlockSumsKernel = context.FindKernel("HashScanBlockSums");
        addOffsetsKernel = context.FindKernel("HashAddOffsets");
        scatterKernel = context.FindKernel("HashScatter");
        packedScatterKernel = FindPackedScatter(context);
        velocityScatterKernel = FindVelocityScatter(context);

        ComputeShader shader = clearKernel.Shader;
        if (countKernel.Shader != shader ||
            scanBlocksKernel.Shader != shader ||
            scanBlockSumsKernel.Shader != shader ||
            addOffsetsKernel.Shader != shader ||
            scatterKernel.Shader != shader ||
            (packedScatterKernel.IsValid && packedScatterKernel.Shader != shader) ||
            (velocityScatterKernel.IsValid && velocityScatterKernel.Shader != shader))
        {
            throw new InvalidOperationException(
                "Build Spatial Hash kernels must share one compute shader; uniforms are set once.");
        }

        SpatialHashLayout layout = SpatialHashSet.ComputeLayout(center, extents, minCellSize);
        SpatialHashSet.ValidateLayout(layout, wrap);

        int count = context.Particles != null ? context.Particles.Count : 0;
        if (count > 0)
        {
            RequireAttribute(context, BuiltinAttributes.Position);
            RequireAttribute(context, BuiltinAttributes.Heading);
            RequireAttribute(context, BuiltinAttributes.TeamId);
        }

        Dispose();
        hash = new SpatialHashSet(layout, wrap, count);
        context.SpatialHash = hash;
    }

    public override void Execute(SimContext context, float deltaTime)
    {
        LastExecuteDispatched = false;
        if (hash != null)
        {
            hash.ConditionalWrap = useConditionalWrap;
        }

        int interval = refreshInterval < 1 ? 1 : refreshInterval;
        bool due = interval <= 1 || (executeIndex % interval) == 0;
        executeIndex++;
        if (hash != null)
        {
            hash.BuiltThisFrame = false;
        }

        if (!due)
        {
            return;
        }

        if (hash != null)
        {
            hash.PackedWritten = false;
            hash.VelocityWritten = false;
            if (hash.VelocityRequested && hash.PackedRequested)
            {
                throw new InvalidOperationException(
                    "Build Spatial Hash: velocity snapshot and packed scatter cannot be requested together.");
            }
        }

        if (hash == null || hash.ParticleCount == 0 || !KernelsValid())
        {
            return;
        }

        if (hash.VelocityRequested && !velocityScatterKernel.IsValid)
        {
            throw new InvalidOperationException("velocity snapshot kernel not found");
        }

        ComputeShader shader = clearKernel.Shader;
        CommandBuffer cmd = context.Cmd;
        hash.PushParams(cmd, shader);
        cmd.SetComputeIntParam(shader, SimShaderIds.ParticleCount, hash.ParticleCount);

        GraphicsBuffer positions = context.Particles.Get(BuiltinAttributes.Position);
        GraphicsBuffer headings = context.Particles.Get(BuiltinAttributes.Heading);
        GraphicsBuffer teams = context.Particles.Get(BuiltinAttributes.TeamId);

        Bind(cmd, clearKernel, "CellCounts", hash.CellCounts);

        Bind(cmd, countKernel, "position", positions);
        Bind(cmd, countKernel, "ParticleCells", hash.ParticleCells);
        Bind(cmd, countKernel, "CellCounts", hash.CellCounts);

        Bind(cmd, scanBlocksKernel, "CellCounts", hash.CellCounts);
        Bind(cmd, scanBlocksKernel, "CellStarts", hash.CellStarts);
        Bind(cmd, scanBlocksKernel, "BlockSums", hash.BlockSums);

        Bind(cmd, scanBlockSumsKernel, "BlockSums", hash.BlockSums);
        Bind(cmd, scanBlockSumsKernel, "BlockOffsets", hash.BlockOffsets);

        Bind(cmd, addOffsetsKernel, "CellStarts", hash.CellStarts);
        Bind(cmd, addOffsetsKernel, "CellCursors", hash.CellCursors);
        Bind(cmd, addOffsetsKernel, "BlockOffsets", hash.BlockOffsets);

        bool packed = hash.PackedRequested && packedScatterKernel.IsValid && hash.SortedPacked != null;
        KernelHandle scatter = hash.VelocityRequested
            ? velocityScatterKernel
            : (packed ? packedScatterKernel : scatterKernel);
        Bind(cmd, scatter, "position", positions);
        Bind(cmd, scatter, "heading", headings);
        Bind(cmd, scatter, "teamId", teams);
        Bind(cmd, scatter, "ParticleCells", hash.ParticleCells);
        Bind(cmd, scatter, "CellCursors", hash.CellCursors);
        Bind(cmd, scatter, "SortedIndices", hash.SortedIndices);
        Bind(cmd, scatter, "SortedPositions", hash.SortedPositions);
        Bind(cmd, scatter, "SortedDirections", hash.SortedDirections);
        Bind(cmd, scatter, "SortedTeams", hash.SortedTeams);
        if (packed)
        {
            Bind(cmd, scatter, "SortedPacked", hash.SortedPacked);
        }

        if (hash.VelocityRequested)
        {
            Bind(cmd, scatter, "inertialVelocity", context.Particles.Get(BuiltinAttributes.InertialVelocity));
        }

        int cellGroups = (hash.Layout.CellCount + ThreadGroupSize - 1) / ThreadGroupSize;
        int particleGroups = (hash.ParticleCount + ThreadGroupSize - 1) / ThreadGroupSize;
        int blocks = hash.Layout.BlockCount;

        int repeats = RepeatCount < 1 ? 1 : RepeatCount;
        for (int repeat = 0; repeat < repeats; repeat++)
        {
            cmd.DispatchCompute(clearKernel.Shader, clearKernel.Index, cellGroups, 1, 1);
            cmd.DispatchCompute(countKernel.Shader, countKernel.Index, particleGroups, 1, 1);
            cmd.DispatchCompute(scanBlocksKernel.Shader, scanBlocksKernel.Index, blocks, 1, 1);
            cmd.DispatchCompute(scanBlockSumsKernel.Shader, scanBlockSumsKernel.Index, 1, 1, 1);
            cmd.DispatchCompute(addOffsetsKernel.Shader, addOffsetsKernel.Index, blocks, 1, 1);
            cmd.DispatchCompute(scatter.Shader, scatter.Index, particleGroups, 1, 1);
        }

        if (packed)
        {
            hash.PackedWritten = true;
        }

        if (hash.VelocityRequested)
        {
            hash.VelocityWritten = true;
        }

        hash.BuiltThisFrame = true;
        LastExecuteDispatched = true;
    }

    public void Dispose()
    {
        hash?.Dispose();
        hash = null;
    }

    private static KernelHandle FindPackedScatter(SimContext context)
    {
        try
        {
            return context.FindKernel("HashScatterPacked");
        }
        catch (InvalidOperationException)
        {
            return default;
        }
    }

    private static KernelHandle FindVelocityScatter(SimContext context)
    {
        try
        {
            return context.FindKernel("HashScatterVelocity");
        }
        catch (InvalidOperationException)
        {
            return default;
        }
    }

    private bool KernelsValid()
    {
        return clearKernel.IsValid &&
            countKernel.IsValid &&
            scanBlocksKernel.IsValid &&
            scanBlockSumsKernel.IsValid &&
            addOffsetsKernel.IsValid &&
            scatterKernel.IsValid;
    }

    private static void RequireAttribute(SimContext context, AttributeId id)
    {
        if (!context.Particles.TryGet(id, out _))
        {
            throw new InvalidOperationException(
                $"Build Spatial Hash requires attribute '{id.Name}'.");
        }
    }

    private static void Bind(CommandBuffer cmd, KernelHandle kernel, string name, GraphicsBuffer buffer)
    {
        cmd.SetComputeBufferParam(kernel.Shader, kernel.Index, name, buffer);
    }
}
