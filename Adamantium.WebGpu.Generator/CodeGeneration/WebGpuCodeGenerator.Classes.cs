using Adamantium.WebGpu.Generator.AST;
using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Types;

namespace Adamantium.WebGpu.Generator.CodeGeneration;

public sealed partial class WebGpuCodeGenerator
{
    private void GenerateMixin(WebClass mixin)
    {
        if (!mixin.HasMembers)
        {
            IsEmpty = true;
            return;
        }

        WriteLine($"public interface {mixin.Name}");
        WriteOpenBraceAndIndent();
        foreach (var property in mixin.PlainProperties)
        {
            WriteLine($"{Print(property.Type)} {property.Name} {{ get; {(property.Setter == null ? "" : "set; ")}}}");
        }

        foreach (var property in mixin.ObjectProperties)
        {
            WriteLine($"{Print(property.Type)} {property.Name} {{ get; }}");
        }

        foreach (var method in mixin.Methods.Cast<WebMethod>()) WriteLine(SignatureOf(method) + ";");
        UnindentAndWriteCloseBrace();
    }

    private void GenerateObject(WebClass owner)
    {
        var mixins = owner.Mixins.Where(mixin => mixin.HasMembers).ToList();
        var derived = DerivedFrom(owner);
        var bases = mixins.Select(mixin => mixin.Name).Prepend(owner.ExtendedFrom?.Name ?? "GpuObject");
        WriteLine($"public {(derived.Count > 0 ? "" : "sealed ")}partial class {owner.Name} : " +
                  string.Join(", ", bases));
        WriteOpenBraceAndIndent();
        var parts = mixins.Prepend(owner).ToList();
        GenerateObjectFields(owner, parts);
        WriteLine($"internal {owner.Name}(GpuCommandStream commands) : base(commands)");
        WriteOpenBraceAndIndent();
        UnindentAndWriteCloseBrace();
        NewLine();
        WriteLine($"internal {owner.Name}(GpuCommandStream commands, int id) : base(commands, id)");
        WriteOpenBraceAndIndent();
        UnindentAndWriteCloseBrace();
        if (owner.IsSetOfNames)
        {
            NewLine();
            WriteLine("public IReadOnlySet<string> Names => _names ??= Commands.ReadNames(this);");
        }

        foreach (var part in parts) GenerateMembers(part);
        if (derived.Count > 0) GenerateFrom(owner, derived);
        GenerateDisposal(parts);
        UnindentAndWriteCloseBrace();
    }

    private List<Class> DerivedFrom(Declaration declaration) =>
        CurrentTranslationUnit.Classes.Where(item => item.ExtendedFrom == declaration).ToList();

    private string PrintRead(BindingType list) => $"IReadOnlyList<{Print(list.GetElement())}>";

    private static IEnumerable<Property> ListsOf(IEnumerable<WebClass> parts) =>
        parts.SelectMany(part => part.PlainProperties).Where(item => item.Type.GetKind() == WebTypeKind.List);

    private void GenerateObjectFields(WebClass owner, IReadOnlyList<WebClass> parts)
    {
        var fields = parts.SelectMany(part => part.ObjectProperties)
            .Select(property => $"private {Print(property.Type)} _{property.OriginalName};").ToList();
        fields.AddRange(ListsOf(parts).Select(list => $"private {PrintRead(list.Type)} _{list.OriginalName};"));
        if (owner.IsSetOfNames) fields.Add("private IReadOnlySet<string> _names;");
        foreach (var field in fields) WriteLine(field);
        if (fields.Count > 0) NewLine();
    }

    private void GenerateFrom(WebClass owner, IEnumerable<Class> derived)
    {
        NewLine();
        WriteLine($"internal static {owner.Name} From(GpuCommandStream commands, int id) => " +
                  "commands.ReadTypeName(id) switch");
        WriteOpenBraceAndIndent();
        foreach (var item in derived) WriteLine($"\"{item.OriginalName}\" => new {item.Name}(commands, id),");
        WriteLine($"_ => new {owner.Name}(commands, id)");
        PopIndent();
        WriteLine("};");
    }

    private void GenerateDisposal(IReadOnlyList<WebClass> parts)
    {
        var frees = parts.SelectMany(part => part.Methods.Cast<WebMethod>())
            .FirstOrDefault(method => FreesMemory.Contains(method.CommandName));
        if (frees != null)
        {
            NewLine();
            WriteLine($"private protected override void FreeMemory() => {frees.Name}();");
        }

        var objects = parts.SelectMany(part => part.ObjectProperties)
            .Where(property => property.Type.GetKind() == WebTypeKind.Object).ToList();
        var lists = ListsOf(parts).ToList();
        if (objects.Count + lists.Count == 0) return;

        NewLine();
        WriteLine("private protected override void DisposeProperties()");
        WriteOpenBraceAndIndent();
        foreach (var property in objects) WriteLine($"_{property.OriginalName}?.Dispose();");
        foreach (var list in lists) WriteLine($"foreach (var item in _{list.OriginalName} ?? []) item.Dispose();");
        UnindentAndWriteCloseBrace();
    }

    private void GenerateMembers(WebClass part)
    {
        foreach (var property in part.PlainProperties) GeneratePlainProperty(property);
        foreach (var property in part.ObjectProperties) GenerateObjectProperty(property);
        foreach (var method in part.Methods.Cast<WebMethod>()) GenerateCall(method);
    }

    private void GeneratePlainProperty(Property property)
    {
        var original = property.OriginalName;
        var type = property.Type;
        var printed = Print(type);
        NewLine();
        if (type.GetKind() == WebTypeKind.List)
        {
            WriteLine($"public {PrintRead(type)} {property.Name} => _{original} ??= " +
                      $"Commands.ReadObjects(this, \"{original}\", {MakerOf(type.GetElement())});");
            return;
        }

        if (type.GetKind() == WebTypeKind.Enum && type is NullableType)
        {
            WriteLine($"public {printed} {property.Name} => " +
                      $"Commands.ReadEnum(this, \"{original}\", \"{type.Unwrap().Declaration.OriginalName}\") " +
                      $"is >= 0 and var value ? ({Print(type.Unwrap())})value : null;");
            return;
        }

        var read = type.GetKind() switch
        {
            WebTypeKind.Boolean => $"Commands.ReadBoolean(this, \"{original}\")",
            WebTypeKind.Text => $"Commands.ReadText(this, \"{original}\")",
            WebTypeKind.Enum =>
                $"({printed})Commands.ReadEnum(this, \"{original}\", \"{type.Declaration.OriginalName}\")",
            _ => $"({printed})Commands.ReadNumber(this, \"{original}\")"
        };
        if (property.Setter is not WebMethod setter)
        {
            WriteLine($"public {printed} {property.Name} => {read};");
            return;
        }

        WriteLine($"public {printed} {property.Name}");
        WriteOpenBraceAndIndent();
        WriteLine($"get => {read};");
        WriteLine("set");
        WriteOpenBraceAndIndent();
        WriteLine($"Commands.Begin(GpuCommand.{setter.CommandName}, this);");
        WriteValue(Commands, "value", type, true);
        WriteLine("Commands.End();");
        UnindentAndWriteCloseBrace();
        UnindentAndWriteCloseBrace();
    }

    private void GenerateObjectProperty(Property property)
    {
        var field = "_" + property.OriginalName;
        var getter = (WebMethod)property.Getter;
        var isPromise = property.Type.GetKind() == WebTypeKind.Promise;
        NewLine();
        WriteLine($"public {Print(property.Type)} {property.Name}");
        WriteOpenBraceAndIndent();
        WriteLine("get");
        WriteOpenBraceAndIndent();
        WriteLine($"if ({field}{(isPromise ? " != null" : " is { IsDisposed: false }")}) return {field};");
        NewLine();
        if (isPromise) WriteLine("Commands.Flush();");
        WriteLine($"Commands.Begin(GpuCommand.{getter.CommandName}, this);");
        if (isPromise)
        {
            WriteLine($"return {field} = {AnswerOf(property.Type)};");
        }
        else
        {
            WriteLine($"{field} = new {Print(property.Type)}(Commands);");
            WriteLine($"Commands.Write({field});");
            WriteLine("Commands.End();");
            WriteLine($"return {field};");
        }

        UnindentAndWriteCloseBrace();
        UnindentAndWriteCloseBrace();
    }

    private string AnswerOf(BindingType promise) => promise.GetElement().GetKind() == WebTypeKind.Nothing
        ? "Commands.CallAsync()"
        : $"Commands.CallAsync({MakerOf(promise.GetElement())})";

    private string MakerOf(BindingType type) =>
        type.Unwrap().Declaration is { } declaration && DerivedFrom(declaration).Count > 0
            ? $"{Print(type)}.From"
            : $"static (commands, id) => new {Print(type)}(commands, id)";
}
