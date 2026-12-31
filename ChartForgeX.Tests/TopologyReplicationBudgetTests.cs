using System.Diagnostics;
using System.Xml.Linq;
using ChartForgeX.Topology;
using Xunit;
using Xunit.Abstractions;

namespace ChartForgeX.Tests;

/// <summary>
/// Dense Active Directory replication fixtures (76, 121, and 144 domain controllers in 16, 24, and 28 sites) with CI
/// budgets for SVG size and routing quality. The render-time budget is a <c>Category=Performance</c> test, which normal CI
/// leaves out because shared runners carry variable load. SVG size budgets sit about 15% above the values measured on Windows. Dense layouts wrap site
/// panels into rows no wider than the viewport, keep readable cards, and route around every card, so the fixtures require
/// zero route/foreign-card crossings, zero card overlaps, zero edge-label overlaps, and the viewport width.
/// <see cref="TopologyRouteQualityTests"/> holds the same fixtures to zero caption and group-header crossings, zero
/// overdrawn routes, attached route ends, and labels on their routes.
/// </summary>
[Collection(nameof(RenderingBudgetCollection))]
public sealed class TopologyReplicationBudgetTests {
    private const long RenderTimeBudgetMilliseconds = 45_000;
    private readonly ITestOutputHelper _output;

    public TopologyReplicationBudgetTests(ITestOutputHelper output) => _output = output;

    public static IEnumerable<object[]> Tiers => new[] {
        // branches per region, DCs per hub site, SVG byte budget, edge/foreign-card crossing ceiling, node collision ceiling,
        // edge-label overlap ceiling
        new object[] { 3, 10, 490_000, 0, 0, 0 },
        new object[] { 5, 15, 760_000, 0, 0, 0 },
        new object[] { 6, 18, 920_000, 0, 0, 0 }
    };

    public static IEnumerable<object[]> TimedTiers => Tiers.Select(tier => new[] { tier[0], tier[1] });

    [Theory]
    [MemberData(nameof(Tiers))]
    public void DenseReplicationFixture_RendersWithinBudgets(int branchSites, int hubControllers, int svgByteBudget, int crossingCeiling, int collisionCeiling, int labelOverlapCeiling) {
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile };
        var chart = ReplicationTopologyFixture.Create(branchSites, hubControllers);
        var expectedControllers = ReplicationTopologyFixture.DomainControllerCount(branchSites, hubControllers);

        var prepared = chart.Prepare(options);
        var svg = prepared.ToSvg();
        var sharedFontSvg = prepared.Visual.ToSvgWithoutProductFonts();
        var png = prepared.ToPng();
        var report = prepared.Analyze();
        var crossings = ReplicationTopologyFixture.NodeCardCrossings(report);
        var collisions = report.Collisions.Count(collision => collision.Kind == "node-node");
        var svgElements = XDocument.Parse(svg).Descendants().ToArray();
        var renderedNodes = svgElements.Where(element => (string?)element.Attribute("data-cfx-role") == "topology-node").ToArray();
        var renderedEdges = svgElements.Where(element => (string?)element.Attribute("data-cfx-role") == "topology-edge").ToArray();
        _output.WriteLine($"dcs={expectedControllers} edges={prepared.EdgeCount} svg={svg.Length}B png={png.Length}B size={prepared.Width}x{prepared.Height} cardCrossings={crossings} nodeCollisions={collisions}");
        SaveSample(svg, png, expectedControllers);

        Assert.Equal(expectedControllers, prepared.NodeCount);
        Assert.InRange(expectedControllers, 70, 150);
        Assert.Equal(chart.Edges.Count, prepared.EdgeCount);
        Assert.Equal(expectedControllers, renderedNodes.Length);
        Assert.Equal(chart.Edges.Count, renderedEdges.Length);
        Assert.Equal(chart.Nodes.Select(node => node.Id).OrderBy(id => id, StringComparer.Ordinal),
            renderedNodes.Select(element => (string?)element.Attribute("data-node-id") ?? throw new InvalidOperationException("Rendered node has no ID.")).OrderBy(id => id, StringComparer.Ordinal));
        Assert.Equal(chart.Edges.Select(edge => edge.Id).OrderBy(id => id, StringComparer.Ordinal),
            renderedEdges.Select(element => (string?)element.Attribute("data-edge-id") ?? throw new InvalidOperationException("Rendered edge has no ID.")).OrderBy(id => id, StringComparer.Ordinal));
        Assert.True(png.Length > 10_000, "The PNG export should contain the rendered topology.");
        // The existing diagram budget remains unchanged. Standalone exports additionally
        // carry at most one copy of the two bundled WOFF2 faces and their OFL notices.
        Assert.True(sharedFontSvg.Length <= svgByteBudget, $"Diagram SVG is {sharedFontSvg.Length} characters; budget {svgByteBudget}.");
        Assert.InRange(svg.Length - sharedFontSvg.Length, 0, 230_000);
        var (labelCardOverlaps, labelOverlaps) = ReplicationTopologyFixture.EdgeLabelQuality(chart, options);
        Assert.Equal(0, labelCardOverlaps);
        Assert.True(labelOverlaps <= labelOverlapCeiling, $"Edge labels overlap {labelOverlaps} times; ceiling {labelOverlapCeiling}.");
        Assert.True(crossings <= crossingCeiling, $"Routes cross node cards {crossings} times; ceiling {crossingCeiling}.");
        Assert.True(collisions <= collisionCeiling, $"Node cards overlap {collisions} times; ceiling {collisionCeiling}.");
        Assert.True(prepared.Width <= chart.Viewport.Width, $"Layout is {prepared.Width} px wide; wrapped site rows should stay within {chart.Viewport.Width} px.");
        Assert.All(report.Nodes, node => Assert.True(node.Bounds.Width >= 40, node.Id + " collapsed below card size."));
    }

    [Theory]
    [MemberData(nameof(TimedTiers))]
    [Trait("Category", "Performance")]
    public void DenseReplicationFixture_RendersWithinTimeBudget(int branchSites, int hubControllers) {
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile };
        var chart = ReplicationTopologyFixture.Create(branchSites, hubControllers);
        ReplicationTopologyFixture.Create(1, 2).Prepare(options).ToPng(); // Warm the JIT and font caches first.

        var stopwatch = Stopwatch.StartNew();
        var prepared = chart.Prepare(options);
        var prepareMs = stopwatch.ElapsedMilliseconds;
        stopwatch.Restart();
        prepared.ToSvg();
        var svgMs = stopwatch.ElapsedMilliseconds;
        stopwatch.Restart();
        prepared.ToPng();
        var pngMs = stopwatch.ElapsedMilliseconds;
        _output.WriteLine($"prepare={prepareMs}ms svg={svgMs}ms png={pngMs}ms");
        Assert.True(prepareMs + svgMs + pngMs <= RenderTimeBudgetMilliseconds, $"Layout plus SVG and PNG export took {prepareMs + svgMs + pngMs} ms; budget {RenderTimeBudgetMilliseconds} ms.");
    }

    [Fact]
    public void DenseReplicationFixture_RendersDeterministically() {
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile };
        var first = ReplicationTopologyFixture.Create(3, 10).Prepare(options).ToSvg();
        var second = ReplicationTopologyFixture.Create(3, 10).Prepare(options).ToSvg();
        Assert.Equal(first, second);
    }

    [Fact]
    public void NodeCardCrossings_CountsEachEdgeAndForeignCardOnce() {
        Assert.Equal(1, Crossings(TopologyEdgeRouting.Straight, 270, 80));
        Assert.Equal(0, Crossings(TopologyEdgeRouting.Straight, 270, 121));
        Assert.Equal(0, Crossings(TopologyEdgeRouting.Straight, 270, 101));
    }

    private static int Crossings(TopologyEdgeRouting routing, double middleX, double middleY) {
        var chart = new TopologyChart().Id("crossing").Viewport(new TopologyViewport(600, 240, 0)).Legend((TopologyLegend?)null)
            .Node("a", "A", 10, 80, n => n.Width(60).Height(40))
            .Node("b", "B", middleX, middleY, n => n.Width(60).Height(40))
            .Node("c", "C", 530, 80, n => n.Width(60).Height(40))
            .Edge("a-c", "a", "c", n => n.Routing(routing));
        return ReplicationTopologyFixture.NodeCardCrossings(chart.Prepare(new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false }).Analyze());
    }

    private void SaveSample(string svg, byte[] png, int controllers) {
        var directory = Environment.GetEnvironmentVariable("CFX_TOPOLOGY_FIXTURE_OUTPUT");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        var name = "replication-" + controllers.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-dcs";
        File.WriteAllText(Path.Combine(directory, name + ".svg"), svg);
        File.WriteAllBytes(Path.Combine(directory, name + ".png"), png);
        _output.WriteLine("saved " + Path.Combine(directory, name + ".png"));
    }

}
