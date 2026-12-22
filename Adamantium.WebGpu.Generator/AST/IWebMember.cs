using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.AST;

/// <summary>A field of a dictionary or a parameter of a method: what C# writes for the page's script to read.</summary>
public interface IWebMember
{
    string Name { get; }

    /// <summary>The name in the description, which is the script's.</summary>
    string OriginalName { get; }

    BindingType Type { get; }

    bool IsRequired { get; }

    /// <summary>The value the description gives one that is left out, as it writes it.</summary>
    string DefaultValue { get; }

    /// <summary>Whether it goes with a word that says if it is there.</summary>
    bool MayBeAbsent => Type.GetKind() == WebTypeKind.Dictionary
        ? !IsRequired || Type is NullableType
        : Type.IsValue() && (Type is NullableType || !IsRequired && DefaultValue == null);
}
