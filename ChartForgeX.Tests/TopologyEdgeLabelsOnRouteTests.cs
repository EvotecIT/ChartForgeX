using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TopologyEdgeLabelsOnRouteTests {
    [Fact]
    public void Analyze_CurvesCrossingInTheMiddleWithLabelsKeptOnRoute_PlacesEveryLabelOnItsOwnLine() {
        Assert.Contains(Distances(Fanned(), Options(keepOnRoute: false)), d => d > 0);
        Assert.All(Distances(Fanned(), Options(keepOnRoute: true)), d => Assert.Equal(0, d));
    }

    [Fact]
    public void Analyze_MonitoringStyleWithLabelsKeptOnRoute_PlacesEveryLabelOnItsOwnLine() {
        var options = Options(keepOnRoute: true);
        options.VisualStyle = TopologyVisualStyle.MonitoringDashboard;

        Assert.All(Distances(Fanned(), options), d => Assert.Equal(0, d));
    }

    [Fact]
    public void ToTopologyChart_PreparedWithLabelsKeptOnRoute_KeepsThemOnRouteAfterInterchange() {
        var prepared = Fanned().Prepare(Options(keepOnRoute: true));

        var restored = VisualArtifactInterchangeEnvelope.FromJson(prepared.ToInterchangeEnvelope().ToJson()).ToTopologyChart();

        Assert.All(restored.Prepare().Analyze().EdgeLabels, label => Assert.Equal(0, label.RouteDistance));
    }

    // Two sources fanned out to four targets: every curve crosses the others half way, where labels would normally go.
    private static TopologyChart Fanned() {
        var chart = TopologyChart.Create().Viewport(new TopologyViewport(960, 680, 24)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .AddAutoNode("internal", "Internal networks").AddAutoNode("other", "Other addresses")
            .AddAutoNode("dc", "Domain controllers").AddAutoNode("ca", "Certificate authorities")
            .AddAutoNode("sync", "Entra Connect Sync").AddAutoNode("mail", "Exchange");
        var labels = new[] { "WinRM, RDP", "WinRM, RDP, DFSR", "WinRM, RDP, RPC +8", "WinRM, RDP, RPC +1" };
        var id = 0;
        foreach (var source in new[] { "internal", "other" }) {
            foreach (var target in new[] { "dc", "ca", "sync", "mail" }) {
                chart.AddEdge("e" + id, source, target, labels[id % labels.Length], TopologyEdgeKind.Connectivity, TopologyHealthStatus.Critical,
                    VisualLinkDirection.Forward, TopologyEdgeRouting.Curved);
                id++;
            }
        }
        return chart;
    }

    private static TopologyRenderOptions Options(bool keepOnRoute) => new() {
        NodeDisplayMode = TopologyNodeDisplayMode.Card, IncludeEdgeLabels = true, IncludeEdgeLabelLeaders = true, IncludeLegend = false,
        FitContentToViewport = true, LayeredRankSpacing = 360, LayeredNodeSpacing = 36, KeepEdgeLabelsOnRoute = keepOnRoute
    };

    private static double[] Distances(TopologyChart chart, TopologyRenderOptions options) =>
        chart.Prepare(options).Analyze().EdgeLabels.Select(label => label.RouteDistance).ToArray();
}
