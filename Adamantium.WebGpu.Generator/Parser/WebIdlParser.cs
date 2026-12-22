using System.Globalization;
using Adamantium.WebGpu.Generator.AST;
using Adamantium.WebGpu.Generator.Extensions;
using Adamantium.WebGpu.Generator.Parser.Schema;
using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Parser;
using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.Parser;

/// <summary>Gives QuantumBinding the declarations of a WebIDL description: an interface is a class, a dictionary a
/// struct with a field for each member, a namespace of constants an enum of flags.</summary>
public sealed class WebIdlParser(WebIdlParserSettings settings) : IMetadataProvider
{
    private const string Flags = "Flags";

    private readonly Dictionary<string, Declaration> _declared = [];
    private readonly Dictionary<string, Class> _unions = [];
    private IdlDocument _document;
    private TranslationUnit _unit;

    public ParseResult Parse(TranslationUnit unit, string file)
    {
        _unit = unit;
        _document = new IdlDocument();
        foreach (var source in settings.MoreFiles.Append(file)) WebIdlReader.Read(File.ReadAllText(source), _document);

        DeclareEnums();
        DeclareFlags();
        DeclareStructures();
        DeclareDictionaries();
        DeclareInterfaces();
        MapMembers();
        MapInterfaces();
        return ParseResult.Success;
    }

    public void Dispose()
    {
    }

    private void DeclareEnums()
    {
        foreach (var item in _document.Enums.Values)
        {
            var declared = new Enumeration { InheritanceType = "int" };
            for (var i = 0; i < item.Values.Count; i++) AddItem(declared, item.Values[i], i);
            Declare(item.Name, declared, "enumdef-");
        }
    }

    private void DeclareFlags()
    {
        foreach (var item in _document.Constants.Values)
        {
            var declared = new Enumeration { InheritanceType = "uint", IsFlagEnum = true };
            AddItem(declared, "NONE", 0);
            foreach (var (name, value) in item.Values)
            {
                AddItem(declared, name, value.StartsWith("0x")
                    ? uint.Parse(value[2..], NumberStyles.HexNumber)
                    : uint.Parse(value));
            }

            Declare(item.Name, declared, "namespacedef-");
        }
    }

    private static void AddItem(Enumeration declared, string name, Int128 value) => declared.Items.Add(
        new EnumerationItem { Name = name, OriginalName = name, Value = value, Enumeration = declared });

    private void DeclareStructures()
    {
        foreach (var (name, type) in _document.Typedefs)
        {
            // GPUColor is a list of numbers or a GPUColorDict; in C# it is the second, a value.
            if (type.Name != IdlType.Union || type.Arguments is not [{ Name: "sequence" }, var dictionary]) continue;

            var declared = new Class { ClassType = ClassType.Struct, IsSimpleType = true };
            Declare(name, declared, "dictdef-", dictionary.Name);
            _declared.Add(dictionary.Name, declared);
        }
    }

    private void DeclareDictionaries()
    {
        foreach (var item in _document.Dictionaries.Values.Where(item => !_declared.ContainsKey(item.Name)))
        {
            Declare(item.Name, new Class { ClassType = ClassType.Struct }, "dictdef-");
        }
    }

    private void DeclareInterfaces()
    {
        foreach (var item in _document.Interfaces.Values)
        {
            Declare(item.Name, new WebClass { IsMixin = item.IsMixin, IsSetOfNames = item.IsSetOfNames }, "");
        }
    }

    private void Declare(string name, Declaration declaration, string anchor, string originalName = null)
    {
        declaration.Name = name;
        declaration.OriginalName = originalName ?? name;
        var place = settings.Specification + anchor + declaration.OriginalName.ToLowerInvariant();
        Describe(declaration, $"WebGPU's {declaration.OriginalName}: {place}");
        _declared.Add(name, declaration);
        Add(declaration);
    }

    private static void Describe(Declaration declaration, string text) =>
        declaration.Comment = new Comment { Text = text, BriefText = text };

    private void Add(Declaration declaration)
    {
        declaration.Owner = _unit;
        _unit.AddDeclaration(declaration);
    }

    private Class FindBase(string name)
    {
        // A base of the page's own, as EventTarget, is not described here and adds nothing.
        return name != null && _declared.TryGetValue(name, out var declared) ? (Class)declared : null;
    }

    private void MapMembers()
    {
        foreach (var declared in _unit.Structs)
        {
            var item = _document.Dictionaries[declared.OriginalName];
            declared.ExtendedFrom = FindBase(item.Base);
            foreach (var member in item.Members)
            {
                declared.AddField(new WebField(member.Name)
                {
                    OriginalName = member.Name, Type = Resolve(member.Type), IsRequired = member.IsRequired,
                    DefaultValue = member.Default, Owner = _unit
                });
            }
        }
    }

    private void MapInterfaces()
    {
        foreach (var item in _document.Interfaces.Values)
        {
            var declared = (WebClass)_declared[item.Name];
            declared.ExtendedFrom = FindBase(item.Base);
            declared.Mixins.AddRange(item.Mixins.Select(name => (WebClass)_declared[name]));
            foreach (var attribute in item.Attributes) declared.AddProperty(PropertyOf(declared, attribute));
            foreach (var method in item.Methods) declared.AddMethod(MethodOf(declared, method));
        }
    }

    private Property PropertyOf(WebClass owner, IdlAttribute attribute)
    {
        // The usage of a buffer or a texture is described as a plain number.
        var type = attribute.Type.Name == "GPUFlagsConstant" &&
                   _declared.TryGetValue(owner.OriginalName + "Usage", out var flags)
            ? TypeOf(flags)
            : Resolve(attribute.Type);
        var property = new Property
        {
            Name = attribute.Name, OriginalName = attribute.Name, Type = type, Owner = _unit,
            Getter = Create(WebMethodKind.Get, owner, attribute.Name, type)
        };
        if (attribute.IsReadOnly) return property;

        property.Setter = Create(WebMethodKind.Set, owner, attribute.Name, new BuiltinType(PrimitiveType.Void));
        property.Setter.AddParameter(new WebParameter("value") { OriginalName = "value", Type = type });
        return property;
    }

    private WebMethod MethodOf(WebClass owner, IdlMethod method)
    {
        var result = Create(WebMethodKind.Call, owner, method.Name, Resolve(method.Returns));
        foreach (var parameter in method.Parameters)
        {
            result.AddParameter(new WebParameter(parameter.Name)
            {
                OriginalName = parameter.Name, Type = Resolve(parameter.Type), IsOptional = !parameter.IsRequired,
                DefaultValue = parameter.Default
            });
        }

        return result;
    }

    private WebMethod Create(WebMethodKind kind, WebClass owner, string name, BindingType returnType) =>
        new(kind) { Name = name, OriginalName = name, Class = owner, ReturnType = returnType, Owner = _unit };

    private BindingType Resolve(IdlType type)
    {
        var resolved = Resolve(type, null);
        return type.IsNullable ? MakeNullable(resolved) : resolved;
    }

    private static BindingType MakeNullable(BindingType type) => type is NullableType ? type : new NullableType(type);

    private BindingType Resolve(IdlType type, string typedefName)
    {
        switch (type.Name)
        {
            case "undefined":
                return new BuiltinType(PrimitiveType.Void);
            case "boolean":
                return new BuiltinType(PrimitiveType.Bool);
            case "long":
                return new BuiltinType(PrimitiveType.Int32);
            case "unsigned long" or "unsigned short":
                return ResolveNumber(typedefName);
            case "unsigned long long":
                return new BuiltinType(PrimitiveType.UInt64);
            case "float":
                return new BuiltinType(PrimitiveType.Float);
            case "double":
                return new BuiltinType(PrimitiveType.Double);
            case "DOMString" or "USVString":
                return new BuiltinType(PrimitiveType.String);
            case "AllowSharedBufferSource":
                return new PointerType { Pointee = new BuiltinType(PrimitiveType.Byte) };
            case "Uint32Array":
                return new PointerType { Pointee = new BuiltinType(PrimitiveType.UInt32) };
            case "sequence" or "FrozenArray":
                return new ArrayType { SizeType = ArraySizeType.Incomplete, ElementType = Resolve(type.Arguments[0]) };
            case "record":
                return new MapType(Resolve(type.Arguments[1]).Unwrap());
            case "Promise":
                return new PromiseType(Resolve(type.Arguments[0]));
            case IdlType.Union:
                return ResolveUnion(type, typedefName);
        }

        if (_declared.TryGetValue(type.Name, out var declared)) return TypeOf(declared);
        if (_document.Typedefs.TryGetValue(type.Name, out var typedef)) return Resolve(typedef, type.Name);

        // A type of the page: a canvas, a picture, a video.
        return new CustomType(type.Name);
    }

    private BindingType ResolveNumber(string typedefName) =>
        typedefName != null && typedefName.EndsWith(Flags) &&
        _declared.TryGetValue(typedefName[..^Flags.Length], out var declared)
            ? TypeOf(declared)
            : new BuiltinType(PrimitiveType.UInt32);

    private BindingType ResolveUnion(IdlType type, string typedefName)
    {
        var parts = type.Arguments.Where(part => part.Name != "undefined").ToList();
        if (parts.Count == 1) return MakeNullable(Resolve(parts[0]));

        var alternatives = parts.Select(Resolve).ToList();
        if (alternatives.All(part => part is CustomType { Declaration: null })) return alternatives[0];

        const string prefix = "GPU";
        var name = typedefName ??
                   prefix + string.Join("Or", parts.Select(part => part.Name.Replace(prefix, "")));
        if (_unions.TryGetValue(name, out var union)) return TypeOf(union);

        union = new Class { ClassType = ClassType.Union, Name = name, OriginalName = name };
        Describe(union, $"One of {string.Join(", ", alternatives)}; each turns into it.");
        foreach (var part in alternatives) union.AddField(new WebField(part.ToString()) { Type = part, Owner = _unit });

        _unions.Add(name, union);
        Add(union);
        return TypeOf(union);
    }

    private static CustomType TypeOf(Declaration declaration) =>
        new(declaration.Name) { Declaration = declaration };
}
