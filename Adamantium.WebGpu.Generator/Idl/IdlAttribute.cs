namespace Adamantium.WebGpu.Generator.Idl;

/// <summary>An attribute of an interface.</summary>
public sealed record IdlAttribute(string Name, IdlType Type, bool IsReadOnly);
