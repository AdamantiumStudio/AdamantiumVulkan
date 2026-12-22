namespace Adamantium.WebGpu.Generator.Generation;

/// <summary>A type of the description resolved: how it is passed, its names and what it is made of.</summary>
public sealed record WebType(WebTypeKind Kind, string Name, string CSharpName)
{
    public bool IsNullable { get; init; }

    public WebType Element { get; init; }

    public IReadOnlyList<WebType> Alternatives { get; init; } = [];

    public bool IsValueInCSharp => Kind is WebTypeKind.Boolean or WebTypeKind.Int32 or WebTypeKind.UInt32
        or WebTypeKind.UInt64 or WebTypeKind.Single or WebTypeKind.Double or WebTypeKind.Enum or WebTypeKind.Flags
        or WebTypeKind.Value or WebTypeKind.Union;
}
