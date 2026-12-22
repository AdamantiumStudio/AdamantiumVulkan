using QuantumBinding.Generator.AST;

namespace Adamantium.WebGpu.Generator.AST;

/// <summary>A parameter of a method.</summary>
public sealed class WebParameter(string name) : Parameter(name), IWebMember
{
    public bool IsRequired => !IsOptional;
}
