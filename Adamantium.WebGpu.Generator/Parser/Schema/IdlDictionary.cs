namespace Adamantium.WebGpu.Generator.Parser.Schema;

/// <summary>A dictionary: the plain object a method takes.</summary>
public sealed record IdlDictionary(string Name, string Base, IReadOnlyList<IdlMember> Members);
