namespace Adamantium.WebGpu.Generator.Generation;

/// <summary>Writes the page's half: a reader for each type and a function for each command, after page.js.</summary>
public sealed class ScriptWriter(WebApi api)
{
    /// <summary>The whole script, <paramref name="page"/> first.</summary>
    public string Write(string page)
    {
        var code = new CodeText();
        code.Line("// Written by Adamantium.WebGpu.Generator from page.js and webgpu.idl.");
        code.Line(page.ReplaceLineEndings("\n").TrimEnd('\n'));
        code.Line();
        code.Line("const names = {");
        foreach (var item in api.Enums)
        {
            code.Line($"    {item.Name}: [{string.Join(", ", item.Values.Select(value => $"'{value}'"))}],");
        }

        code.Line("};");
        code.Line();
        foreach (var item in api.Enums)
        {
            code.Line($"const {Reader(item.Name)} = () => names.{item.Name}[int()];");
        }

        foreach (var (type, members) in api.Structures) WriteReader(code, type.Name, members);
        foreach (var (dictionary, _) in api.Dictionaries)
        {
            WriteReader(code, dictionary.Name, AllMembers(dictionary.Name));
        }

        foreach (var union in api.Types.Unions.Values)
        {
            var readers = union.Alternatives.Select(part => ReaderOf(part));
            code.Line($"const {Reader(union.Name)} = oneOf([{string.Join(", ", readers)}]);");
        }

        code.Line();
        code.Line("const commands = [");
        code.Line("    undefined,");
        code.Line("    release,");
        foreach (var command in api.Commands) code.Line("    " + Function(command) + ",");
        code.Line("];");
        return code.ToString();
    }

    private static string Reader(string name) => "read" + Names.Member(Names.WithoutPrefix(name));

    private IEnumerable<WebMember> AllMembers(string name)
    {
        var chain = new Stack<IReadOnlyList<WebMember>>();
        while (name != null)
        {
            var (dictionary, members) = api.Dictionaries.First(item => item.Dictionary.Name == name);
            chain.Push(members);
            name = dictionary.Base;
        }

        return chain.SelectMany(members => members);
    }

    private static void WriteReader(CodeText code, string name, IEnumerable<WebMember> members)
    {
        var fields = members.Select(member => $"{member.Name}: {Read(member.Type, member.MayBeAbsent)}");
        code.Line($"const {Reader(name)} = () => ({{ {string.Join(", ", fields)} }});");
    }

    private static string Read(WebType type, bool mayBeAbsent) => mayBeAbsent
        ? $"optional({ReaderOf(type)})"
        : type.Kind switch
        {
            WebTypeKind.List when type.Element.IsNullable && type.Element.Kind != WebTypeKind.Object =>
                $"listOfOptional({ReaderOf(type.Element)})",
            WebTypeKind.List => $"list({ReaderOf(type.Element)})",
            WebTypeKind.Map => $"map({ReaderOf(type.Element)})",
            _ => ReaderOf(type) + "()"
        };

    private static string ReaderOf(WebType type) => type.Kind switch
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
        _ => Reader(type.Name)
    };

    private static string Function(WebCommand command)
    {
        var name = Names.Local(command.FullName);
        if (command.Kind == WebCommandKind.Set)
        {
            var value = Read(command.Parameters[0].Type, false);
            return $"function {name}() {{ object().{command.ScriptName} = {value}; }}";
        }

        var isObject = command.Returns.Kind == WebTypeKind.Object;
        var target = isObject ? "const self = object(), id = int(); " : "";
        var self = isObject ? "self" : "object()";
        if (command.Kind == WebCommandKind.Get)
        {
            return isObject
                ? $"function {name}() {{ {target}objects[id] = self.{command.ScriptName}; }}"
                : $"function {name}() {{ return object().{command.ScriptName}; }}";
        }

        var words = command.Parameters.FirstOrDefault(parameter => parameter.Type.Kind == WebTypeKind.Words);
        var arguments = command.Parameters.Select(parameter =>
            parameter == words ? "u32, words(), count" : Read(parameter.Type, parameter.MayBeAbsent));
        // Mapping a buffer goes through page.js, which has to know what is mapped.
        var call = command.FullName == "BufferMapAsync"
            ? $"mapBuffer({string.Join(", ", arguments.Prepend(self))})"
            : $"{self}.{command.ScriptName}({string.Join(", ", arguments)})";
        return command.Returns.Kind switch
        {
            WebTypeKind.Object => $"function {name}() {{ {target}objects[id] = {call}; }}",
            WebTypeKind.Promise => $"function {name}() {{ return {call}; }}",
            _ => $"function {name}() {{ {call}; }}"
        };
    }
}
