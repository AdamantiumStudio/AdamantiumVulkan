using Adamantium.WebGpu.Generator.AST;
using Adamantium.WebGpu.Generator.Extensions;
using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.CodeGeneration;
using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.CodeGeneration;

/// <summary>Generates the page's half of the binding: a reader for each type, a function for each call.</summary>
public sealed class WebGpuScriptGenerator(ProcessingContext context, IEnumerable<TranslationUnit> units,
    string handWritten) : CodeGenerator(context, units, GeneratorCategory.Undefined)
{
    public override string FolderName => "";

    public override string GetFileName(TranslationUnit unit) => unit.Module.LibraryName;

    public override void Run()
    {
        PushBlock(CodeBlockKind.Root);
        GenerateFileHeader();
        foreach (var line in handWritten.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')) WriteLine(line);
        foreach (var unit in TranslationUnits)
        {
            GenerateNames(unit);
            GenerateReaders(unit);
            GenerateCommands(unit);
        }

        PopBlock();
    }

    public override void Run(Declaration declaration) =>
        throw new NotSupportedException("The script is one for all the declarations.");

    private static List<Enumeration> EnumsOf(TranslationUnit unit) =>
        unit.Enums.Where(item => !item.IsFlagEnum && item.AccessSpecifier == AccessSpecifier.Public).ToList();

    private void GenerateNames(TranslationUnit unit)
    {
        NewLine();
        WriteLine("const names = {");
        foreach (var item in EnumsOf(unit))
        {
            var texts = item.Items.Select(value => $"'{value.OriginalName}'");
            WriteLine($"    {item.OriginalName}: [{string.Join(", ", texts)}],");
        }

        WriteLine("};");
    }

    private void GenerateReaders(TranslationUnit unit)
    {
        NewLine();
        foreach (var item in EnumsOf(unit))
        {
            WriteLine($"const {ReaderOf(item)} = () => names.{item.OriginalName}[int()];");
        }

        foreach (var item in unit.Structs)
        {
            var fields = FieldsOf(item).Select(field => $"{field.OriginalName}: {Read(field)}");
            WriteLine($"const {ReaderOf(item)} = () => ({{ {string.Join(", ", fields)} }});");
        }

        foreach (var union in unit.Unions)
        {
            var readers = union.Fields.Select(field => ReaderOf(field.Type));
            WriteLine($"const {ReaderOf(union)} = oneOf([{string.Join(", ", readers)}]);");
        }
    }

    private void GenerateCommands(TranslationUnit unit)
    {
        NewLine();
        WriteLine("const commands = [");
        WriteLine("    undefined,");
        WriteLine("    release,");
        foreach (var call in unit.Classes.Cast<WebClass>().SelectMany(item => item.Calls).Where(call => call.IsCommand))
        {
            WriteLine($"    {FunctionOf(call)},");
        }

        WriteLine("];");
    }

    private static string ReaderOf(Declaration declaration) =>
        "read" + declaration.OriginalName.WithoutPrefix().Capitalize();

    private static IEnumerable<WebField> FieldsOf(Class dictionary)
    {
        var chain = new Stack<Class>();
        for (var item = dictionary; item != null; item = item.ExtendedFrom) chain.Push(item);
        return chain.SelectMany(item => item.Fields).Cast<WebField>();
    }

    private static string Read(IWebMember member) =>
        member.MayBeAbsent ? $"optional({ReaderOf(member.Type)})" : Read(member.Type);

    private static string Read(BindingType type) => type.GetKind() switch
    {
        WebTypeKind.List when type.GetElement() is NullableType element && element.GetKind() != WebTypeKind.Object =>
            $"listOfOptional({ReaderOf(element)})",
        WebTypeKind.List => $"list({ReaderOf(type.GetElement())})",
        WebTypeKind.Map => $"map({ReaderOf(type.GetElement())})",
        _ => ReaderOf(type) + "()"
    };

    private static string ReaderOf(BindingType type) => type.GetKind() switch
    {
        WebTypeKind.Boolean => "boolean",
        WebTypeKind.Int32 => "int",
        WebTypeKind.UInt32 or WebTypeKind.Flags => "uint",
        WebTypeKind.UInt64 => "ulong",
        WebTypeKind.Single => "float",
        WebTypeKind.Double => "double",
        WebTypeKind.Text => "text",
        WebTypeKind.Object => "object",
        WebTypeKind.Bytes => "bytes",
        _ => ReaderOf(type.Unwrap().Declaration)
    };

    private static string FunctionOf(WebMethod call)
    {
        var name = char.ToLowerInvariant(call.CommandName[0]) + call.CommandName[1..];
        if (call.Kind == WebMethodKind.Set)
        {
            return $"function {name}() {{ object().{call.OriginalName} = {Read(call.Parameters[0].Type)}; }}";
        }

        var returns = call.ReturnType.GetKind();
        var isObject = returns == WebTypeKind.Object;
        var target = isObject ? "const self = object(), id = int(); " : "";
        // What the page failed to make, and said so, is disposed as everything else is.
        var self = isObject ? "self" : call.FreesMemory ? "object()?" : "object()";
        if (call.Kind == WebMethodKind.Get)
        {
            return isObject
                ? $"function {name}() {{ {target}objects[id] = self.{call.OriginalName}; }}"
                : $"function {name}() {{ return object().{call.OriginalName}; }}";
        }

        var arguments = call.WebParameters.Select(parameter =>
            parameter.Type.GetKind() == WebTypeKind.Words ? "u32, words(), count" : Read(parameter));
        // Mapping a buffer goes through the part written by hand, which has to know what is mapped.
        var made = call.CommandName == "BufferMapAsync"
            ? $"mapBuffer({string.Join(", ", arguments.Prepend(self))})"
            : $"{self}.{call.OriginalName}({string.Join(", ", arguments)})";
        return returns switch
        {
            WebTypeKind.Object => $"function {name}() {{ {target}objects[id] = {made}; }}",
            WebTypeKind.Promise => $"function {name}() {{ return {made}; }}",
            _ => $"function {name}() {{ {made}; }}"
        };
    }
}
