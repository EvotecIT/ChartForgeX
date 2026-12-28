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

    [Fact]
    public void ACommentRunsOnToItsClosingQuote() {
        var document = Parse("erDiagram\nUSER {\n  int id PK \"path C:\\\"\n  string\n  email UK \"Sign-in\n\n  %% left out\n  } %% kept\n  name\" string name }\nUSER ||--o{ ORDER : places\nORDER { int id }");
        var attributes = document.Entities.Single(item => item.Id == "USER").Attributes;
        Assert.Equal(new[] { "int id PK path C:\\", "string email UK Sign-in\n} %% kept\nname", "string name  " }, attributes.Select(item => item.Type + " " + item.Name + " " + item.Key + " " + item.Comment));
        Assert.Single(document.Relationships);
        Assert.Equal(new[] { "USER", "ORDER" }, document.Entities.Select(item => item.Id));
    }

    [Theory]
    [InlineData("USER {\n  string email \"Sign-in\n  string name\n}")]
    [InlineData("USER {\n  string email \"Sign-in\n  string name \"Shown\"\n}")]
    [InlineData("USER { string email \"Sign-in }")]
    [InlineData("USER {\n  string email \"\n}")]
    public void AnOpenCommentIsOneErrorAndKeepsTheRest(string table) {
        var result = new MermaidParser().Parse("erDiagram\n" + table + "\nUSER ||--o{ ORDER : places\nORDER { int id }");
        var error = Assert.Single(result.Diagnostics);
        Assert.Equal(MermaidDiagnosticSeverity.Error, error.Severity);
        Assert.Contains("closing quote", error.Message);
        Assert.Equal(table.StartsWith("USER {\n", System.StringComparison.Ordinal) ? 3 : 2, error.Span.Line);
        var document = Assert.IsType<MermaidEntityRelationshipDocument>(result.Document);
        Assert.Single(document.Relationships);
        Assert.Equal("id", Assert.Single(document.Entities.Single(item => item.Id == "ORDER").Attributes).Name);
    }

    [Theory]
    [InlineData("A { int id \"one\" \"two\" }")]
    [InlineData("A { \"only\" int id }")]
    [InlineData("A {\n  int id\n  lone\n}")]
    [InlineData("A { int id\nB { int id }")]
    public void ATableMermaidRejectsIsAnError(string table) =>
        Assert.Single(new MermaidParser().Parse("erDiagram\n" + table).Diagnostics, item => item.Severity == MermaidDiagnosticSeverity.Error);

    [Fact]
    public void NamesInBackticksAndGenericTypesKeepTheirSpaces() {
        var document = Parse("erDiagram\nA { int `row id` PK Map~string, int~ items \"a~b\" }");
        Assert.Equal(new[] { "int|row id|PK|", "Map~string, int~|items||a~b" }, document.Entities[0].Attributes.Select(item => item.Type + "|" + item.Name + "|" + item.Key + "|" + item.Comment));
    }

    private static MermaidEntityRelationshipDocument Parse(string source) {
        var result = new MermaidParser().Parse(source); Assert.Empty(result.Diagnostics);
        return Assert.IsType<MermaidEntityRelationshipDocument>(result.Document);
    }
}
