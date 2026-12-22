using System.Text;
using QuantumBinding.Generator;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Names the items of enums of texts, whose dashes EnumItemsRenamePass does not know.</summary>
public sealed class EnumItemNamesPass() : EnumItemsRenamePass(CasePattern.PascalCase)
{
    public override bool VisitEnum(Enumeration enumeration)
    {
        if (enumeration.IsFlagEnum) return base.VisitEnum(enumeration);

        foreach (var item in enumeration.Items) item.Name = NameOf(item.OriginalName);
        return true;
    }

    /// <summary>rgba8unorm-srgb is Rgba8UnormSrgb, float32x2 is Float32x2, 2d-array is Dimension2DArray.</summary>
    public static string NameOf(string value)
    {
        if (value.Length == 0) return "None";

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
