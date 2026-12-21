using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TopologyEdgeLabelsOnRouteTests {
    [Fact]
    public void Analyze_CurvesCrossingInTheMiddleWithLabelsKeptOnRoute_PlacesEveryLabelOnItsOwnLine() {
        Assert.Contains(Distances(keepOnRoute: false), d => d > 0);
        Assert.All(Distances(keepOnRoute: true), d => Assert.Equal(0, d));
    }

    // Two sources fanned out to four targets: every curve crosses the others half way, where labels would normally go.
    private static double[] Distances(bool keepOnRoute) {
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
                    ChartForgeX.Primitives.VisualLinkDirection.Forward, TopologyEdgeRouting.Curved);
                id++;
            }
        }
        var options = new TopologyRenderOptions {
            NodeDisplayMode = TopologyNodeDisplayMode.Card, IncludeEdgeLabels = true, IncludeEdgeLabelLeaders = true, IncludeLegend = false,
            FitContentToViewport = true, LayeredRankSpacing = 360, LayeredNodeSpacing = 36, KeepEdgeLabelsOnRoute = keepOnRoute
        };
        return chart.Prepare(options).Analyze().EdgeLabels.Select(label => label.RouteDistance).ToArray();
    }
}
