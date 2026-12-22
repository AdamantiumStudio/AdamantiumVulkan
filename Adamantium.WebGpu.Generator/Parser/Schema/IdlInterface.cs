namespace Adamantium.WebGpu.Generator.Parser.Schema;

/// <summary>An interface or a mixin, its partial definitions together.</summary>
public sealed class IdlInterface(string name, bool isMixin)
{
    public string Name { get; } = name;

    public bool IsMixin { get; } = isMixin;

    public string Base { get; set; }

    public bool IsSetOfNames { get; set; }

    public List<IdlAttribute> Attributes { get; } = [];

    public List<IdlMethod> Methods { get; } = [];

    public List<string> Mixins { get; } = [];
}
