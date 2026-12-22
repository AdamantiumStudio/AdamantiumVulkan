using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Begins the names of properties with a capital, as CapitalizePass does those of fields and methods, and ends
/// the names of methods that are answered later with Async.</summary>
public sealed class MemberNamesPass : PreGeneratorPass
{
    private const string Later = "Async";

    public MemberNamesPass()
    {
        Options.VisitProperties = true;
        Options.VisitMethods = true;
    }

    public override bool VisitProperty(Property property)
    {
        property.Name = char.ToUpperInvariant(property.Name[0]) + property.Name[1..];
        return true;
    }

    public override bool VisitMethod(Method method)
    {
        if (method.ReturnType.GetKind() == WebTypeKind.Promise && !method.Name.EndsWith(Later)) method.Name += Later;
        return true;
    }
}
