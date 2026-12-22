using Adamantium.WebGpu.Generator.AST;
using Adamantium.WebGpu.Generator.Extensions;
using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Names mixins, fields, properties and the methods answered later as C# does.</summary>
public sealed class MemberNamesPass : PreGeneratorPass
{
    private const string Later = "Async";

    public MemberNamesPass()
    {
        Options.VisitClasses = true;
        Options.VisitFields = true;
        Options.VisitProperties = true;
        Options.VisitMethods = true;
    }

    public override bool VisitClass(Class @class)
    {
        if (@class is WebClass { IsMixin: true }) @class.Name = "I" + @class.Name.Replace("Mixin", "");
        return true;
    }

    public override bool VisitField(Field field)
    {
        // By the description's name: one that is a word of C# has an @ before it by now. A union's field has none.
        if (field.OriginalName != null) field.Name = field.OriginalName.Capitalize();
        return true;
    }

    public override bool VisitProperty(Property property)
    {
        property.Name = property.OriginalName.Capitalize();
        return true;
    }

    public override bool VisitMethod(Method method)
    {
        if (method.ReturnType.GetKind() == WebTypeKind.Promise && !method.Name.EndsWith(Later)) method.Name += Later;
        return true;
    }
}
