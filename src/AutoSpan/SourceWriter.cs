using System;
using System.Text;

namespace AutoSpan;

internal sealed class SourceWriter
{
    private readonly StringBuilder _source = new StringBuilder();
    private int _indentation;

    /// <summary>Increases indentation for subsequent source lines.</summary>
    public void Indent() => _indentation++;

    /// <summary>Decreases indentation, rejecting a level below zero.</summary>
    public void Unindent()
    {
        if (_indentation == 0)
        {
            throw new InvalidOperationException("Cannot unindent beyond the start of the source.");
        }

        _indentation--;
    }

    /// <summary>Appends an indented source line.</summary>
    /// <param name="line">The source line to append.</param>
    public void WriteLine(string line = "")
    {
        if (line.Length != 0)
        {
            _source.Append(' ', _indentation * 4).Append(line);
        }

        _source.AppendLine();
    }

    /// <summary>Appends the generated-file and nullable context header.</summary>
    public void WriteHeader() => _source.Append(AttributeSources.Header);

    /// <summary>Appends a preprocessor directive without indentation.</summary>
    /// <param name="directive">The preprocessor directive to append.</param>
    public void WriteDirective(string directive) => _source.AppendLine(directive);

    /// <inheritdoc/>
    public override string ToString() => _source.ToString();
}
