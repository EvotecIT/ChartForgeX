using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Mermaid;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.VisualBlocks;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Protects the notation a reader sees, where the native output used to differ from Mermaid.</summary>
public sealed class MermaidVisibleNotationTests {
    [Fact]
    public void Requirement_ContainmentIsMarkedOnTheOwningEnd() {
        var chart = Chart("requirementDiagram\nrequirement parent {\nid: 1\n}\nrequirement child {\nid: 2\n}\nparent - contains -> child", out var artifact);
        var edge = Assert.Single(chart.Edges);
        Assert.Equal(("parent", TopologyMarkerKind.Containment, TopologyMarkerKind.None), (edge.SourceNodeId, edge.SourceMarker, edge.TargetMarker ?? TopologyMarkerKind.None)); Assert.Equal(VisualLinkDirection.None, edge.Direction);
        Assert.Contains(XDocument.Parse(artifact.ToSvg()).Descendants(), node => (string?)node.Attribute("data-source-marker") == "Containment");
        Assert.Equal(TopologyMarkerKind.Containment, VisualArtifactInterchangeEnvelope.FromJson(artifact.ToInterchangeJson()).Edges[0].Topology!.SourceMarker);
        Assert.NotEmpty(artifact.ToPng());
    }

    [Fact]
    public void GitGraph_MergesAndCherryPicksStayUncaptionedUnlessTheMergeIsNamed() {
        const string source = "gitGraph\ncommit id:\"base\"\nbranch feature\ncommit id:\"work\"\ncheckout main\nmerge feature\ncommit id:\"next\"\ncheckout feature\ncommit id:\"more\"\ncheckout main\nmerge feature id:\"named\"";
        var artifact = Render(source); var block = Assert.IsType<GitGraphBlock>(artifact.Model);
        Assert.Equal(new[] { true, true, false, true, true, true }, block.Commits.Select(commit => commit.ShowLabel));
        var texts = Texts(artifact); Assert.Contains("named", texts); Assert.DoesNotContain(texts, text => text.Contains("merge", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Gantt_CriticalTasksUseTheNegativeColourAndClickStaysInert() {
        var result = MermaidRenderer.Render("gantt\ndateFormat YYYY-MM-DD\nsection Work\nNormal :a, 2026-01-05, 2d\nUrgent :crit, b, 2026-01-07, 2d\nclick a href \"https://example.invalid/\"");
        Assert.False(result.HasErrors); Assert.Equal((MermaidDiagnosticCodes.UnsupportedStatement, 6), (Assert.Single(result.Diagnostics).Code, result.Diagnostics[0].Span.Line));
        var svg = result.Artifact!.ToSvg(); Assert.DoesNotContain("example.invalid", svg, StringComparison.Ordinal);
        var chart = Assert.IsType<ChartForgeX.Core.Chart>(result.Artifact!.Model);
        Assert.Contains(chart.Options.Theme.Resolve(chart.Options.ThemeMode).Negative.ToHex(), svg, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Gantt_CompactDisplayModeWarnsThatEveryTaskKeepsItsRow() {
        var result = MermaidRenderer.Render("---\ndisplayMode: compact\n---\ngantt\ndateFormat YYYY-MM-DD\nTask :a, 2026-01-05, 2d");
        Assert.False(result.HasErrors); Assert.Contains("displayMode", Assert.Single(result.Diagnostics).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("A[\"fa:fa-car Garage\"]", "Garage")]
    [InlineData("A[\"fa:fa-car\"]", "car")]
    public void Flowchart_FontAwesomeTokensAreNotShownAsText(string node, string label) {
        var result = MermaidRenderer.Render("flowchart LR\n" + node); Assert.Equal(MermaidDiagnosticCodes.UnsupportedStatement, Assert.Single(result.Diagnostics).Code);
        Assert.Equal(label, Assert.IsType<TopologyChart>(result.Artifact!.Model).Nodes[0].Label, ignoreCase: true);
    }

    [Theory]
    [InlineData("erDiagram\nCAR {\n string icon \"Use fa:fa-car now\"\n}", 3)]
    [InlineData("stateDiagram-v2\ns1 : Use fa:fa-car now", 2)]
    [InlineData("requirementDiagram\nrequirement R {\n text: \"Use fa:fa-car now\"\n}", 3)]
    [InlineData("classDiagram\nclass A[\"Use fa:fa-car now\"]", 2)]
    [InlineData("mindmap\n  Use fa:fa-car now", 2)]
    public void RemovedFontAwesomeTokensAreReportedInEveryFamily(string source, int line) {
        var result = MermaidRenderer.Render(source);
        var warning = Assert.Single(result.Diagnostics, item => item.Message.Contains("Font Awesome"));
        Assert.Equal(line, warning.Span.Line); Assert.DoesNotContain("fa:fa-car", string.Join(" ", Texts(result.Artifact!)));
    }

    [Theory]
    [InlineData("v")]
    [InlineData("release-2026.12.27")]
    public void GitGraph_TagOnTheLastCommitStaysInsideTheFrame(string tag) {
        var graph = new GitGraphBlock { ShowCommitLabels = false }; graph.Options.Padding = new ChartPadding(0, 0, 0, 0);
        graph.AddBranch("main").AddCommit("a", "main").AddCommit("b", "main", new[] { "a" }, tag: tag);
        var xml = XDocument.Parse(graph.ToSvg()); var badge = xml.Descendants().Single(item => (string?)item.Attribute("data-cfx-role") == "git-tag");
        Assert.True((double)badge.Attribute("x")! + (double)badge.Attribute("width")! <= graph.Options.Size.Width + .01);
    }

    [Fact]
    public void State_RepeatedDescriptionsAndBreaksBecomeSeparateLines() {
        var chart = Chart("stateDiagram-v2\ns1 : First line\ns1 : Second<br/>third\ns1 --> s2 : go<br>on", out _);
        Assert.Equal("First line\nSecond\nthird", chart.Nodes.Single(node => node.Id == "s1").Label); Assert.Equal("go\non", chart.Edges[0].Label);
    }

    [Theory]
    [InlineData("flowchart TD\nsubgraph g[\"<b> </b>\"]\nA[\"<b> </b>\"]\nend", "A", "g")]
    [InlineData("stateDiagram-v2\nstate \"<br/>\" as A\nstate \"<b> </b>\" as g {\nB\n}", "A", "g")]
    public void CaptionsWithNothingVisibleFallBackToTheIdentity(string source, string node, string group) {
        var chart = Chart(source, out _);
        Assert.Equal(node, chart.Nodes.Single(item => item.Id == node).Label); Assert.Equal(group, chart.Groups.Single(item => item.Id == group).Label);
    }

    [Fact]
    public void Kanban_AuthoredIdentitiesWinOverGeneratedOnes() {
        var board = (MermaidKanbanDocument)new MermaidParser().Parse("kanban\n[Two words]\n  Explicit\n  kanban-item-0[First]\n  Explicit[Second]").Document!;
        Assert.Equal(new[] { "kanban-item-1", "kanban-item-2", "kanban-item-0", "Explicit" }, new[] { board.Columns[0].Id }.Concat(board.Columns[0].Tasks.Select(task => task.Id)));
    }

    [Fact]
    public void Kanban_InvalidFirstColumnIsReportedWithItsLine() {
        var result = new MermaidParser().Parse("kanban\n[Todo] @{bad}\n  task[Task]");
        Assert.True(result.HasErrors); Assert.Contains(result.Diagnostics, item => item.Span.Line == 2);
    }

    [Fact]
    public void Radar_IncompleteCurveReportsOneMissingAxis() {
        var axes = Enumerable.Range(0, 40).Select(index => "a" + index).ToArray();
        var result = new MermaidParser().Parse("radar-beta\naxis " + string.Join(", ", axes) + "\ncurve c{a0: 1}\ncurve d{a0: 1}");
        Assert.Equal(2, result.Diagnostics.Count(item => item.Message.Contains("has no value for axis")));
    }

    [Fact]
    public void GitGraph_TagOnTheFirstCommitStaysInsideTheFrame() {
        var graph = new GitGraphBlock { ShowCommitLabels = false }; graph.Options.Padding = new ChartPadding(0, 0, 0, 0); graph.Options.Size = new ChartSize(390, 240);
        graph.AddBranch("main").AddCommit("a", "main", tag: new string('W', 100)).AddCommit("b", "main", new[] { "a" });
        var badge = XDocument.Parse(graph.ToSvg()).Descendants().Single(item => (string?)item.Attribute("data-cfx-role") == "git-tag");
        Assert.True((double)badge.Attribute("x")! >= -.01);
    }

    [Fact]
    public void GitGraph_TagOnALaterCommitInACrowdedGraphStaysInsideTheFrame() {
        var graph = new GitGraphBlock { ShowCommitLabels = false }; graph.Options.Padding = new ChartPadding(0, 0, 0, 0); graph.Options.Size = new ChartSize(390, 240);
        graph.AddBranch("main").AddCommit("c0", "main");
        for (var index = 1; index < 50; index++) graph.AddCommit("c" + index, "main", new[] { "c" + (index - 1) }, tag: index == 1 ? new string('W', 100) : "");
        var badge = XDocument.Parse(graph.ToSvg()).Descendants().Single(item => (string?)item.Attribute("data-cfx-role") == "git-tag");
        Assert.True((double)badge.Attribute("x")! >= -.01);
    }

    [Fact]
    public void GitGraph_TagWiderThanTheBlockLeavesTheCommitsInsideTheFrame() {
        var graph = new GitGraphBlock { ShowCommitLabels = false, ShowBranchLabels = false }; graph.Options.Size = new ChartSize(180, 240);
        graph.AddBranch("main").AddCommit("c0", "main");
        for (var index = 1; index < 50; index++) graph.AddCommit("c" + index, "main", new[] { "c" + (index - 1) }, tag: index == 48 ? new string('W', 100) : "");
        var layout = VisualBlockRendering.BuildGitGraphLayout(graph, new ChartRect(18, 18, 144, 204), 18, 18, 240);
        Assert.All(layout.Placements, commit => Assert.InRange(commit.X, 18, 162));
    }

    [Fact]
    public void BlockHierarchy_DuplicateIdentityFailsBeforeMeasuring() {
        var block = new BlockLayoutBlock().AddComposite("A").AddComposite("A", parentId: "A");
        Assert.Throws<InvalidOperationException>(() => block.ToSvg());
    }

    [Fact]
    public void Requirement_ContainmentExportDeclaresTheNewerContract() {
        const string source = "requirementDiagram\nrequirement parent {\nid: 1\n}\nrequirement child {\nid: 2\n}\nparent - ";
        string Json(string relation) => MermaidRenderer.Render(source + relation + " -> child").Artifact!.ToInterchangeJson();
        Assert.Contains("\"version\":2", Json("traces")); var contains = Json("contains"); Assert.Contains("\"version\":3", contains);
        Assert.Throws<NotSupportedException>(() => VisualArtifactInterchangeEnvelope.FromJson(contains.Replace("\"version\":3", "\"version\":2")));
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    public void ContainmentRingKeepsTheSameWidthAsItsCross(double width, double expected) {
        var chart = TopologyChart.Create().AddNode("a", "A", 40, 40).AddNode("b", "B", 400, 40).AddEdge("e", "a", "b");
        chart.Edges[0].SourceMarker = TopologyMarkerKind.Containment; chart.Edges[0].SourceMarkerStyle = new TopologyMarkerStyle { Width = width };
        var spans = XDocument.Parse(chart.ToSvg()).Descendants().Where(item => (string?)item.Attribute("data-cfx-role") == "topology-marker" && item.Attribute("d") != null)
            .Select(item => System.Text.RegularExpressions.Regex.Matches((string)item.Attribute("d")!, "-?\\d+(\\.\\d+)?").Select(match => double.Parse(match.Value, System.Globalization.CultureInfo.InvariantCulture)).Where((_, index) => index % 2 == 1).ToArray())
            .Select(ys => ys.Max() - ys.Min()).Where(span => span > .1).ToArray();
        Assert.Equal(2, spans.Length); Assert.All(spans, span => Assert.Equal(expected, span, 1));
    }

    [Fact]
    public void Pie_KeepsEverySliceInSourceOrder() {
        var names = Enumerable.Range(1, 14).Select(index => "Slice" + index).ToArray();
        var texts = Texts(Render("pie\n" + string.Join("\n", names.Select((name, index) => "\"" + name + "\" : " + (index + 1)))));
        Assert.Equal(names, texts.Where(names.Contains).Distinct()); Assert.DoesNotContain("Other", texts);
    }

    [Fact]
    public void C4_CardsAndBoundariesNameTheirType() {
        var result = MermaidRenderer.Render("C4Container\nPerson(u, \"User\")\nSystem_Boundary(s, \"Shop\") {\nContainer(w, \"Web\", \"Java\", \"Sells\")\n}\nRel(u, w, \"Uses\")"); Assert.False(result.HasErrors); var texts = Texts(result.Artifact!);
        foreach (var expected in new[] { "[Person]", "[Container: Java]", "[SYSTEM]", "Sells" }) Assert.Contains(expected, texts);
    }

    [Fact]
    public void Kanban_AcceptsPlainCaptionsAndNeverNestsCards() {
        var result = MermaidRenderer.Render("kanban\n  Todo\n    [Write docs]\n      Deeper card\n  Done"); Assert.Empty(result.Diagnostics);
        var document = Assert.IsType<MermaidKanbanDocument>(result.Document);
        Assert.Equal(new[] { 2, 0 }, document.Columns.Select(column => column.Tasks.Count));
        var texts = Texts(result.Artifact!); foreach (var expected in new[] { "Todo", "Write docs", "Deeper card", "Done" }) Assert.Contains(expected, texts);
    }

    [Theory]
    [InlineData("CUSTOMER one or more to zero or many ORDER : places", TopologyMarkerKind.OneOrMany, TopologyMarkerKind.ZeroOrMany)]
    [InlineData("CUSTOMER only one to many(0) ORDER : places", TopologyMarkerKind.ExactlyOne, TopologyMarkerKind.ZeroOrMany)]
    public void EntityRelationship_WordCardinalitiesMatchTheirSymbols(string relationship, TopologyMarkerKind source, TopologyMarkerKind target) {
        var edge = Assert.Single(Chart("erDiagram\n" + relationship, out _).Edges);
        Assert.Equal(("CUSTOMER", source, "ORDER", target), (edge.SourceNodeId, edge.SourceMarker, edge.TargetNodeId, edge.TargetMarker));
    }

    [Theory]
    [InlineData("root)Cloud(", TopologyNodeShape.Cloud)]
    [InlineData("root))Bang((", TopologyNodeShape.Burst)]
    public void MindMap_CloudAndBangDelimitersFollowMermaid(string node, TopologyNodeShape shape) =>
        Assert.Equal(shape, Chart("mindmap\n  " + node, out _).Nodes[0].Shape);

    [Fact]
    public void Block_AFrameEndsBelowItsBlocks() {
        var artifact = Render("block-beta\ncolumns 2\na[\"One\"] b[\"Two\"]\na --> b"); var size = artifact.MeasureRasterSize();
        Assert.True(size.Height < size.Width, "Two blocks side by side must not leave a tall empty frame.");
    }

    [Fact]
    public void Sankey_ANodeThinnerThanItsCaptionKeepsItsName() =>
        Assert.Contains(Texts(Render("sankey\nA,B,100\nB,Tiny,0.2\nB,Rest,99.8")), text => text.StartsWith("Tiny", StringComparison.Ordinal));

    private static TopologyChart Chart(string source, out VisualArtifact artifact) { artifact = Render(source); return Assert.IsType<TopologyChart>(artifact.Model); }
    private static VisualArtifact Render(string source) { var result = MermaidRenderer.Render(source); Assert.Empty(result.Diagnostics); return result.Artifact!; }
    private static List<string> Texts(VisualArtifact artifact) => XDocument.Parse(artifact.ToSvg()).Descendants().Where(node => node.Name.LocalName == "text").Select(node => node.Value.Trim()).ToList();
}
