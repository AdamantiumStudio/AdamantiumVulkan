namespace Adamantium.WebGpu.Generator.Parser.Schema;

/// <summary>A piece of WebIDL text and the line it stands on.</summary>
public readonly record struct IdlToken(IdlTokenKind Kind, string Value, int Line);
