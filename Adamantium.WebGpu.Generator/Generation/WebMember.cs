using Adamantium.WebGpu.Generator.Idl;

namespace Adamantium.WebGpu.Generator.Generation;

/// <summary>A member of a dictionary or a parameter of a method; one that may be absent has a word saying so.</summary>
public sealed record WebMember(string Name, WebType Type, bool IsRequired, string Default)
{
    public bool MayBeAbsent => Type.Kind == WebTypeKind.Dictionary
        ? !IsRequired || Type.IsNullable
        : Type.IsValueInCSharp && (Type.IsNullable || !IsRequired && Default == null);

    /// <summary>The member of the description with its type found.</summary>
    public static WebMember From(IdlMember member, TypeResolver types) =>
        new(member.Name, types.Resolve(member.Type), member.IsRequired, member.Default);
}
