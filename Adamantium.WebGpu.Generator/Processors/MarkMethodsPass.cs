using Adamantium.WebGpu.Generator.AST;
using QuantumBinding.Generator.AST;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Marks methods of what the description does not tell of them.</summary>
public sealed class MarkMethodsPass(IReadOnlyCollection<string> names, Action<WebMethod> mark) : NamesPass(names)
{
    public override bool VisitTranslationUnit(TranslationUnit translationUnit)
    {
        foreach (var @class in translationUnit.Classes)
        {
            foreach (var method in @class.Methods.Where(item => IsNamed(@class, item))) mark((WebMethod)method);
        }

        return true;
    }
}
