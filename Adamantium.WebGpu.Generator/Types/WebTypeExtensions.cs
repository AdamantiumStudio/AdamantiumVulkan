using Adamantium.WebGpu.Generator.AST;
using QuantumBinding.Generator;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.Types;

public static class WebTypeExtensions
{
    /// <summary>The type without its being nullable.</summary>
    public static BindingType Unwrap(this BindingType type) => type is NullableType nullable ? nullable.Element : type;

    /// <summary>The type of a list's, a map's or a promise's values.</summary>
    public static BindingType GetElement(this BindingType type) => type.Unwrap() switch
    {
        ArrayType array => array.ElementType,
        WebType web => web.Element,
        _ => throw new ArgumentException($"{type} is made of no other type.")
    };

    /// <summary>How a value of the type goes to the page's script.</summary>
    public static WebTypeKind GetKind(this BindingType type) => type.Unwrap() switch
    {
        BuiltinType builtin => KindOf(builtin.Type),
        PointerType { Pointee: BuiltinType { Type: PrimitiveType.Byte } } => WebTypeKind.Bytes,
        PointerType { Pointee: BuiltinType { Type: PrimitiveType.UInt32 } } => WebTypeKind.Words,
        ArrayType => WebTypeKind.List,
        MapType => WebTypeKind.Map,
        PromiseType => WebTypeKind.Promise,
        CustomType { Declaration: Enumeration { IsFlagEnum: true } } => WebTypeKind.Flags,
        CustomType { Declaration: Enumeration } => WebTypeKind.Enum,
        CustomType { Declaration: Class { ClassType: ClassType.Union } } => WebTypeKind.Union,
        CustomType { Declaration: Class { ClassType: ClassType.Struct, IsSimpleType: true } } => WebTypeKind.Value,
        CustomType { Declaration: Class { ClassType: ClassType.Struct } } => WebTypeKind.Dictionary,
        CustomType => WebTypeKind.Object,
        _ => throw new ArgumentException($"{type} is no type of a web binding.")
    };

    /// <summary>Whether the type is one of C#'s value types.</summary>
    public static bool IsValue(this BindingType type) => type.GetKind() is WebTypeKind.Boolean or WebTypeKind.Int32
        or WebTypeKind.UInt32 or WebTypeKind.UInt64 or WebTypeKind.Single or WebTypeKind.Double or WebTypeKind.Enum
        or WebTypeKind.Flags or WebTypeKind.Value or WebTypeKind.Union ||
        type.Unwrap() is CustomType { Declaration: WebStruct { IsValueType: true } };

    private static WebTypeKind KindOf(PrimitiveType type) => type switch
    {
        PrimitiveType.Void => WebTypeKind.Nothing,
        PrimitiveType.Bool => WebTypeKind.Boolean,
        PrimitiveType.Int32 => WebTypeKind.Int32,
        PrimitiveType.UInt32 => WebTypeKind.UInt32,
        PrimitiveType.UInt64 => WebTypeKind.UInt64,
        PrimitiveType.Float => WebTypeKind.Single,
        PrimitiveType.Double => WebTypeKind.Double,
        PrimitiveType.String => WebTypeKind.Text,
        _ => throw new ArgumentException($"{type} is no type of a web binding.")
    };
}
