using System.Linq;
using ChartForgeX.Mermaid;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Line breaks separate nothing inside an entity's braces.</summary>
public sealed class MermaidEntityAttributeLineTests {
    [Fact]
    public void AnAttributeContinuesOnTheNextLine() {
        var document = Parse("erDiagram\nA { int id\n  PK, FK\n  \"the key\"\n  string\n  name }\nA ||--o{ B : has");
        var attributes = document.Entities.Single(item => item.Id == "A").Attributes;
        Assert.Equal(new[] { "int id PK, FK the key", "string name  " }, attributes.Select(item => item.Type + " " + item.Name + " " + item.Key + " " + item.Comment));
        Assert.Equal((2, 5, 6), (attributes[0].Span.Line, attributes[0].Span.Column, attributes[0].Span.Length));
        Assert.Equal((5, 3), (attributes[1].Span.Line, attributes[1].Span.Column));
        Assert.Single(document.Relationships);
    }

    [Fact]
    public void ACommentEndsAtTheNextQuoteWhateverComesBeforeIt() {
        var document = Parse("erDiagram\nA { string path \"C:\\\" int id }\nB { int id }");
        Assert.Equal(new[] { "C:\\", null }, document.Entities.Single(item => item.Id == "A").Attributes.Select(item => item.Comment));
        Assert.Single(document.Entities.Single(item => item.Id == "B").Attributes);
    }

    [Fact]
    public void AnEscapedQuoteIsReportedLikeInMermaid() =>
        Assert.True(MermaidRenderer.Render("erDiagram\nA { int id \"a \\\"b c\\\" d\" }").HasErrors);

    private static MermaidEntityRelationshipDocument Parse(string source) {
        var result = new MermaidParser().Parse(source); Assert.Empty(result.Diagnostics);
        return Assert.IsType<MermaidEntityRelationshipDocument>(result.Document);
    }
}
