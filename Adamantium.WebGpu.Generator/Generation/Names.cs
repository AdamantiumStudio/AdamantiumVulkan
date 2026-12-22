using System.Text;

namespace Adamantium.WebGpu.Generator.Generation;

/// <summary>What the names of the description are in C# and in the page's script.</summary>
public static class Names
{
    /// <summary>GPUBuffer is GpuBuffer.</summary>
    public static string Type(string name) => name.StartsWith("GPU") ? "Gpu" + name[3..]
        : name.StartsWith("WGSL") ? "Wgsl" + name[4..]
        : name;

    /// <summary>GPUBuffer is Buffer; GPU itself is Gpu.</summary>
    public static string WithoutPrefix(string name) =>
        name == "GPU" ? "Gpu" : name.StartsWith("GPU") ? name[3..] : name;

    /// <summary>mipLevelCount is MipLevelCount.</summary>
    public static string Member(string name) => char.ToUpperInvariant(name[0]) + name[1..];

    /// <summary>MipLevelCount is mipLevelCount.</summary>
    public static string Local(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    /// <summary>MAP_READ is MapRead.</summary>
    public static string Constant(string name) =>
        string.Concat(name.Split('_').Select(word => word[0] + word[1..].ToLowerInvariant()));

    /// <summary>rgba8unorm-srgb is Rgba8UnormSrgb, float32x2 is Float32x2, 2d-array is Dimension2DArray.</summary>
    public static string EnumValue(string value)
    {
        var name = new StringBuilder();
        foreach (var part in value.Split('-'))
        {
            if (name.Length > 0 && char.IsDigit(part[0]) && char.IsDigit(name[^1])) name.Append('_');
            for (var i = 0; i < part.Length; i++)
            {
                var isBetweenDigits = part[i] == 'x' && i > 0 && i + 1 < part.Length && char.IsDigit(part[i + 1]);
                var startsWord = i == 0 || char.IsDigit(part[i - 1]);
                name.Append(startsWord && !isBetweenDigits ? char.ToUpperInvariant(part[i]) : part[i]);
            }
        }

        return char.IsDigit(name[0]) ? "Dimension" + name : name.ToString();
    }
}
