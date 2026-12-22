using QuantumBinding.Generator.AST;

namespace Adamantium.WebGpu.Generator.AST;

/// <summary>A member of a dictionary.</summary>
public sealed class WebField(string name) : Field(name), IWebMember
{
    public bool IsRequired { get; init; }

    public string DefaultValue { get; init; }
}
