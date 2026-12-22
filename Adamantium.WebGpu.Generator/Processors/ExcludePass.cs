using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Leaves out types, and members named as GPUBuffer.getMappedRange, by the names of the description.</summary>
public sealed class ExcludePass(IReadOnlyCollection<string> names) : PreGeneratorPass
{
    private readonly HashSet<string> _found = [];

    public override bool VisitTranslationUnit(TranslationUnit translationUnit)
    {
        foreach (var declaration in translationUnit.Declarations.Where(item => IsNamed(item.OriginalName)).ToList())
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

    public override void OnComplete()
    {
        var missing = names.Except(_found).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException("The description has nothing of the name: " +
                                                string.Join(", ", missing));
        }
    }

    private bool IsExcluded(Class owner, Declaration member) => IsNamed($"{owner.OriginalName}.{member.OriginalName}");

    private bool IsNamed(string name)
    {
        if (!names.Contains(name)) return false;

        _found.Add(name);
        return true;
    }
}
