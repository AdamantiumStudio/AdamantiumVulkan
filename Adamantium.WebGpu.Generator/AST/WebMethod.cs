using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.AST;

namespace Adamantium.WebGpu.Generator.AST;

/// <summary>A method of an interface, or getting or setting its attribute.</summary>
public sealed class WebMethod(WebMethodKind kind) : Method
{
    public WebMethodKind Kind { get; } = kind;

    public string CommandName { get; set; }

    public bool FreesMemory { get; set; }

    public bool GivesBorrowed { get; set; }

    public bool IsCommand => ReturnType.GetKind() is WebTypeKind.Nothing or WebTypeKind.Object or WebTypeKind.Promise;

    public IEnumerable<WebParameter> WebParameters => Parameters.Cast<WebParameter>();
}
