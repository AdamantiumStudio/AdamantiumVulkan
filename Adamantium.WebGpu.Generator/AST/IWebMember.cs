using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.AST;

/// <summary>What C# writes for the page's script to read: a field of a dictionary or a parameter of a method.</summary>
public interface IWebMember
{
    string Name { get; }

    string OriginalName { get; }

    BindingType Type { get; }

    bool IsRequired { get; }

    string DefaultValue { get; }

    bool MayBeAbsent => Type.GetKind() == WebTypeKind.Dictionary
        ? !IsRequired || Type is NullableType
        : Type.IsValue() && (Type is NullableType || !IsRequired && DefaultValue == null);
}
