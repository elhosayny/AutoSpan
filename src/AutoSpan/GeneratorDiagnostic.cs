using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace AutoSpan;

/// <summary>Stores a diagnostic and its source coordinates without retaining compiler objects.</summary>
internal readonly struct GeneratorDiagnostic
{
    public const string DuplicateSpanTagId = "AS0007";

    private readonly string? _path;
    private readonly TextSpan _span;
    private readonly LinePositionSpan _lines;

    public GeneratorDiagnostic(string id, string name, string remedy, Location? location)
    {
        Id = id;
        Name = name;
        Remedy = remedy;
        if (location?.IsInSource == true)
        {
            var lineSpan = location.GetLineSpan();
            _path = lineSpan.Path;
            _span = location.SourceSpan;
            _lines = lineSpan.Span;
        }
        else
        {
            _path = null;
            _span = default;
            _lines = default;
        }
    }

    public string Id { get; }
    public bool BlocksGeneration => Id != DuplicateSpanTagId;
    public string Name { get; }
    public string Remedy { get; }

    /// <summary>Uses the current compilation's source tree when the stored coordinates identify it.</summary>
    public Location GetLocation(Compilation compilation)
    {
        if (_path == null)
        {
            return Location.None;
        }

        SyntaxTree? match = null;
        foreach (var tree in compilation.SyntaxTrees)
        {
            if (tree.FilePath != _path || _span.End > tree.Length || !tree.GetLineSpan(_span).Span.Equals(_lines))
            {
                continue;
            }

            if (match != null)
            {
                return Location.Create(_path, _span, _lines);
            }

            match = tree;
        }

        return match != null ? Location.Create(match, _span) : Location.Create(_path, _span, _lines);
    }
}
