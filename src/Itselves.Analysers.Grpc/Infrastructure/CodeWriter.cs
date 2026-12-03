using System.Text;

namespace Itselves.Analysers.Grpc.Infrastructure;

/// <summary>
/// Minimal indentation-aware string builder for generated sources.
/// </summary>
internal sealed class CodeWriter
{
    private const string IndentUnit = "    ";

    private readonly StringBuilder _builder = new();
    private int _indent;

    public CodeWriter Line(string text = "")
    {
        if (text.Length > 0)
        {
            for (var i = 0; i < _indent; i++)
                _builder.Append(IndentUnit);
            _builder.Append(text);
        }

        _builder.Append('\n');
        return this;
    }

    public CodeWriter OpenBlock()
    {
        Line("{");
        return Indent();
    }

    public CodeWriter CloseBlock()
    {
        Unindent();
        return Line("}");
    }

    public CodeWriter Indent()
    {
        _indent++;
        return this;
    }

    public CodeWriter Unindent()
    {
        _indent--;
        return this;
    }

    public override string ToString() => _builder.ToString();
}
