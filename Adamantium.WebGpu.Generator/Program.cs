using QuantumBinding.Generator;

namespace Adamantium.WebGpu.Generator;

/// <summary>Writes Adamantium.WebGpu/Generated.</summary>
internal static class Program
{
    private static void Main()
    {
        var root = AppContext.BaseDirectory[..AppContext.BaseDirectory.LastIndexOf("bin", StringComparison.Ordinal)];
        QuantumBindingGenerator generator = new WebGpuBindingGenerator(
            Path.GetFullPath(Path.Combine(root, "..", "Adamantium.WebGpu", "Generated")));
        generator.Run();
    }
}
