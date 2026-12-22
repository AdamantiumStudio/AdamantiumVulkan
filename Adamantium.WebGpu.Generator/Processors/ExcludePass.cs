using System.Collections.Frozen;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Leaves out types, and members named as GPUBuffer.getMappedRange, by the names of the description.</summary>
public sealed class ExcludePass(IEnumerable<string> names) : PreGeneratorPass
{
    private readonly FrozenSet<string> _names = names.ToFrozenSet();

    public override bool VisitTranslationUnit(TranslationUnit translationUnit)
    {
        foreach (var declaration in translationUnit.Declarations
                     .Where(item => _names.Contains(item.OriginalName)).ToList())
        {
            translationUnit.RemoveDeclaration(declaration);
        }

        foreach (var @class in translationUnit.Classes)
        {
            foreach (var property in @class.Properties.Where(item => IsExcluded(@class, item)).ToList())
            {
                @class.RemoveProperty(property.Name);
            }

            foreach (var method in @class.Methods.Where(item => IsExcluded(@class, item))) @class.RemoveMethod(method);
        }

        return true;
    }

    private bool IsExcluded(Class owner, Declaration member) =>
        _names.Contains($"{owner.OriginalName}.{member.OriginalName}");
}
