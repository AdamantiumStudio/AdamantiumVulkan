using System.Text;

namespace Adamantium.WebGpu.Generator.Generation;

/// <summary>Lines of code with their indents.</summary>
public sealed class CodeText
{
    private readonly StringBuilder _text = new();
    private int _indent;

    /// <summary>Adds a line; an empty one without an indent.</summary>
    public void Line(string line = "")
    {
        if (line.Length > 0) _text.Append(' ', _indent * 4).Append(line);
        _text.Append('\n');
    }

    /// <summary>Opens a brace on a line of its own.</summary>
    public void Open()
    {
        Line("{");
        _indent++;
    }

    /// <summary>Closes a brace, with <paramref name="after"/> behind it.</summary>
    public void Close(string after = "")
    {
        _indent--;
        Line("}" + after);
    }

    public override string ToString() => _text.ToString();
}
