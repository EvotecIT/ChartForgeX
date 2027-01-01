using System.Text.Json;
using System.Xml.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Protects obstacle-router automatic attachments independently of direct orthogonal fan policy.</summary>
public sealed class TopologyObstacleAutomaticPortTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutomaticCardRoutesKeepSeparateArrowsAndNearbyRelationshipCaptions(bool mirrored) {
        var chart = MiniMap();
        if (mirrored) foreach (var node in chart.Nodes) node.X = chart.Viewport.Width - node.X - node.Width;
        var prepared = chart.Prepare(Options());
        var report = prepared.Analyze();
        Capture(prepared, "obstacle-auto-mini" + (mirrored ? "-mirrored" : ""));
        var panelTop = (double)Assert.Single(XDocument.Parse(prepared.ToSvg()).Descendants(),
            element => (string?)element.Attribute("data-cfx-role") == "topology-panel").Attribute("y")!;
        Assert.All(chart.Nodes, node => Assert.Equal(node.Y - chart.Viewport.Padding,
            report.Nodes.Single(actual => actual.Id == node.Id).Bounds.Y - panelTop, 3));
        Assert.Empty(report.Collisions);
        Assert.Empty(report.RouteCrossings);
        Assert.Empty(report.RouteOverlaps);
        Assert.All(report.Edges, edge => {
            Assert.True(edge.SourceAttached && edge.TargetAttached, edge.Id);
            Assert.Equal(0, edge.ObstacleHits);
        });
        Separate(report, "dns-domain", "ip-domain", source: false);
        Separate(report, "domain-server", "finding-domain", source: true);
        foreach (var id in new[] { "ip-domain", "finding-domain" }) {
            var label = report.EdgeLabels.Single(item => item.EdgeId == id);
            Assert.InRange(label.RouteDistance, 0, 35);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ObstacleCandidatesKeepExplicitSidesAndNamedCrossAxisPositions(bool named) {
        var chart = MiniMap();
        foreach (var edge in chart.Edges) chart.UpdateEdge(edge.Id, e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
        if (named) {
            chart.NodePort("domain", "verified", TopologyEdgePort.Left, .25)
                .NodePort("domain", "observed", TopologyEdgePort.Left, .75);
            chart.Edges.Single(edge => edge.Id == "dns-domain").TargetPortId = "verified";
            chart.Edges.Single(edge => edge.Id == "ip-domain").TargetPortId = "observed";
        }
        var prepared = chart.Prepare(Options());
        var report = prepared.Analyze();
        Capture(prepared, "obstacle-authored-mini-" + (named ? "named" : "sides"));
        var domain = report.Nodes.Single(node => node.Id == "domain").Bounds;
        foreach (var id in new[] { "dns-domain", "ip-domain" }) {
            var edge = report.Edges.Single(item => item.Id == id);
            Assert.True(edge.SourceAttached && edge.TargetAttached, id);
            Assert.Equal(domain.Left, edge.Points[^1].X, 6);
            if (named) Assert.Equal(domain.Top + (domain.Bottom - domain.Top) * (id == "dns-domain" ? .25 : .75), edge.Points[^1].Y, 6);
        }
        Separate(report, "dns-domain", "ip-domain", source: false, minimum: 10);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void WideAndTallAutomaticCandidatesAndRoutedEndsKeepPhysicalNormals(bool horizontal, bool reversed) {
        var chart = new TopologyChart().Viewport(new TopologyViewport(850, 850)).Legend((TopologyLegend?)null)
            .Node("source", "S", horizontal && reversed ? 600 : 0, !horizontal && reversed ? 600 : 0, n => n.Width(horizontal ? 200 : 50).Height(horizontal ? 50 : 200))
            .Node("target", "T", horizontal ? reversed ? 0 : 400 : 150, horizontal ? 150 : reversed ? 0 : 400, n => n.Width(horizontal ? 200 : 50).Height(horizontal ? 50 : 200))
            .Edge("route", "source", "target", n => n.Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        var sourceNode = chart.Nodes.Single(node => node.Id == "source");
        var targetNode = chart.Nodes.Single(node => node.Id == "target");
        var candidate = TopologyRenderPrimitives.ObstacleOrthogonalDefaultPoints(sourceNode, targetNode,
            TopologyEdgePort.Auto, TopologyEdgePort.Auto, 0);
        var sourceBounds = new ChartRect(sourceNode.X, sourceNode.Y, sourceNode.Width, sourceNode.Height);
        var targetBounds = new ChartRect(targetNode.X, targetNode.Y, targetNode.Width, targetNode.Height);
        NormalEnd(candidate, sourceBounds, source: true);
        NormalEnd(candidate, targetBounds, source: false);
        Assert.Equal(horizontal ? reversed ? sourceBounds.Left : sourceBounds.Right : reversed ? sourceBounds.Top : sourceBounds.Bottom,
            horizontal ? candidate[0].X : candidate[0].Y, 6);
        var prepared = chart.Prepare(new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabels = false,
            ArrowMarkerStyle = TopologyArrowMarkerStyle.Diamond });
        var report = prepared.Analyze();
        Capture(prepared, "obstacle-axis-" + (horizontal ? "wide" : "tall") + (reversed ? "-reversed" : ""));
        var route = Assert.Single(report.Edges);
        Assert.True(route.SourceAttached && route.TargetAttached);
        Assert.Equal(0, route.ObstacleHits);
        var source = report.Nodes.Single(node => node.Id == "source").Bounds;
        var target = report.Nodes.Single(node => node.Id == "target").Bounds;
        // The obstacle router may choose another side; whichever corridor wins must
        // leave and arrive along that physical side's outward normal, never its tangent.
        NormalEnd(route.Points, source, source: true);
        NormalEnd(route.Points, target, source: false);
    }

    private static void NormalEnd(IReadOnlyList<ChartPoint> points, ChartRect bounds, bool source) {
        var point = source ? points[0] : points[^1];
        var adjacent = source ? points[1] : points[^2];
        var dx = adjacent.X - point.X; var dy = adjacent.Y - point.Y;
        if (Math.Abs(dx) > .001) {
            Assert.InRange(Math.Abs(dy), 0, .001);
            Assert.InRange(point.Y, bounds.Top, bounds.Bottom);
            Assert.Equal(point.X <= bounds.Left + .001 ? bounds.Left : bounds.Right, point.X, 6);
            Assert.True(dx * (point.X <= bounds.Left + .001 ? -1 : 1) > 0);
        } else {
            Assert.InRange(point.X, bounds.Left, bounds.Right);
            Assert.Equal(point.Y <= bounds.Top + .001 ? bounds.Top : bounds.Bottom, point.Y, 6);
            Assert.True(dy * (point.Y <= bounds.Top + .001 ? -1 : 1) > 0);
        }
    }

    private static TopologyRenderOptions Options() {
        var options = TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview)
            .SelectedNodeId("domain").SelectedEdgeId("finding-domain");
        options.ArrowMarkerStyle = TopologyArrowMarkerStyle.Diamond;
        return options;
    }

    private static void Separate(TopologyLayoutDiagnosticReport report, string firstId, string secondId, bool source, double minimum = 12) {
        var first = report.Edges.Single(edge => edge.Id == firstId).Points;
        var second = report.Edges.Single(edge => edge.Id == secondId).Points;
        var a = source ? first[0] : first[^1];
        var b = source ? second[0] : second[^1];
        Assert.True(Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2)) >= minimum,
            "Wide relationship arrows must retain distinct attachments: " + firstId + " / " + secondId);
    }

    private static void Capture(PreparedTopology prepared, string name) {
        if (Environment.GetEnvironmentVariable("CFX_NATIVE_CAPTURE_DIRECTORY") is not { Length: > 0 } output) return;
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, name + ".svg"), prepared.ToSvg());
        File.WriteAllBytes(Path.Combine(output, name + ".png"), prepared.ToPng());
        File.WriteAllText(Path.Combine(output, name + ".json"), JsonSerializer.Serialize(prepared.Analyze(), new JsonSerializerOptions { IncludeFields = true }));
    }

    private static TopologyChart MiniMap() {
        return new TopologyChart()
            .Id("visual-mini-correlation-map")
            .Title("Mini Correlation Map")
            .Subtitle("Small dashboard-card relationship map for selected assets.")
            .Viewport(new TopologyViewport(920, 420, 24))
            .Theme(VisualTheme.Graphite())
            .Legend(new TopologyLegend(null)
                .EdgeKind("Verified", TopologyEdgeKind.Mapping, ChartColor.FromHex("#16A34A"), TopologyEdgeLineStyle.Solid)
                .EdgeKind("Observed", TopologyEdgeKind.Link, ChartColor.FromHex("#2563EB"), TopologyEdgeLineStyle.Dashed)
                .EdgeKind("Inferred", TopologyEdgeKind.Dependency, ChartColor.FromHex("#94A3B8"), TopologyEdgeLineStyle.Dotted))
            .Node("dns", "DNS: ad.evotec.xyz\n10.1.4.10", 72, 116, n => n.Kind(TopologyNodeKind.Network).Status(TopologyHealthStatus.Healthy).Subtitle("internal").Width(178).Height(74).Symbol("DNS").Color(ChartColor.FromHex("#0891B2")))
            .Node("ip", "IP: 192.168.2.146\nInternal", 72, 224, n => n.Kind(TopologyNodeKind.Endpoint).Status(TopologyHealthStatus.Healthy).Subtitle("observed").Width(178).Height(74).Symbol("IP").Color(ChartColor.FromHex("#0891B2")))
            .Node("domain", "ad.evotec.xyz\nCertificate", 372, 170, n => n.Kind(TopologyNodeKind.Namespace).Status(TopologyHealthStatus.Healthy).Subtitle("selected record").Width(186).Height(82).Symbol("D").Color(ChartColor.FromHex("#2563EB")))
            .Node("server", "evotec-web-01\n192.168.2.15", 668, 92, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("hosting").Width(176).Height(74).Symbol("SRV").Color(ChartColor.FromHex("#2563EB")))
            .Node("finding", "Finding (7)\n3 Critical + 4 High", 658, 232, n => n.Kind(TopologyNodeKind.Process).Status(TopologyHealthStatus.Critical).Subtitle("risk evidence").Width(196).Height(80).Symbol("!").Color(ChartColor.FromHex("#EF4444")))
            .Edge("dns-domain", "dns", "domain", "verified", n => n.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("DNS"))
            .Edge("ip-domain", "ip", "domain", "observed", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("IP"))
            .Edge("domain-server", "domain", "server", "inferred", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("host"))
            .Edge("finding-domain", "domain", "finding", "selected", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("risk"))
            .UpdateEdge("ip-domain", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("domain-server", e => e.LineStyle(TopologyEdgeLineStyle.Dotted))
            .UpdateEdge("finding-domain", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("dns-domain", e => e.Color(ChartColor.FromHex("#16A34A")))
            .UpdateEdge("ip-domain", e => e.Color(ChartColor.FromHex("#2563EB")))
            .UpdateEdge("domain-server", e => e.Color(ChartColor.FromHex("#94A3B8")))
            .UpdateEdge("finding-domain", e => e.Color(ChartColor.FromHex("#EF4444")));
    }

}
