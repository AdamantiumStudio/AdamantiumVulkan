using QuantumBinding.Generator;

namespace Adamantium.Metal.Generator;

internal static class Program
{
    private static void Main()
    {
        QuantumBindingGenerator generator = new MetalBindingGenerator();
        generator.Run();
    }
}
