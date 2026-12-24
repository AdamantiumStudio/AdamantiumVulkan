using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.Metal.Generator;

/// <summary>Leaves out the types that only Metal 3 records, binds and builds pipelines with: Metal 4 has its own. The
/// members that name them go with them.</summary>
public class ExcludeMetal3Pass : PreGeneratorPass
{
    private static readonly FrozenSet<string> Metal3Types = new[]
    {
        // Recording.
        "MTLCommandQueue", "MTLCommandQueueDescriptor", "MTLCommandBuffer", "MTLCommandBufferDescriptor",
        "MTLCommandBufferEncoderInfo", "MTLCommandEncoder", "MTLRenderCommandEncoder", "MTLParallelRenderCommandEncoder",
        "MTLComputeCommandEncoder", "MTLBlitCommandEncoder", "MTLResourceStateCommandEncoder",
        "MTLAccelerationStructureCommandEncoder", "MTLRenderPassDescriptor", "MTLComputePassDescriptor",
        "MTLBlitPassDescriptor", "MTLResourceStatePassDescriptor", "MTLAccelerationStructurePassDescriptor",
        "MTLRenderPassSampleBufferAttachmentDescriptor", "MTLRenderPassSampleBufferAttachmentDescriptorArray",
        "MTLComputePassSampleBufferAttachmentDescriptor", "MTLComputePassSampleBufferAttachmentDescriptorArray",
        "MTLBlitPassSampleBufferAttachmentDescriptor", "MTLBlitPassSampleBufferAttachmentDescriptorArray",
        "MTLResourceStatePassSampleBufferAttachmentDescriptor", "MTLResourceStatePassSampleBufferAttachmentDescriptorArray",
        "MTLAccelerationStructurePassSampleBufferAttachmentDescriptor",
        "MTLAccelerationStructurePassSampleBufferAttachmentDescriptorArray",
        "MTLLogContainer", "MTLFunctionLog", "MTLFunctionLogDebugLocation",

        // The effects of MetalFX that Metal 3 records.
        "MTLFXSpatialScaler", "MTLFXTemporalScaler", "MTLFXTemporalDenoisedScaler", "MTLFXFrameInterpolator",

        // Pipelines.
        "MTLRenderPipelineDescriptor", "MTLRenderPipelineColorAttachmentDescriptor",
        "MTLRenderPipelineColorAttachmentDescriptorArray", "MTLMeshRenderPipelineDescriptor",
        "MTLTileRenderPipelineDescriptor", "MTLComputePipelineDescriptor",
        "MTLRenderPipelineFunctionsDescriptor", "MTLLinkedFunctions", "MTLBinaryArchive", "MTLBinaryArchiveDescriptor",

        // Functions: the Metal 4 descriptors name one by its library.
        "MTLFunctionDescriptor", "MTLIntersectionFunctionDescriptor",

        // Binding and counters.
        "MTLArgumentEncoder", "MTLArgumentDescriptor", "MTLCounter", "MTLCounterSet",
        "MTLCounterSampleBuffer", "MTLCounterSampleBufferDescriptor",

        // Acceleration structures.
        "MTLAccelerationStructureGeometryDescriptor", "MTLPrimitiveAccelerationStructureDescriptor",
        "MTLAccelerationStructureTriangleGeometryDescriptor", "MTLAccelerationStructureBoundingBoxGeometryDescriptor",
        "MTLAccelerationStructureMotionTriangleGeometryDescriptor",
        "MTLAccelerationStructureMotionBoundingBoxGeometryDescriptor", "MTLAccelerationStructureCurveGeometryDescriptor",
        "MTLAccelerationStructureMotionCurveGeometryDescriptor", "MTLInstanceAccelerationStructureDescriptor",
        "MTLIndirectInstanceAccelerationStructureDescriptor", "MTLMotionKeyframeData",

        // The structs and enums of the above.
        "MTLCommandBufferStatus", "MTLCommandBufferError", "MTLCommandBufferErrorOption", "MTLCommandEncoderErrorState",
        "MTLDispatchType", "MTLBarrierScope", "MTLResourceUsage", "MTLFunctionLogType", "MTLBinaryArchiveError",
        "MTLCounterSampleBufferError", "MTLCounterResultTimestamp", "MTLCounterResultStatistic",
        "MTLCounterResultStageUtilization", "MTLStageInRegionIndirectArguments", "MTLMapIndirectArguments",

        // Tessellation, which Metal 4 has mesh shaders for.
        "MTLTessellationPartitionMode", "MTLTessellationFactorFormat", "MTLTessellationControlPointIndexType",
        "MTLTessellationFactorStepFunction", "MTLDrawPatchIndirectArguments", "MTLQuadTessellationFactorsHalf",
        "MTLTriangleTessellationFactorsHalf"
    }.ToFrozenSet();

    private readonly HashSet<string> found = new();

    public ExcludeMetal3Pass()
    {
        Options.VisitClasses = true;
        Options.VisitEnums = true;
    }

    public override bool VisitClass(Class @class)
    {
        return Exclude(@class, @class.OriginalName);
    }

    public override bool VisitEnum(Enumeration enumeration)
    {
        return Exclude(enumeration, enumeration.OriginalName);
    }

    public override void OnComplete()
    {
        var missing = Metal3Types.Except(found).ToArray();
        if (missing.Length > 0)
        {
            throw new InvalidOperationException($"The Metal headers do not have to leave out: {string.Join(", ", missing)}.");
        }
    }

    private bool Exclude(Declaration declaration, string originalName)
    {
        if (!Metal3Types.Contains(originalName))
        {
            return false;
        }

        found.Add(originalName);
        declaration.IsIgnored = true;
        return true;
    }
}
