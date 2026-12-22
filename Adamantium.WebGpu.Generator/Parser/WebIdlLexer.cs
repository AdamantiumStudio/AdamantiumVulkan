using Adamantium.WebGpu.Generator.Parser.Schema;

namespace Adamantium.WebGpu.Generator.Parser;

/// <summary>Cuts WebIDL text into names, numbers, quoted texts and marks, without comments.</summary>
public static class WebIdlLexer
{
    /// <summary>The tokens of <paramref name="text"/>, an <see cref="IdlTokenKind.End"/> last.</summary>
    public static List<IdlToken> Read(string text)
    {
        var tokens = new List<IdlToken>();
        var line = 1;
        var at = 0;
        while (at < text.Length)
        {
            var symbol = text[at];
            if (symbol == '\n')
            {
                line++;
                at++;
            }
            else if (char.IsWhiteSpace(symbol))
            {
                at++;
            }
            else if (symbol == '/' && at + 1 < text.Length && text[at + 1] == '/')
            {
                while (at < text.Length && text[at] != '\n') at++;
            }
            else if (symbol == '"')
            {
                var end = text.IndexOf('"', at + 1);
                if (end < 0) throw new FormatException($"Line {line}: the text is not closed.");
                tokens.Add(new IdlToken(IdlTokenKind.Text, text[(at + 1)..end], line));
                at = end + 1;
            }
            else if (char.IsLetter(symbol) || symbol == '_')
            {
                var start = at;
                while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] == '_')) at++;
                tokens.Add(new IdlToken(IdlTokenKind.Name, text[start..at], line));
            }
            else if (char.IsDigit(symbol) || symbol == '-')
            {
                var start = at++;
                while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] == '.')) at++;
                tokens.Add(new IdlToken(IdlTokenKind.Number, text[start..at], line));
            }
            else
            {
                tokens.Add(new IdlToken(IdlTokenKind.Mark, symbol.ToString(), line));
                at++;
            }
        }

        tokens.Add(new IdlToken(IdlTokenKind.End, "", line));
        return tokens;
    }
}
