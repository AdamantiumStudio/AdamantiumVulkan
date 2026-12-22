using QuantumBinding.Generator.AST;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Leaves out types, and members named as GPUBuffer.getMappedRange, by the names of the description.</summary>
public sealed class ExcludePass(IReadOnlyCollection<string> names) : NamesPass(names)
{
    public override bool VisitTranslationUnit(TranslationUnit translationUnit)
    {
        foreach (var declaration in translationUnit.Declarations.Where(item => IsNamed(item.OriginalName)).ToList())
        {
            translationUnit.RemoveDeclaration(declaration);
        }

        foreach (var @class in translationUnit.Classes)
        {
            foreach (var property in @class.Properties.Where(item => IsNamed(@class, item)).ToList())
            {
                @class.RemoveProperty(property.Name);
            }

            foreach (var method in @class.Methods.Where(item => IsNamed(@class, item))) @class.RemoveMethod(method);
        }

        return true;
    }
}
