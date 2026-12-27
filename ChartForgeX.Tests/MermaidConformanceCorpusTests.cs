using System.Globalization;
using System.Text.RegularExpressions;
using ChartForgeX.Markup.Mermaid;
using ChartForgeX.Mermaid;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Holds native rendering, the reference corpus and the public support matrix to the same fixture list.</summary>
public sealed class MermaidConformanceCorpusTests {
    private static readonly string Corpus = Path.Combine(TestRepository.Root, "tests", "mermaid-conformance");

    public static IEnumerable<object[]> Accepted() => Names("fixtures");
    public static IEnumerable<object[]> Malformed() => Names("invalid");

    [Theory]
    [MemberData(nameof(Accepted))]
    public void ReferenceAcceptedSourcesRender(string fixture) {
        var rendered = MermaidRenderer.Render(Read("fixtures", fixture), Options(fixture));

        Assert.DoesNotContain(rendered.Diagnostics, diagnostic => diagnostic.Severity == MermaidDiagnosticSeverity.Error);
        Assert.NotNull(rendered.Artifact);
        Assert.Contains("<svg", rendered.Artifact!.ToSvg(), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Malformed))]
    public void ReferenceRejectedSourcesReportLocatedErrorsWithoutAnArtifact(string fixture) {
        var source = Read("invalid", fixture);
        var rendered = MermaidRenderer.Render(source);

        Assert.True(rendered.HasErrors);
        Assert.Null(rendered.Artifact);
        var lines = source.Split('\n').Length;
        Assert.All(rendered.Diagnostics.Where(diagnostic => diagnostic.Severity == MermaidDiagnosticSeverity.Error),
            error => { Assert.InRange(error.Span.Line, 1, lines + 1); Assert.True(error.Span.Column >= 1); });
        Assert.Empty(new MermaidVisualMarkupParser().Parse("```mermaid\n" + source + "\n```").Artifacts);
    }

    [Theory]
    [InlineData("fixtures", 1)]
    [InlineData("invalid", 2)]
    public void SupportMatrixListsEveryFixtureOnceUnderItsFamily(string folder, int column) {
        var matrix = File.ReadAllText(Path.Combine(TestRepository.Root, "docs", "mermaid-support-matrix.md"));
        var section = Regex.Match(matrix, "## Fixtures by family\r?\n(?<body>.*?)(\r?\n## |$)", RegexOptions.Singleline).Groups["body"].Value;
        var listed = section.Split('\n').Where(line => line.StartsWith("| ", StringComparison.Ordinal)).Select(line => line.Trim().Trim('|').Split('|'))
            .SelectMany(cells => Regex.Matches(cells[column], "`(?<name>[a-z0-9-]+)`").Cast<Match>().Select(match => match.Groups["name"].Value + ".mmd"));

        Assert.Equal(Names(folder).Select(row => (string)row[0]).OrderBy(name => name, StringComparer.Ordinal), listed.OrderBy(name => name, StringComparer.Ordinal));
    }

    internal static MermaidRenderOptions Options(string fixture) => new() {
        // This source omits the year, so the caller supplies the day it is read against.
        ParseOptions = new MermaidParseOptions { GanttDateAnchor = fixture == "gantt-date-anchor.mmd" ? DateTime.Parse("2028-02-20", CultureInfo.InvariantCulture) : null }
    };

    internal static string Read(string folder, string fixture) => File.ReadAllText(Path.Combine(Corpus, folder, fixture));

    private static IEnumerable<object[]> Names(string folder) => Directory.EnumerateFiles(Path.Combine(Corpus, folder), "*.mmd")
        .Select(path => Path.GetFileName(path)!).OrderBy(name => name, StringComparer.Ordinal).Select(name => new object[] { name });
}
