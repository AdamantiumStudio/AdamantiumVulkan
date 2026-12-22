using Adamantium.WebGpu.Generator.Parser.Schema;

namespace Adamantium.WebGpu.Generator.Parser;

/// <summary>Reads the part of WebIDL that WebGPU is described in.</summary>
public sealed class WebIdlReader
{
    private readonly IdlDocument _document;
    private readonly List<IdlToken> _tokens;
    private int _at;

    private WebIdlReader(IdlDocument document, string text)
    {
        _document = document;
        _tokens = WebIdlLexer.Read(text);
    }

    private IdlToken Current => _tokens[_at];

    /// <summary>Adds what <paramref name="text"/> defines to <paramref name="document"/>.</summary>
    public static void Read(string text, IdlDocument document) => new WebIdlReader(document, text).ReadDefinitions();

    private void ReadDefinitions()
    {
        while (Current.Kind != IdlTokenKind.End)
        {
            SkipExtendedAttributes();
            var word = TakeName();
            switch (word)
            {
                case "enum":
                    ReadEnum();
                    break;
                case "dictionary":
                    ReadDictionary();
                    break;
                case "namespace":
                    ReadConstants();
                    break;
                case "typedef":
                    var type = ReadType();
                    _document.Typedefs.Add(TakeName(), type);
                    break;
                case "partial":
                    Take("interface");
                    ReadInterface();
                    break;
                case "interface":
                    ReadInterface();
                    break;
                default:
                    ReadIncludes(word);
                    break;
            }

            Take(";");
        }
    }

    private void ReadEnum()
    {
        var name = TakeName();
        var values = new List<string>();
        Take("{");
        while (!TryTake("}"))
        {
            values.Add(TakeKind(IdlTokenKind.Text));
            TryTake(",");
        }

        _document.Enums.Add(name, new IdlEnum(name, values));
    }

    private void ReadConstants()
    {
        var name = TakeName();
        var values = new List<(string, string)>();
        Take("{");
        while (!TryTake("}"))
        {
            Take("const");
            ReadType();
            var constant = TakeName();
            Take("=");
            values.Add((constant, TakeKind(IdlTokenKind.Number)));
            Take(";");
        }

        _document.Constants.Add(name, new IdlConstants(name, values));
    }

    private void ReadDictionary()
    {
        var name = TakeName();
        var baseName = TryTake(":") ? TakeName() : null;
        var members = new List<IdlMember>();
        Take("{");
        while (!TryTake("}"))
        {
            SkipExtendedAttributes();
            var required = TryTake("required");
            var type = ReadType();
            members.Add(new IdlMember(TakeName(), type, required, ReadDefault()));
            Take(";");
        }

        _document.Dictionaries.Add(name, new IdlDictionary(name, baseName, members));
    }

    private void ReadIncludes(string name)
    {
        Take("includes");
        var mixin = TakeName();
        if (_document.Interfaces.TryGetValue(name, out var target)) target.Mixins.Add(mixin);
    }

    private void ReadInterface()
    {
        var isMixin = TryTake("mixin");
        var name = TakeName();
        if (!_document.Interfaces.TryGetValue(name, out var result))
        {
            result = new IdlInterface(name, isMixin);
            _document.Interfaces.Add(name, result);
        }

        if (TryTake(":")) result.Base = TakeName();
        Take("{");
        while (!TryTake("}"))
        {
            SkipExtendedAttributes();
            if (TryTake("constructor"))
            {
                ReadParameters();
            }
            else
            {
                ReadInterfaceMember(result);
            }

            Take(";");
        }
    }

    private void ReadInterfaceMember(IdlInterface target)
    {
        var isReadOnly = TryTake("readonly");
        if (TryTake("attribute"))
        {
            var type = ReadType();
            target.Attributes.Add(new IdlAttribute(TakeName(), type, isReadOnly));
        }
        else if (Current.Value == "setlike")
        {
            ReadType();
            target.IsSetOfNames = true;
        }
        else
        {
            var returns = ReadType();
            var name = TakeName();
            target.Methods.Add(new IdlMethod(name, returns, ReadParameters()));
        }
    }

    private List<IdlMember> ReadParameters()
    {
        var parameters = new List<IdlMember>();
        Take("(");
        while (!TryTake(")"))
        {
            SkipExtendedAttributes();
            var optional = TryTake("optional");
            var type = ReadType();
            parameters.Add(new IdlMember(TakeName(), type, !optional, ReadDefault()));
            TryTake(",");
        }

        return parameters;
    }

    private string ReadDefault()
    {
        if (!TryTake("=")) return null;

        if (TryTake("{"))
        {
            Take("}");
            return "{}";
        }

        if (TryTake("["))
        {
            Take("]");
            return "[]";
        }

        // A text stays in quotes, so "2d" is told from 2.
        var token = _tokens[_at++];
        return token.Kind == IdlTokenKind.Text ? $"\"{token.Value}\"" : token.Value;
    }

    private IdlType ReadType()
    {
        // Generics and unions stand open here until the types inside them are read.
        var open = new Stack<(string Name, List<IdlType> Arguments)>();
        while (true)
        {
            SkipExtendedAttributes();
            if (TryTake("("))
            {
                open.Push((IdlType.Union, []));
                continue;
            }

            var name = ReadTypeName();
            if (TryTake("<"))
            {
                open.Push((name, []));
                continue;
            }

            var type = new IdlType(name, [], TryTake("?"));
            var isComplete = true;
            while (open.TryPeek(out var outer))
            {
                outer.Arguments.Add(type);
                if (TryTake(",") || TryTake(IdlType.Union))
                {
                    isComplete = false;
                    break;
                }

                Take(outer.Name == IdlType.Union ? ")" : ">");
                open.Pop();
                type = new IdlType(outer.Name, outer.Arguments, TryTake("?"));
            }

            if (isComplete) return type;
        }
    }

    private string ReadTypeName()
    {
        var name = TakeName();
        if (name == "unsigned") name += " " + TakeName();
        if (name is "long" or "unsigned long" && TryTake("long")) name += " long";
        return name;
    }

    private void SkipExtendedAttributes()
    {
        if (!TryTake("[")) return;

        while (!TryTake("]")) _at++;
    }

    private string TakeName() => TakeKind(IdlTokenKind.Name);

    private string TakeKind(IdlTokenKind kind)
    {
        var token = _tokens[_at];
        if (token.Kind != kind) throw Unexpected(kind.ToString());

        _at++;
        return token.Value;
    }

    private void Take(string value)
    {
        if (!TryTake(value)) throw Unexpected(value);
    }

    private bool TryTake(string value)
    {
        if (Current.Kind is IdlTokenKind.Text or IdlTokenKind.End || Current.Value != value) return false;

        _at++;
        return true;
    }

    private FormatException Unexpected(string expected) =>
        new($"Line {Current.Line}: '{Current.Value}' where '{expected}' was expected.");
}
