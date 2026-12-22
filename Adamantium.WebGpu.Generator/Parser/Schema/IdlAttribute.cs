namespace Adamantium.WebGpu.Generator.Parser.Schema;

/// <summary>An attribute of an interface.</summary>
public sealed record IdlAttribute(string Name, IdlType Type, bool IsReadOnly);
