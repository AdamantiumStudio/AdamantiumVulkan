namespace Adamantium.WebGpu;

public sealed partial class GpuSupportedFeatures
{
    /// <summary>Whether <paramref name="feature"/> is among them.</summary>
    public bool Contains(GpuFeatureName feature) =>
        GpuPage.HasName(Commands.Reach(this), "GPUFeatureName", (int)feature);
}
