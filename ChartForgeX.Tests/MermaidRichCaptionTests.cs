using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Mermaid;
using ChartForgeX.Topology;
using ChartForgeX.Typography;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.VisualBlocks;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Each family reads the emphasis and line breaks that Mermaid 12.4.1 draws for it, and leaves the rest literal.</summary>
public sealed class MermaidRichCaptionTests {
    [Fact]
    public void KanbanReadsMarkdownAndTagsInColumnsAndTasks() {
        var chart = Topology("kanban\n  todo[**To** do]\n    a[**Bold** and *it*]\n    b[<b>Html</b><br/>second]");
        Assert.Equal("[To] do", Marked(chart.Groups[0].LabelContent!));
        Assert.Equal("[Bold] and /it/", Marked(chart.Nodes[0].LabelContent!));
        Assert.Equal("[Html]\nsecond", Marked(chart.Nodes[1].LabelContent!));
        Assert.Equal("Bold and it", chart.Nodes[0].Label);
    }

    [Fact]
    public void ArchitectureReadsMarkdownAndBreaksButKeepsTagsLiteral() {
        var chart = Topology("architecture-beta\ngroup api(cloud)[\"**Group**<br/>one\"]\nservice db(database)[\"a_b_c __d__\"] in api\nservice s(server)[\"<b>x</b>\"] in api\ndb:L -[\"**e** x\"]- R:s");
        Assert.Equal("[Group]\none", Marked(chart.Groups[0].LabelContent!));
        Assert.Equal("a_b_c [d]", Marked(chart.Nodes[0].LabelContent!));
        Assert.Equal("<b>x</b>", Marked(chart.Nodes[1].LabelContent!));
        Assert.Equal("[e] x", Marked(Assert.Single(chart.Edges).LabelContent!));
    }

    [Theory]
    [InlineData("--", "-[text]-")]
    [InlineData("-->", "-[text]->")]
    [InlineData("<--", "<-['text']-")]
    [InlineData("<-->", "<-[\"text\"]->")]
    public void ArchitectureEdgeCaptionsKeepTheConnector(string plain, string captioned) {
        const string services = "architecture-beta\nservice a(server)[A]\nservice b(server)[B]\n";
        var expected = Assert.Single(Topology(services + "a:R " + plain + " L:b").Edges); var edge = Assert.Single(Topology(services + "a:R " + captioned + " L:b").Edges);
        Assert.Equal((expected.SourceNodeId, expected.TargetNodeId, expected.Direction), (edge.SourceNodeId, edge.TargetNodeId, edge.Direction));
        Assert.Null(expected.Label); Assert.Equal("text", edge.Label);
    }

    [Fact]
    public void AgentflowReadsTagsAndWrappedMarkdown() {
        var chart = Topology("agentflow-beta LR\nflow f[\"<b>Flow</b> one\"]\na[\"**plain** <i>x</i>\"]\nb[\"`**Wrapped** md`\"]\na -->|\"<b>Edge</b> x\"| b\nend");
        Assert.Equal("[Flow] one", Marked(chart.Groups[0].LabelContent!));
        Assert.Equal("**plain** /x/", Marked(chart.Nodes[0].LabelContent!));
        Assert.Equal("[Wrapped] md", Marked(chart.Nodes[1].LabelContent!));
        Assert.Equal("[Edge] x", Marked(chart.Edges[0].LabelContent!));
    }

    [Fact]
    public void LaneHeadingsReadMarkdownThatSubgraphHeadingsKeepLiteral() {
        const string body = " LR\nsubgraph one[\"**Lane** x\"]\na\nend";
        Assert.Equal("[Lane] x", Marked(Topology("swimlane-beta" + body).Groups[0].LabelContent!));
        Assert.Equal("**Lane** x", Marked(Topology("flowchart" + body).Groups[0].LabelContent!));
    }

    [Fact]
    public void UseCaseCaptionsShowTagsAsTypedAndReadWrappedMarkdown() {
        const string source = "usecase-beta\nactor A\nsystemBoundary \"**Shop** x\"\nB(\"`**Pay** now`\")\nC(\"Two<br/>lines\")\nD(\"<b>Tag</b>\")\nend\nA --> B";
        var result = MermaidRenderer.Render(source);
        Assert.Equal((MermaidDiagnosticCodes.UnsupportedStatement, 6), (Assert.Single(result.Diagnostics).Code, result.Diagnostics[0].Span.Line));
        var chart = Assert.IsType<TopologyChart>(result.Artifact!.Model);
        string Node(string id) => Marked(chart.Nodes.Single(node => node.Id == id).LabelContent!);
        Assert.Equal(("[Pay] now", "Two\nlines", "<b>Tag</b>"), (Node("B"), Node("C"), Node("D")));
        Assert.Equal("[Shop] x", Marked(Assert.Single(chart.Groups).LabelContent!));
    }

    [Fact]
    public void BlockCaptionsDrawEmphasisAndEveryLine() {
        var artifact = Render("block-beta\ncolumns 2\na[\"<b>Html</b><br/>second\"] b[\"**literal**\"]\na -- \"<i>e</i><br/>f\" --> b");
        var block = Assert.IsType<BlockLayoutBlock>(artifact.Model);
        Assert.Equal("[Html]\nsecond", Marked(block.Items[0].LabelContent!)); Assert.Null(block.Items[1].LabelContent);
        var xml = XDocument.Parse(artifact.ToSvg());
        var lines = xml.Descendants().Where(node => (string?)node.Attribute("data-cfx-role") == "block-layout-node-label" && (string?)node.Attribute("data-block-id") == "a").ToArray();
        Assert.Equal(new[] { "Html", "second" }, lines.Select(line => line.Value));
        Assert.Equal("700", (string?)lines[0].Elements().Single().Attribute("font-weight")); Assert.Empty(lines[1].Elements());
        Assert.Equal("italic", (string?)xml.Descendants().First(node => (string?)node.Attribute("data-cfx-role") == "block-layout-connector-label").Elements().Single().Attribute("font-style"));
        Assert.Contains(xml.Descendants(), node => node.Name.LocalName == "text" && node.Value == "**literal**");
    }

    [Theory]
    [InlineData("a caption wider than the gap")]
    [InlineData("<b>rich</b> caption wider")]
    public void ABlockEdgeCaptionIsDrawnInFrontOfTheBlocksItReachesInto(string caption) {
        var nodes = XDocument.Parse(Render("block-beta\ncolumns 2\na[\"A\"] b[\"B\"]\na -- \"" + caption + "\" --> b").ToSvg()).Descendants().ToList();
        int Last(string role) => nodes.FindLastIndex(node => (string?)node.Attribute("data-cfx-role") == role);
        var block = Last("block-layout-node-label"); Assert.True(block >= 0 && Last("block-layout-connector-label") > block);
    }

    [Fact]
    public void ALongBlockCaptionMakesItsRowTallerInsteadOfShrinking() {
        double Height(string label) => (double)XDocument.Parse(Render("block-beta\na[\"" + label + "\"]").ToSvg()).Root!.Attribute("height")!;
        Assert.Equal(3 * 18, Height("1<br/>2<br/>3<br/>4<br/>5") - Height("1<br/>2"));
    }

    [Theory]
    [InlineData("ishikawa-beta\nLate **delivery**\n  Two<br/>lines\n    <b>Cause</b>", "Two", "lines", "<b>Cause</b>")]
    [InlineData("C4Context\nPerson(a, \"Two<br/>lines\", \"**d**<br/>more\")", "Two", "lines", "**d**")]
    public void FamiliesWithPlainTextOnlyBreakLines(string source, params string[] lines) {
        var artifact = Render(source); var texts = XDocument.Parse(artifact.ToSvg()).Descendants().Where(node => node.Name.LocalName == "text").Select(node => node.Value).ToArray();
        foreach (var line in lines) Assert.Contains(line, texts);
        Assert.DoesNotContain(texts, text => text.Contains("<br"));
    }

    private static TopologyChart Topology(string source) => Assert.IsType<TopologyChart>(Render(source).Model);
    private static VisualArtifact Render(string source) {
        var result = MermaidRenderer.Render(source); Assert.False(result.HasErrors, string.Join("\n", result.Diagnostics.Select(item => item.Message)));
        Assert.DoesNotContain(result.Diagnostics, item => item.Code == MermaidDiagnosticCodes.UnsupportedStatement);
        Assert.NotEmpty(result.Artifact!.ToPng()); return result.Artifact!;
    }
    // [bold], /italic/
    private static string Marked(TextContent content) => string.Concat(content.Runs.Select(run =>
        (run.Emphasis & TextInlineEmphasis.Bold) != 0 ? "[" + run.Text + "]" : (run.Emphasis & TextInlineEmphasis.Italic) != 0 ? "/" + run.Text + "/" : run.Text));
}
