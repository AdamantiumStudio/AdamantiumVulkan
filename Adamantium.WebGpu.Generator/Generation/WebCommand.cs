namespace Adamantium.WebGpu.Generator.Generation;

/// <summary>One call the page's script makes for C#: a method, or getting or setting an attribute.</summary>
public sealed record WebCommand(int Number, string Owner, string Name, string ScriptName, WebType Returns,
    IReadOnlyList<WebMember> Parameters, WebCommandKind Kind)
{
    public string FullName => Names.WithoutPrefix(Owner) + Name;
}
