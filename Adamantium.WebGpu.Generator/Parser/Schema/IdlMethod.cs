namespace Adamantium.WebGpu.Generator.Parser.Schema;

/// <summary>A method of an interface; overloads are methods of one name.</summary>
public sealed record IdlMethod(string Name, IdlType Returns, IReadOnlyList<IdlMember> Parameters);
