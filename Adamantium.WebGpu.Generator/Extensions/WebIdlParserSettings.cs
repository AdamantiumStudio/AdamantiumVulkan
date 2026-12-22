namespace Adamantium.WebGpu.Generator.Extensions;

/// <summary>What the parser needs to know besides the module's own file.</summary>
public sealed class WebIdlParserSettings
{
    public List<string> MoreFiles { get; } = [];

    public HashSet<string> PageTypes { get; } = [];

    public HashSet<string> ValueTypes { get; } = [];

    public required string Specification { get; init; }
}
