using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.Types;

/// <summary>Visits the types that WebIDL has and C headers do not, as well as the others.</summary>
public interface IWebTypeVisitor<out T> : ITypeVisitor<T>
{
    T VisitNullableType(NullableType nullable);

    T VisitPromiseType(PromiseType promise);

    T VisitMapType(MapType map);
}
