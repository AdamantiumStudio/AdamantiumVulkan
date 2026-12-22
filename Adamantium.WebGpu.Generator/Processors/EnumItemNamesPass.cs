using System.Text;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Names the items of enums as C# does: EnumItemsRenamePass knows neither the names a dash parts nor those
/// that begin with a digit.</summary>
public sealed class EnumItemNamesPass : PreGeneratorPass
{
    public EnumItemNamesPass()
    {
        Options.VisitEnums = true;
        Options.VisitEnumItems = true;
    }

    public override bool VisitEnumItem(EnumerationItem item)
    {
        item.Name = item.Enumeration.IsFlagEnum ? NameOfFlag(item.Name) : NameOf(item.Name);
        return true;
    }

    /// <summary>rgba8unorm-srgb is Rgba8UnormSrgb, float32x2 is Float32x2, 2d-array is Dimension2DArray.</summary>
    public static string NameOf(string value)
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

    private static string NameOfFlag(string value)
    {
        // MAP_READ is MapRead.
        return string.Concat(value.Split('_').Select(word => word[0] + word[1..].ToLowerInvariant()));
    }
}
