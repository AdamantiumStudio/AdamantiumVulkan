using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.Types;

/// <summary>A type made of another one, visited by an <see cref="IWebTypeVisitor{T}"/> alone.</summary>
public abstract class WebType(BindingType element) : BindingType
{
    /// <summary>The type it is made of.</summary>
    public BindingType Element { get; } = element;

    public sealed override T Visit<T>(ITypeVisitor<T> typeVisitor) => Visit((IWebTypeVisitor<T>)typeVisitor);

    protected abstract T Visit<T>(IWebTypeVisitor<T> visitor);
}
