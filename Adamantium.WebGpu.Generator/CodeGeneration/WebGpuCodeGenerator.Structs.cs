using Adamantium.WebGpu.Generator.AST;
using Adamantium.WebGpu.Generator.Extensions;
using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.CodeGeneration;

public sealed partial class WebGpuCodeGenerator
{
    private void GenerateValue(Class @class)
    {
        var fields = @class.Fields.Cast<WebField>().ToList();
        var parameters = fields.Select(field =>
            $"{TypeOf(field)} {field.Name}{(field.IsRequired ? "" : $" = {DefaultOf(field) ?? "null"}")}");
        WriteLine($"public readonly record struct {@class.Name}({string.Join(", ", parameters)})");
        WriteOpenBraceAndIndent();
        WriteLine("internal void Write(GpuCommandStream commands)");
        WriteOpenBraceAndIndent();
        foreach (var field in fields) WriteMember("commands", field, false);
        UnindentAndWriteCloseBrace();
        UnindentAndWriteCloseBrace();
    }

    private void GenerateDictionary(Class @class)
    {
        var hasDerived = CurrentTranslationUnit.Structs.Any(item => item.ExtendedFrom == @class);
        var hasBase = @class.ExtendedFrom != null;
        var bases = hasBase ? " : " + @class.ExtendedFrom.Name : "";
        var isValueType = @class is WebStruct { IsValueType: true };
        if (isValueType && (hasBase || hasDerived))
        {
            throw new NotSupportedException($"{@class.OriginalName} cannot be a structure: it derives or is derived from.");
        }

        WriteLine($"public {(isValueType ? "struct" : hasDerived ? "class" : "sealed class")} {@class.Name}{bases}");
        WriteOpenBraceAndIndent();
        var fields = @class.Fields.Cast<WebField>().ToList();
        foreach (var field in fields)
        {
            WriteLine($"public {(field.IsRequired ? "required " : "")}{TypeOf(field)} {field.Name} {{ get; set; }}" +
                      (isValueType ? CheckZero(field) : InitialValueOf(field)));
            NewLine();
        }

        var modifier = isValueType ? "readonly " : hasBase ? "override " : hasDerived ? "virtual " : "";
        WriteLine($"internal {modifier}void Write(GpuCommandStream commands)");
        WriteOpenBraceAndIndent();
        if (hasBase) WriteLine("base.Write(commands);");
        foreach (var field in fields) WriteField(field);
        UnindentAndWriteCloseBrace();
        UnindentAndWriteCloseBrace();
    }

    private void WriteField(WebField field)
    {
        const string commands = "commands";
        if (field.IsRequired || ((IWebMember)field).MayBeAbsent)
        {
            WriteMember(commands, field, false);
        }
        else
        {
            // One left out may be null, and an object that is needed may not.
            WriteValue(commands, field.Name, new NullableType(field.Type.Unwrap()), false);
        }
    }

    private string TypeOf(IWebMember member)
    {
        var type = Print(member.Type);
        return member.MayBeAbsent && member.Type.IsValue() && member.Type is not NullableType ? type + "?" : type;
    }

    private static string CheckZero(WebField field) =>
        field.DefaultValue == null || field.DefaultValue == "0" && field.Type is not NullableType
        ? ""
        : throw new NotSupportedException($"{field.OriginalName} of a structure is {field.DefaultValue} by default, not 0.");

    private string InitialValueOf(WebField field)
    {
        // Memory of nothing is what a list is by default already.
        if (field.Type.GetKind() == WebTypeKind.List) return "";

        var value = field.DefaultValue != null && field.Type.GetKind() == WebTypeKind.Dictionary
            ? "new()"
            : DefaultOf(field);
        return value == null ? "" : $" = {value};";
    }

    private string DefaultOf(IWebMember member)
    {
        if (member.DefaultValue == null) return null;

        return member.Type.GetKind() switch
        {
            WebTypeKind.Enum => $"{Print(member.Type.Unwrap())}.{ItemOf(member)}",
            WebTypeKind.Flags => $"({Print(member.Type)}){member.DefaultValue}",
            WebTypeKind.Single when member.DefaultValue.Contains('.') => member.DefaultValue + "f",
            WebTypeKind.Dictionary or WebTypeKind.Value or WebTypeKind.Map or WebTypeKind.Union => null,
            _ => member.DefaultValue
        };
    }

    private static string ItemOf(IWebMember member)
    {
        var text = member.DefaultValue.Trim('"');
        var declared = (Enumeration)member.Type.Unwrap().Declaration;
        return declared.Items.FirstOrDefault(item => item.OriginalName == text)?.Name ??
               throw new FormatException($"{member.OriginalName} is \"{text}\" by default, which " +
                                         $"{declared.OriginalName} has not.");
    }

    private void GenerateUnion(Class union)
    {
        WriteLine($"public readonly struct {union.Name}");
        WriteOpenBraceAndIndent();
        var unknown = union.Fields.FirstOrDefault(field => field.Type.GetKind() != WebTypeKind.Object &&
            (!field.Type.IsValue() || field.Type.Unwrap().Declaration == null));
        if (unknown != null)
        {
            throw new NotSupportedException($"{union.OriginalName}: the generator holds no {unknown.Type} in a union.");
        }

        var parts = union.Fields.Select((field, i) => (Kind: i + 1, field.Type, Field: FieldOf(field.Type))).ToList();
        var values = parts.Where(part => part.Type.GetKind() != WebTypeKind.Object).ToList();
        WriteLine("private readonly int _kind;");
        WriteLine("private readonly GpuObject _object;");
        foreach (var part in values) WriteLine($"private readonly {Print(part.Type)} {part.Field};");
        NewLine();
        WriteLine($"private {union.Name}(int kind, GpuObject value)");
        WriteOpenBraceAndIndent();
        WriteLine("_kind = kind;");
        WriteLine("_object = value;");
        UnindentAndWriteCloseBrace();
        foreach (var part in values)
        {
            NewLine();
            WriteLine($"private {union.Name}({Print(part.Type)} value)");
            WriteOpenBraceAndIndent();
            WriteLine($"_kind = {part.Kind};");
            WriteLine($"{part.Field} = value;");
            UnindentAndWriteCloseBrace();
        }

        foreach (var part in parts)
        {
            NewLine();
            WriteLine($"public static implicit operator {union.Name}({Print(part.Type)} value) => " +
                      $"new({(values.Contains(part) ? "" : $"{part.Kind}, ")}value);");
        }

        NewLine();
        WriteLine("internal bool IsNull => _object == null" +
                  $"{string.Concat(values.Select(part => $" && _kind != {part.Kind}"))};");
        NewLine();
        WriteLine("internal void Write(GpuCommandStream commands)");
        WriteOpenBraceAndIndent();
        WriteLine("commands.Write(_kind);");
        foreach (var part in values)
        {
            WriteLine($"if (_kind == {part.Kind})");
            WriteOpenBraceAndIndent();
            WriteValue("commands", part.Field, part.Type, false);
            WriteLine("return;");
            UnindentAndWriteCloseBrace();
            NewLine();
        }

        WriteLine($"commands.WriteNeeded(_object, nameof({union.Name}));");
        UnindentAndWriteCloseBrace();
        UnindentAndWriteCloseBrace();
    }

    private static string FieldOf(BindingType part)
    {
        var name = part.Unwrap().Declaration.OriginalName.WithoutPrefix();
        return "_" + char.ToLowerInvariant(name[0]) + name[1..];
    }
}
