namespace Adamantium.WebGpu.Generator.Parser.Schema;

/// <summary>A member of a dictionary, or a parameter of a method: optional ones may be left out.</summary>
public sealed record IdlMember(string Name, IdlType Type, bool IsRequired, string Default);
