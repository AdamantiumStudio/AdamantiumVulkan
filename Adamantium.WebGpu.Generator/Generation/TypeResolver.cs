using Adamantium.WebGpu.Generator.Idl;

namespace Adamantium.WebGpu.Generator.Generation;

/// <summary>Finds what each type of the description is, through its typedefs.</summary>
public sealed class TypeResolver
{
    private const string PageObject = "GpuPageObject";

    private readonly IdlDocument _document;
    private readonly Dictionary<string, WebType> _unions = [];
    private readonly Dictionary<string, WebType> _structures = [];

    public TypeResolver(IdlDocument document)
    {
        _document = document;
        foreach (var (name, type) in document.Typedefs)
        {
            // GPUColor is a list of numbers or a GPUColorDict; in C# it is the second, a structure.
            if (type.Name != IdlType.Union || type.Arguments is not [{ Name: "sequence" }, var dictionary]) continue;

            _structures.Add(name, new WebType(WebTypeKind.Value, dictionary.Name, Names.Type(name)));
        }
    }

    public IReadOnlyDictionary<string, WebType> Unions => _unions;

    public IEnumerable<WebType> Structures => _structures.Values;

    /// <summary>What <paramref name="type"/> is.</summary>
    public WebType Resolve(IdlType type)
    {
        var resolved = Resolve(type, null);
        return type.IsNullable ? resolved with { IsNullable = true } : resolved;
    }

    private WebType Resolve(IdlType type, string typedefName)
    {
        switch (type.Name)
        {
            case "undefined":
                return new WebType(WebTypeKind.Nothing, type.Name, "void");
            case "boolean":
                return new WebType(WebTypeKind.Boolean, type.Name, "bool");
            case "long":
                return new WebType(WebTypeKind.Int32, type.Name, "int");
            case "unsigned long" or "unsigned short":
                return ResolveNumber(typedefName);
            case "unsigned long long":
                return new WebType(WebTypeKind.UInt64, type.Name, "ulong");
            case "float":
                return new WebType(WebTypeKind.Single, type.Name, "float");
            case "double":
                return new WebType(WebTypeKind.Double, type.Name, "double");
            case "DOMString" or "USVString":
                return new WebType(WebTypeKind.Text, type.Name, "string");
            case "AllowSharedBufferSource":
                return new WebType(WebTypeKind.Bytes, type.Name, "ReadOnlySpan<byte>");
            case "Uint32Array":
                return new WebType(WebTypeKind.Words, type.Name, "ReadOnlySpan<uint>");
            case "sequence" or "FrozenArray":
                var item = Resolve(type.Arguments[0]);
                return new WebType(WebTypeKind.List, type.Name, $"IReadOnlyList<{NullableName(item)}>")
                {
                    Element = item
                };
            case "record":
                var value = Resolve(type.Arguments[1]) with { IsNullable = false };
                return new WebType(WebTypeKind.Map, type.Name, $"IReadOnlyDictionary<string, {value.CSharpName}>")
                {
                    Element = value
                };
            case "Promise":
                var result = Resolve(type.Arguments[0]);
                return new WebType(WebTypeKind.Promise, type.Name,
                    result.Kind == WebTypeKind.Nothing ? "Task" : $"Task<{result.CSharpName}>") { Element = result };
            case IdlType.Union:
                return ResolveUnion(type, typedefName);
        }

        if (_structures.TryGetValue(type.Name, out var structure)) return structure;
        if (_document.Typedefs.TryGetValue(type.Name, out var typedef)) return Resolve(typedef, type.Name);

        var name = Names.Type(type.Name);
        if (_document.Enums.ContainsKey(type.Name)) return new WebType(WebTypeKind.Enum, type.Name, name);
        if (_document.Dictionaries.ContainsKey(type.Name)) return new WebType(WebTypeKind.Dictionary, type.Name, name);
        if (_document.Interfaces.ContainsKey(type.Name)) return new WebType(WebTypeKind.Object, type.Name, name);

        // A type of the page: a canvas, a picture, a video.
        return new WebType(WebTypeKind.Object, type.Name, PageObject);
    }

    private WebType ResolveNumber(string typedefName)
    {
        const string flags = "Flags";
        if (typedefName != null && typedefName.EndsWith(flags) &&
            _document.Constants.ContainsKey(typedefName[..^flags.Length]))
        {
            var name = typedefName[..^flags.Length];
            return new WebType(WebTypeKind.Flags, name, Names.Type(name));
        }

        return new WebType(WebTypeKind.UInt32, "unsigned long", "uint");
    }

    private WebType ResolveUnion(IdlType type, string typedefName)
    {
        var parts = type.Arguments.Where(part => part.Name != "undefined").ToList();
        if (parts.Count == 1) return Resolve(parts[0]) with { IsNullable = true };

        var alternatives = parts.Select(Resolve).ToList();
        if (alternatives.All(part => part.CSharpName == PageObject)) return alternatives[0];

        var name = typedefName ??
                   "GPU" + string.Join("Or", parts.Select(part => Names.WithoutPrefix(part.Name)));
        if (!_unions.TryGetValue(name, out var union))
        {
            union = new WebType(WebTypeKind.Union, name, Names.Type(name)) { Alternatives = alternatives };
            _unions.Add(name, union);
        }

        return union;
    }

    private static string NullableName(WebType type) =>
        type.IsNullable && type.IsValueInCSharp ? type.CSharpName + "?" : type.CSharpName;
}
