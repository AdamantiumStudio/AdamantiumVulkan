namespace Adamantium.WebGpu.Generator.Parser.Schema;

/// <summary>An enumeration: the strings it may be.</summary>
public sealed record IdlEnum(string Name, IReadOnlyList<string> Values);
