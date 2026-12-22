namespace Adamantium.WebGpu.Generator.Idl;

/// <summary>A namespace of constants: the flags of a bit mask.</summary>
public sealed record IdlConstants(string Name, IReadOnlyList<(string Name, string Value)> Values);
