using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.Types;

/// <summary>A type whose value may be null.</summary>
public sealed class NullableType(BindingType element) : WebType(element)
{
    protected override T Visit<T>(IWebTypeVisitor<T> visitor) => visitor.VisitNullableType(this);

    public override object Clone() => new NullableType((BindingType)Element.Clone());

    public override string ToString() => Element + "?";
}
