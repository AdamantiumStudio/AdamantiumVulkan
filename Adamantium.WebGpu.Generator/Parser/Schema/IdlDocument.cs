namespace Adamantium.WebGpu.Generator.Parser.Schema;

/// <summary>Everything the parsed descriptions define, by name, in the order they define it.</summary>
public sealed class IdlDocument
{
    public Dictionary<string, IdlEnum> Enums { get; } = [];

    public Dictionary<string, IdlConstants> Constants { get; } = [];

    public Dictionary<string, IdlDictionary> Dictionaries { get; } = [];

    public Dictionary<string, IdlInterface> Interfaces { get; } = [];

    public List<IdlInclude> Includes { get; } = [];

    public Dictionary<string, IdlType> Typedefs { get; } = [];
}
