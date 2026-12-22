namespace Adamantium.WebGpu.Generator.Extensions;

/// <summary>What the parser reads besides the module's own file.</summary>
public sealed class WebIdlParserSettings
{
    /// <summary>Descriptions of the types that the module's file names and does not define.</summary>
    public List<string> MoreFiles { get; } = [];

    /// <summary>The specification the declarations' comments point into, up to the name of a definition.</summary>
    public required string Specification { get; init; }
}
