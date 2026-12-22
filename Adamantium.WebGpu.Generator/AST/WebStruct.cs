using QuantumBinding.Generator;
using QuantumBinding.Generator.AST;

namespace Adamantium.WebGpu.Generator.AST;

/// <summary>A dictionary of the description: a class in C#, or a structure where a frame would make many of it.</summary>
public sealed class WebStruct : Class
{
    public WebStruct() => ClassType = ClassType.Struct;

    public bool IsValueType { get; init; }
}
