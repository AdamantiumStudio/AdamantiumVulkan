namespace Adamantium.WebGpu.Generator.Extensions;

/// <summary>The names of the description in parts.</summary>
public static class WebNames
{
    /// <summary>What the names of WebGPU's types begin with.</summary>
    public const string Prefix = "GPU";

    /// <summary>GPUBuffer is Buffer; GPU itself is Gpu.</summary>
    public static string WithoutPrefix(this string name) =>
        name == Prefix ? "Gpu" : name.StartsWith(Prefix) ? name[Prefix.Length..] : name;

    /// <summary>mipLevelCount is MipLevelCount.</summary>
    public static string Capitalize(this string name) => char.ToUpperInvariant(name[0]) + name[1..];
}
