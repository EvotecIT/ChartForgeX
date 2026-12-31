using ChartForgeX.Rendering;
using System.Xml.Linq;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Render options carried by a chart, legend line samples, and tile captions.</summary>
public sealed class TopologyChartPresentationTests {
    private static readonly TopologyRenderOptions Tiles = new() { ReadableDenseLayout = true, NodeDisplayMode = TopologyNodeDisplayMode.Tile };

    [Fact]
    public void DefaultRenderOptions_AreUsedWhenACallPassesNone() {
        var chart = Chart().DefaultRenderOptions(Tiles);

        Assert.Equal(Chart().ToSvg(Tiles), chart.ToSvg());
        Assert.Equal(Chart().ToPng(Tiles), chart.ToPng());
        Assert.Equal(Chart().ToHtmlFragment(Tiles), chart.ToHtmlFragment());
        Assert.Equal(Chart().Prepare(Tiles).ToSvg(), chart.Prepare().ToSvg());
        Assert.NotNull(TopologyLayoutDiagnostics.Analyze(chart).Nodes[0].CaptionBounds);
        Assert.NotEqual(Chart().ToSvg(), chart.ToSvg());
    }

    [Fact]
    public void DefaultRenderOptions_ReachArtifactInterchangeAndInteractiveHtml() {
        var chart = Chart().DefaultRenderOptions(Tiles);

        Assert.Equal(Chart().ToVisualArtifact().ToSvg(new VisualArtifactRenderOptions { Topology = Tiles }), chart.ToVisualArtifact().ToSvg());
        var fitted = Chart().ToVisualArtifact();
        fitted.PreserveNaturalSize = true;
        var stored = chart.ToVisualArtifact();
        stored.PreserveNaturalSize = true;
        // A discovered size preserves the prepared layout; replacing it requests a new viewport.
        // Give both artifacts the same actual replacement, distinct from either discovery snapshot.
        var explicitSize = new VisualSize(stored.NaturalSize!.Value.Width + 20, stored.NaturalSize.Value.Height + 20);
        fitted.NaturalSize = explicitSize; stored.NaturalSize = explicitSize;
        Assert.Equal(fitted.ToSvg(new VisualArtifactRenderOptions { Topology = Tiles }), stored.ToSvg());
        Assert.Equal(Chart().ToVisualArtifact().ToInterchangeJson(new VisualArtifactRenderOptions { Topology = Tiles }), chart.ToVisualArtifact().ToInterchangeJson());
        Assert.Equal(new HtmlInteractiveTopologyRenderer().RenderFragment(Chart(), Tiles), new HtmlInteractiveTopologyRenderer().RenderFragment(chart));
        Assert.Null(chart.DefaultRenderOptions!.View);
    }

    [Fact]
    public void DefaultRenderOptions_AreReplacedByOptionsPassedToACall() {
        var chart = Chart().DefaultRenderOptions(Tiles);
        var cards = new TopologyRenderOptions();
        Assert.Equal(Chart().ToSvg(cards), chart.ToSvg(cards));
    }

    [Fact]
    public void DefaultRenderOptions_StoresTheGivenOptions() {
        var options = Tiles.Clone();
        var chart = Chart().DefaultRenderOptions(options);
        Assert.Same(options, chart.DefaultRenderOptions);
        var before = chart.ToSvg();
        options.NodeDisplayMode = TopologyNodeDisplayMode.Card;
        Assert.NotEqual(before, chart.ToSvg());
        Assert.Equal(Chart().ToSvg(), chart.DefaultRenderOptions((TopologyRenderOptions?)null).ToSvg());
    }

    [Theory]
    [InlineData(TopologyEdgeLineStyle.Auto, TopologyEdgeLineStyle.Auto, "none")]
    [InlineData(TopologyEdgeLineStyle.Auto, TopologyEdgeLineStyle.Dashed, "8 5")]
    [InlineData(TopologyEdgeLineStyle.Auto, TopologyEdgeLineStyle.Dotted, "2 5")]
    [InlineData(TopologyEdgeLineStyle.Dashed, TopologyEdgeLineStyle.Solid, "8 5")]
    [InlineData(TopologyEdgeLineStyle.Solid, TopologyEdgeLineStyle.Dashed, "none")]
    public void LegendEdgeSample_FollowsTheEdgesOfItsKind(TopologyEdgeLineStyle itemStyle, TopologyEdgeLineStyle edgeStyle, string expectedDash) {
        var chart = Chart().Legend(new TopologyLegend("Legend").EdgeKind("Replication", TopologyEdgeKind.Replication, lineStyle: itemStyle));
        foreach (var edge in chart.Edges) edge.LineStyle = edgeStyle;

        var sample = XDocument.Parse(chart.ToSvg()).Descendants()
            .Single(element => (string?)element.Attribute("data-legend-kind") == "edge")
            .Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-legend-edge");
        Assert.Equal(expectedDash, (string?)sample.Attribute("stroke-dasharray") ?? "none");
        Assert.True(chart.ToPng().Length > 64);
    }

    [Fact]
    public void LegendEdgeSample_IsDashedWhenEveryEdgeHasADashPattern() {
        var chart = Chart().Legend(new TopologyLegend("Legend").EdgeKind("Replication", TopologyEdgeKind.Replication));
        foreach (var edge in chart.Edges) chart.EdgeStroke(edge.Id, dashPattern: new[] { 6.0, 3.0 });

        var sample = XDocument.Parse(chart.ToSvg()).Descendants()
            .Single(element => (string?)element.Attribute("data-legend-kind") == "edge")
            .Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-legend-edge");
        Assert.Equal("8 5", (string?)sample.Attribute("stroke-dasharray"));
        Assert.Contains("\"lineStyle\":\"Dashed\"", chart.ToVisualArtifact().ToInterchangeJson().Replace(" ", string.Empty), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(.0001, .0001)]
    [InlineData(.123456789, 1e-20)]
    public void CustomEdgeDashesPreserveAcceptedNumericValuesAcrossExports(double dash, double gap) {
        var chart = Chart().Legend((TopologyLegend?)null);
        foreach (var edge in chart.Edges) chart.EdgeStroke(edge.Id, dashPattern: new[] { dash, gap });
        var patterns = XDocument.Parse(chart.ToSvg()).Descendants().Attributes("stroke-dasharray").ToArray();
        Assert.NotEmpty(patterns);
        Assert.All(patterns, pattern => Assert.Equal(new[] { dash, gap }, pattern.Value.Split(' ')
            .Select(value => double.Parse(value, System.Globalization.CultureInfo.InvariantCulture))));
        Assert.True(chart.ToPng().Length > 64);
    }

    [Fact]
    public void LegendEdgeSample_IsSolidWhenEdgesOfTheKindDiffer() {
        var chart = Chart().Legend(new TopologyLegend("Legend").EdgeKind("Replication", TopologyEdgeKind.Replication));
        chart.Edges[0].Status = TopologyHealthStatus.Critical;

        var sample = XDocument.Parse(chart.ToSvg()).Descendants()
            .Single(element => (string?)element.Attribute("data-legend-kind") == "edge")
            .Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-legend-edge");
        Assert.Equal("none", (string?)sample.Attribute("stroke-dasharray") ?? "none");
    }

    [Fact]
    public void ReadableTileCaption_WrapsAtSeparatorsBeforeItIsShortened() {
        var chart = new TopologyChart().Id("captions").Viewport(new TopologyViewport(520, 260, 24)).Legend((TopologyLegend?)null)
            .Node("a", "REGION-SouthEastAsia", 80, 80, n => n.Width(64).Height(40))
            .Node("b", "Short", 300, 80, n => n.Width(64).Height(40));

        var readable = NodeCaption(chart.ToSvg(Tiles), "a");
        Assert.Equal(new[] { "REGION-", "SouthEastAsia" }, readable);
        Assert.Equal(new[] { "Short" }, NodeCaption(chart.ToSvg(Tiles), "b"));

        var classic = NodeCaption(chart.ToSvg(new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Tile }), "a");
        Assert.Single(classic);
        Assert.EndsWith("...", classic[0], StringComparison.Ordinal);

        var report = chart.Prepare(Tiles).Analyze();
        Assert.True(report.Nodes[0].CaptionBounds!.Value.Height > report.Nodes[1].CaptionBounds!.Value.Height, "A two-line caption reserves more height.");
        Assert.True(chart.ToPng(Tiles).Length > 64);
    }

    [Fact]
    public void ReadableTileCaption_ShortensOnlyTheLastAllowedLine() {
        var chart = new TopologyChart().Id("long-caption").Viewport(new TopologyViewport(520, 260, 24)).Legend((TopologyLegend?)null)
            .Node("a", "Alpha-Bravo-Charlie-Delta-Echo-Foxtrot-Golf-Hotel", 200, 80, n => n.Width(64).Height(40));
        chart.Nodes[0].MaximumLabelCharacters = 64;

        var lines = NodeCaption(chart.ToSvg(Tiles), "a");
        Assert.Equal(2, lines.Length);
        Assert.False(lines[0].EndsWith("...", StringComparison.Ordinal));
        Assert.EndsWith("...", lines[1], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ReadableTileCaption_OverTheCharacterLimit_EndsWithOneEllipsisOnTheLastLine(int maxLines) {
        var chart = new TopologyChart().Id("limit-caption").Viewport(new TopologyViewport(640, 280, 24)).Legend((TopologyLegend?)null)
            .Node("a", "Alpha.Bravo.Charlie.Delta.Echo.Foxtrot.Golf.Hotel.India.Juliet.Kilo.Lima.Mike", 240, 80, n => n.Width(150).Height(40));
        chart.Nodes[0].MaximumLabelCharacters = 10;
        var options = Tiles.Clone();
        options.MaxNodeLabelLines = maxLines;

        var lines = NodeCaption(chart.ToSvg(options), "a");
        Assert.InRange(lines.Length, 1, maxLines);
        Assert.EndsWith("...", lines[^1], StringComparison.Ordinal);
        Assert.False(lines[^1].EndsWith("....", StringComparison.Ordinal));
        Assert.All(lines.Take(lines.Length - 1), line => Assert.False(line.EndsWith("..", StringComparison.Ordinal)));
        Assert.All(lines, line => Assert.NotEqual(0, line.Trim('.').Length));
    }

    private static string[] NodeCaption(string svg, string nodeId) {
        var node = XDocument.Parse(svg).Descendants().First(element => (string?)element.Attribute("data-cfx-role") == "topology-node" && (string?)element.Attribute("data-node-id") == nodeId);
        return node.Descendants().Where(element => element.Name.LocalName == "text" && element.Ancestors().Any(parent => (string?)parent.Attribute("data-cfx-role") == "topology-node-label"))
            .SelectMany(text => text.Elements().Any(child => child.Name.LocalName == "tspan") ? text.Elements().Where(child => child.Name.LocalName == "tspan").Select(child => child.Value) : new[] { text.Value })
            .ToArray();
    }

    private static TopologyChart Chart() => new TopologyChart().Id("presentation").Title("Presentation").Viewport(new TopologyViewport(720, 420, 24))
        .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.LeftToRight)
        .Legend(new TopologyLegend("Legend").Status("Healthy", TopologyHealthStatus.Healthy))
        .Group("left", "Left", n => n.Status(TopologyHealthStatus.Healthy))
        .Group("right", "Right", n => n.Status(TopologyHealthStatus.Healthy))
        .Node("a", "Server A", n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("left").Width(100).Height(40))
        .Node("b", "Server B", n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("left").Width(100).Height(40))
        .Node("c", "Server C", n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("right").Width(100).Height(40))
        .Edge("a-c", "a", "c", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
        .Edge("b-c", "b", "c", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
}
