namespace Adamantium.WebGpu.Generator.Generation;

/// <summary>How a value goes from C# to the page's script.</summary>
public enum WebTypeKind
{
    Nothing,
    Boolean,
    Int32,
    UInt32,
    UInt64,
    Single,
    Double,
    Text,
    Enum,
    Flags,
    Dictionary,
    Value,
    Object,
    Union,
    List,
    Map,
    Bytes,
    Words,
    Promise
}
