using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;
using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Stops at a member the binding cannot pass, which would be generated wrong.</summary>
public sealed class CheckMembersPass : PreGeneratorPass
{
    public CheckMembersPass()
    {
        Options.VisitProperties = true;
        Options.VisitMethods = true;
    }

    public override bool VisitProperty(Property property)
    {
        var kind = property.Type.GetKind();
        var isRead = property.Type is NullableType
            ? kind is WebTypeKind.Enum or WebTypeKind.Text or WebTypeKind.Object
            : kind is not (WebTypeKind.Dictionary or WebTypeKind.Value or WebTypeKind.Union or WebTypeKind.Map
                or WebTypeKind.Bytes or WebTypeKind.Words) &&
              (kind != WebTypeKind.List || property.Type.GetElement().GetKind() == WebTypeKind.Object);
        if (!isRead) throw Unsupported(property.Getter, $"an attribute of the type {property.Type}");

        if (property.Setter != null && kind is WebTypeKind.Object or WebTypeKind.Promise or WebTypeKind.List)
        {
            throw Unsupported(property.Getter, $"setting an attribute of the type {property.Type}");
        }

        return true;
    }

    public override bool VisitMethod(Method method)
    {
        var returns = method.ReturnType;
        var isAsked = returns is not NullableType && returns.GetKind() == WebTypeKind.Enum &&
                      method.Parameters.Count == 0;
        if (!isAsked && !IsCommand(returns)) throw Unsupported(method, $"an answer of the type {returns}");

        if (method.Parameters.SkipLast(1).Any(parameter => parameter.Type.GetKind() == WebTypeKind.List))
        {
            throw Unsupported(method, "a list that is not the last parameter");
        }

        return true;
    }

    private static bool IsCommand(BindingType returns) =>
        returns.GetKind() is WebTypeKind.Nothing or WebTypeKind.Object or WebTypeKind.Promise;

    private static NotSupportedException Unsupported(Method member, string what) =>
        new($"{member.Class.OriginalName}.{member.OriginalName}: the generator does not know {what}.");
}
