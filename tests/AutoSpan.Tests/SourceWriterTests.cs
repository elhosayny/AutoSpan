using AutoSpan;
using Xunit;

public sealed class SourceWriterTests
{
    [Fact]
    public void WritesIndentedLinesBlankLinesAndUnindentedDirectives()
    {
        var writer = new SourceWriter();
        writer.WriteHeader();
        writer.WriteLine("namespace Example");
        writer.WriteLine("{");
        writer.Indent();
        writer.WriteLine("class Service");
        writer.WriteLine();
        writer.WriteDirective("#error example");
        writer.Unindent();
        writer.WriteLine("}");

        Assert.Equal(AttributeSources.Header + string.Join(Environment.NewLine,
            "namespace Example", "{", "    class Service", "", "#error example", "}", ""), writer.ToString());
    }

    [Fact]
    public void RejectsUnbalancedUnindent()
    {
        var writer = new SourceWriter();
        Assert.Throws<InvalidOperationException>(() => writer.Unindent());
    }
}
