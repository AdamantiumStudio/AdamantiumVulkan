using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.Types;

/// <summary>A value the page gives later.</summary>
public sealed class PromiseType(BindingType element) : WebType(element)
{
    protected override T Visit<T>(IWebTypeVisitor<T> visitor) => visitor.VisitPromiseType(this);

    public override object Clone() => new PromiseType((BindingType)Element.Clone());

    public override string ToString() => $"Promise<{Element}>";
}
