using System.Linq;
using ChartForgeX.Mermaid;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Line breaks carry no meaning inside the braces of an ER entity.</summary>
public sealed class MermaidEntityBlockTests {
    private const string Expected = "A:int id [PK] ()|string name [] (Full name)";

    [Theory]
    [InlineData("A {\nint id PK\nstring name \"Full name\"\n}")]
    [InlineData("A { int id PK\nstring name \"Full name\"\n}")]
    [InlineData("A {\nint id PK\nstring name \"Full name\" }")]
    [InlineData("A { int id PK string name \"Full name\" }")]
    [InlineData("A{int id PK string name \"Full name\"}")]
    public void AttributesReadTheSameOnAnyLine(string source) => Assert.Equal(Expected, Describe(Parse(source)));

    [Fact]
    public void StatementsMayFollowAClosingBrace() {
        var document = Parse("A { int id } B {} A }o--o{ B : has\n\"C { D\" { int id \"ends }\" }");
        Assert.Equal(new[] { "A", "B", "C { D" }, document.Entities.Select(entity => entity.Id));
        Assert.Empty(document.Entities[1].Attributes);
        Assert.Equal("ends }", Assert.Single(document.Entities[2].Attributes).Comment);
        Assert.Equal("}o--o{", Assert.Single(document.Relationships).Connector);
    }

    [Fact]
    public void KeyListsStayWithTheirAttribute() {
        var attributes = Parse("A { int a PK, FK int b PK,FK }").Entities.Single().Attributes;
        Assert.Equal(new[] { "PK, FK", "PK,FK" }, attributes.Select(attribute => attribute.Key));
    }

    [Fact]
    public void EachAttributeReportsItsOwnPlace() {
        var attributes = Parse("  A { int id PK string name }").Entities.Single().Attributes;
        Assert.Equal(new[] { (2, 7, 9), (2, 17, 11) }, attributes.Select(attribute => (attribute.Span.Line, attribute.Span.Column, attribute.Span.Length)));
    }

    [Fact]
    public void ATableWithoutItsClosingBraceIsAnError() =>
        Assert.Contains(new MermaidParser().Parse("erDiagram\nA { int id").Diagnostics, item => item.Severity == MermaidDiagnosticSeverity.Error && item.Message.Contains("close with '}'"));

    private static MermaidEntityRelationshipDocument Parse(string body) {
        var result = new MermaidParser().Parse("erDiagram\n" + body); Assert.Empty(result.Diagnostics);
        return Assert.IsType<MermaidEntityRelationshipDocument>(result.Document);
    }

    private static string Describe(MermaidEntityRelationshipDocument document) => string.Join(";", document.Entities.Select(entity => entity.Id + ":"
        + string.Join("|", entity.Attributes.Select(item => $"{item.Type} {item.Name} [{item.Key}] ({item.Comment})"))));
}
