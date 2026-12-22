using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.AST;

namespace Adamantium.WebGpu.Generator.AST;

/// <summary>A method of an interface, or getting or setting its attribute.</summary>
public sealed class WebMethod(WebMethodKind kind) : Method
{
    public WebMethodKind Kind { get; } = kind;

    /// <summary>The number both halves of the binding know the call by; 0 for a plain value, asked of the page at
    /// once.</summary>
    public int Number { get; set; }

    /// <summary>The name of the call by its number.</summary>
    public string CommandName { get; set; }

    /// <summary>Whether the call goes with the others of a frame.</summary>
    public bool IsCommand => ReturnType.GetKind() is WebTypeKind.Nothing or WebTypeKind.Object or WebTypeKind.Promise;

    public IEnumerable<WebParameter> WebParameters => Parameters.Cast<WebParameter>();
}
