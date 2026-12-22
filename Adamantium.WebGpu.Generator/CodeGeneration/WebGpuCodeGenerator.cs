using Adamantium.WebGpu.Generator.AST;
using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.CodeGeneration;
using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.CodeGeneration;

/// <summary>Generates the C# half of the binding: members that write their calls into the stream of commands, which the
/// page's script reads.</summary>
public sealed partial class WebGpuCodeGenerator : CSharpCodeGenerator
{
    private const string Commands = "Commands";

    public WebGpuCodeGenerator(ProcessingContext context, IEnumerable<TranslationUnit> units,
        GeneratorCategory category) : base(context, units, category)
    {
        TypePrinter = new WebTypePrinter(context.Options);
    }

    public override bool IsInteropGenerator => false;

    protected override void GenerateUsings()
    {
        PushBlock(CodeBlockKind.Usings);
        WriteLine("using System;");
        WriteLine("using System.Collections.Generic;");
        WriteLine("using System.Threading.Tasks;");
        UsingsBlock = PopBlock();
    }

    protected override void GenerateClass(Class @class)
    {
        GenerateCommentIfNotEmpty(@class.Comment);
        switch (@class)
        {
            case WebClass { IsMixin: true } mixin:
                GenerateMixin(mixin);
                break;
            case WebClass owner:
                GenerateObject(owner);
                break;
            case { ClassType: ClassType.Union }:
                GenerateUnion(@class);
                break;
            case { IsSimpleType: true }:
                GenerateValue(@class);
                break;
            default:
                GenerateDictionary(@class);
                break;
        }
    }

    private string Print(BindingType type) => type.Visit(TypePrinter).ToString();

    private void WriteMember(string commands, IWebMember member, bool isArgument)
    {
        if (member.MayBeAbsent)
        {
            WritePresent(commands, member.Name, member.Type);
        }
        else
        {
            WriteValue(commands, member.Name, member.Type, isArgument);
        }
    }

    private void WritePresent(string commands, string value, BindingType type)
    {
        // A union made of null is as absent as none.
        var isValue = type.IsValue();
        var test = type.GetKind() == WebTypeKind.Union ? " is { IsNull: false }" : isValue ? ".HasValue" : " != null";
        WriteLine($"if ({commands}.WritePresence({value}{test}))");
        WriteOpenBraceAndIndent();
        WriteValue(commands, isValue ? value + ".Value" : value, type.Unwrap(), false);
        UnindentAndWriteCloseBrace();
    }

    private void WriteValue(string commands, string value, BindingType type, bool isArgument)
    {
        switch (type.GetKind())
        {
            case WebTypeKind.Enum:
                WriteLine($"{commands}.Write((int){value});");
                break;
            case WebTypeKind.Flags:
                WriteLine($"{commands}.Write((uint){value});");
                break;
            case WebTypeKind.Dictionary or WebTypeKind.Value or WebTypeKind.Union:
                WriteLine($"{value}.Write({commands});");
                break;
            case WebTypeKind.Object when type is not NullableType:
                WriteLine($"{commands}.WriteNeeded({value});");
                break;
            case WebTypeKind.Text when isArgument:
                WriteLine($"{commands}.Write({value} ?? \"\");");
                break;
            case WebTypeKind.List:
                WriteList(commands, value, type.GetElement(), isArgument);
                break;
            case WebTypeKind.Map:
                WriteMap(commands, value, type.GetElement());
                break;
            default:
                WriteLine($"{commands}.Write({value});");
                break;
        }
    }

    private void WriteList(string commands, string value, BindingType element, bool isArgument)
    {
        WriteLine(isArgument ? $"{commands}.Write({value}.Length);" : $"if ({commands}.WriteCount({value}) > 0)");
        if (!isArgument) WriteOpenBraceAndIndent();
        WriteLine($"foreach (var item in {value})");
        WriteOpenBraceAndIndent();
        if (element is NullableType && element.GetKind() != WebTypeKind.Object)
        {
            WritePresent(commands, "item", element);
        }
        else
        {
            WriteValue(commands, "item", element, false);
        }

        UnindentAndWriteCloseBrace();
        if (!isArgument) UnindentAndWriteCloseBrace();
    }

    private void WriteMap(string commands, string value, BindingType element)
    {
        WriteLine($"if ({commands}.WriteCount({value}) > 0)");
        WriteOpenBraceAndIndent();
        WriteLine($"foreach (var (key, item) in {value})");
        WriteOpenBraceAndIndent();
        WriteLine($"{commands}.Write(key);");
        WriteValue(commands, "item", element, false);
        UnindentAndWriteCloseBrace();
        UnindentAndWriteCloseBrace();
    }
}
