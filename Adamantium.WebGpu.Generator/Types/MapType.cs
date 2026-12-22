using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.Types;

/// <summary>Values of one type by their names.</summary>
public sealed class MapType(BindingType element) : WebType(element)
{
    protected override T Visit<T>(IWebTypeVisitor<T> visitor) => visitor.VisitMapType(this);

    public override object Clone() => new MapType((BindingType)Element.Clone());

    public override string ToString() => $"record<{Element}>";
}
