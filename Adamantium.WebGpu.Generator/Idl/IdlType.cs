namespace Adamantium.WebGpu.Generator.Idl;

/// <summary>A type as WebIDL writes it: a name, or a generic or a union ("or") of others.</summary>
public sealed record IdlType(string Name, IReadOnlyList<IdlType> Arguments, bool IsNullable)
{
    public const string Union = "or";

    /// <summary>A type of a name alone.</summary>
    public static IdlType Named(string name) => new(name, [], false);

    public override string ToString()
    {
        var text = Name == Union ? $"({string.Join(" or ", Arguments)})"
            : Arguments.Count > 0 ? $"{Name}<{string.Join(", ", Arguments)}>"
            : Name;
        return IsNullable ? text + "?" : text;
    }
}
