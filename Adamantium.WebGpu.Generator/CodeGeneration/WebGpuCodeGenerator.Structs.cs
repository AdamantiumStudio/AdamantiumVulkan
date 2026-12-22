using Adamantium.WebGpu.Generator.AST;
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
        WriteLine($"public {(hasDerived ? "" : "sealed ")}class {@class.Name}{bases}");
        WriteOpenBraceAndIndent();
        var fields = @class.Fields.Cast<WebField>().ToList();
        foreach (var field in fields)
        {
            WriteLine($"public {(field.IsRequired ? "required " : "")}{TypeOf(field)} {field.Name} {{ get; set; }}" +
                      InitialValueOf(field));
            NewLine();
        }

        var modifier = hasBase ? "override " : hasDerived ? "virtual " : "";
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

    private string InitialValueOf(WebField field)
    {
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
        WriteLine("private readonly int _kind;");
        WriteLine("private readonly object _value;");
        NewLine();
        WriteLine($"private {union.Name}(int kind, object value)");
        WriteOpenBraceAndIndent();
        WriteLine("_kind = kind;");
        WriteLine("_value = value;");
        UnindentAndWriteCloseBrace();
        for (var i = 0; i < union.Fields.Count; i++)
        {
            NewLine();
            WriteLine($"public static implicit operator {union.Name}({Print(union.Fields[i].Type)} value) => " +
                      $"new({i + 1}, value);");
        }

        NewLine();
        WriteLine("internal bool IsNull => _value == null;");
        NewLine();
        WriteLine("internal void Write(GpuCommandStream commands)");
        WriteOpenBraceAndIndent();
        WriteLine("commands.Write(_kind);");
        WriteLine("switch (_value)");
        WriteOpenBraceAndIndent();
        GenerateCase("GpuObject value", "commands.Write(value);");
        foreach (var part in union.Fields.Select(field => field.Type))
        {
            if (part.GetKind() == WebTypeKind.Object) continue;

            GenerateCase($"{Print(part)} value",
                part.GetKind() == WebTypeKind.Enum ? "commands.Write((int)value);" : "value.Write(commands);");
        }

        WriteLine("default:");
        WriteLine($"    throw new ArgumentNullException(nameof({union.Name}));");
        UnindentAndWriteCloseBrace();
        UnindentAndWriteCloseBrace();
        UnindentAndWriteCloseBrace();
    }

    private void GenerateCase(string pattern, string statement)
    {
        WriteLine($"case {pattern}:");
        WriteLine("    " + statement);
        WriteLine("    break;");
    }
}
