using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator;
using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator;

/// <summary>Prints the types as the members of the binding take and give them.</summary>
public sealed class WebTypePrinter(BindingOptions options)
    : CSharpTypePrinter(options), IWebTypeVisitor<TypePrinterResult>
{
    private const string PageObject = "GpuPageObject";

    public override TypePrinterResult VisitCustomType(CustomType customType) =>
        customType.Declaration?.Name ?? PageObject;

    public override TypePrinterResult VisitArrayType(ArrayType array) =>
        $"ReadOnlyMemory<{array.ElementType.Visit(this)}>";

    public override TypePrinterResult VisitPointerType(PointerType pointer) =>
        $"ReadOnlySpan<{pointer.Pointee.Visit(this)}>";

    public TypePrinterResult VisitNullableType(NullableType nullable) =>
        nullable.Element.Visit(this) + (nullable.IsValue() ? NullableOperator : "");

    public TypePrinterResult VisitMapType(MapType map) =>
        $"IReadOnlyDictionary<string, {map.Element.Visit(this)}>";

    public TypePrinterResult VisitPromiseType(PromiseType promise) =>
        promise.Element.GetKind() == WebTypeKind.Nothing ? "Task" : $"Task<{promise.Element.Visit(this)}>";
}
