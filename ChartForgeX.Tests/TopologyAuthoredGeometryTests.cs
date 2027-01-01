using System.Xml.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TopologyAuthoredGeometryTests {
    [Fact]
    public void CoincidentConnectorsAndNamedWaypointKeepTheirAuthoredPositionsThroughJsonReplay() {
        var chart = new TopologyChart { PreserveManualGeometry = true };
        chart.Node("left", "Left", 30, 40, n => n.Width(100).Height(80));
        chart.Node("right", "Right", 300, 40, n => n.Width(100).Height(80));
        chart.Edge("first", "left", "right", n => n.Routing(TopologyEdgeRouting.Straight));
        chart.Edge("second", "left", "right", n => n.Routing(TopologyEdgeRouting.Straight));
        chart.Edge("waypoint", "left", "right");
        chart.Nodes[0].Ports.Add(new TopologyNodePort { Id = "quarter", Side = TopologyEdgePort.Right, Offset = .25 });
        chart.Edges[2].SourcePortId = "quarter";
        chart.Edges[2].Waypoints.Add(new ChartPoint(200, 80));

        var envelope = chart.Prepare().ToInterchangeEnvelope();
        var left = envelope.Nodes.Single(node => node.Id == "left");
        var first = envelope.Edges.Single(edge => edge.Id == "first").ResolvedRoute;
        var second = envelope.Edges.Single(edge => edge.Id == "second").ResolvedRoute;
        var waypoint = envelope.Edges.Single(edge => edge.Id == "waypoint").ResolvedRoute;
        Assert.Equal(first.Select(point => (point.X, point.Y)), second.Select(point => (point.X, point.Y)));
        Assert.Equal(left.Y!.Value + 20, waypoint[0].Y, 6);
        Assert.Equal(left.X!.Value + 170, waypoint[1].X, 6);
        Assert.Equal(left.Y.Value + 40, waypoint[1].Y, 6);

        var restored = VisualArtifactInterchangeEnvelope.FromJson(envelope.ToJson()).ToTopologyChart();
        var replay = restored.Prepare().ToInterchangeEnvelope();
        Assert.Equal(first.Select(point => (point.X, point.Y)),
            replay.Edges.Single(edge => edge.Id == "first").ResolvedRoute.Select(point => (point.X, point.Y)));
        Assert.Equal(second.Select(point => (point.X, point.Y)),
            replay.Edges.Single(edge => edge.Id == "second").ResolvedRoute.Select(point => (point.X, point.Y)));
        Assert.Equal(waypoint.Select(point => (point.X, point.Y)),
            replay.Edges.Single(edge => edge.Id == "waypoint").ResolvedRoute.Select(point => (point.X, point.Y)));

        chart.PreserveManualGeometry = false;
        var ordinary = chart.Prepare().ToInterchangeEnvelope();
        var ordinaryFirst = ordinary.Edges.Single(edge => edge.Id == "first").ResolvedRoute;
        var ordinarySecond = ordinary.Edges.Single(edge => edge.Id == "second").ResolvedRoute;
        Assert.NotEqual(ordinaryFirst[0].Y, ordinarySecond[0].Y);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreparedArtifactPreservesOverlappingBoundsAndAuthoredConnectors(bool fitToViewport) {
        var chart = new TopologyChart {
            Id = "authored",
            LayoutMode = TopologyLayoutMode.Manual,
            PreserveManualGeometry = true,
            Viewport = new TopologyViewport(320, 180, 10)
        };
        chart.Groups.Add(new TopologyGroup { Id = "container", ShowLabel = false, X = -35, Y = -20, Width = 115, Height = 80 });
        chart.Node("behind", "Behind", -30, -10, n => n.GroupId("container").Width(80).Height(40));
        chart.Node("front", "Front", 10, -10, n => n.GroupId("container").Width(80).Height(40));
        chart.Node("outside", "Outside", 440, 20, n => n.Width(80).Height(40));
        foreach (var node in chart.Nodes) node.Shape = TopologyNodeShape.Rectangle;
        chart.Nodes[0].BackgroundColor = ChartColor.FromHex("#DC2040");
        chart.Nodes[1].BackgroundColor = ChartColor.FromHex("#2159C9");
        chart.Edge("connector", "behind", "outside", "");
        chart.Edges[0].PathGeometry = new TopologyPathGeometry("M 50 10 L 108 -18 L 440 38");

        var options = new TopologyRenderOptions {
            FitContentToViewport = fitToViewport,
            IncludeGroupLabels = false,
            IncludeLegend = false,
            IncludeNodeLabels = false,
            IncludeStatusBadges = false
        };
        var prepared = chart.Prepare(options);
        var artifact = prepared.ToArtifact();
        var envelope = artifact.ToInterchangeEnvelope();
        var behind = envelope.Nodes.Single(node => node.Id == "behind");
        var front = envelope.Nodes.Single(node => node.Id == "front");
        var group = Assert.Single(envelope.Groups);
        var edge = Assert.Single(envelope.Edges);
        var scale = behind.Width!.Value / 80;

        if (fitToViewport) Assert.InRange(scale, 0.1, 0.9);
        else Assert.Equal(1d, scale, 6);
        Assert.Equal(40 * scale, front.X!.Value - behind.X!.Value, 6);
        Assert.Equal(behind.Y, front.Y);
        Assert.Equal(115 * scale, group.Width!.Value, 6);
        Assert.Equal(5 * scale, behind.X.Value - group.X!.Value, 6);
        Assert.Equal("", group.Label);
        Assert.False(group.Topology!.ShowLabel);
        Assert.Equal("behind", edge.SourceId);
        Assert.Equal("outside", edge.TargetId);
        Assert.Equal(behind.X.Value + 138 * scale, edge.ResolvedRoute[1].X, 6);
        Assert.Equal(behind.Y!.Value - 8 * scale, edge.ResolvedRoute[1].Y, 6);

        var paintedNodes = XDocument.Parse(artifact.ToSvg()).Descendants()
            .Where(item => (string?)item.Attribute("data-cfx-role") == "topology-node")
            .Select(item => (string?)item.Attribute("data-node-id"));
        Assert.Equal(new[] { "behind", "front", "outside" }, paintedNodes);
        var png = RasterImageDecoder.Decode(artifact.ToPng());
        var sampleX = (int)Math.Round(front.X.Value + 20 * scale);
        var sampleY = (int)Math.Round(front.Y!.Value + 20 * scale);
        var pixel = png.Pixels.AsSpan((sampleY * png.Width + sampleX) * 4, 4).ToArray();
        Assert.Equal(new byte[] { 0x21, 0x59, 0xC9, 0xFF }, pixel);

        Assert.Equal(-30, chart.Nodes[0].X);
        Assert.Equal(10, chart.Nodes[1].X);
        chart.PreserveManualGeometry = false;
        var ordinary = chart.Prepare(options).ToInterchangeEnvelope();
        var ordinaryBehind = ordinary.Nodes.Single(node => node.Id == "behind");
        var ordinaryFront = ordinary.Nodes.Single(node => node.Id == "front");
        Assert.True(ordinaryFront.X >= ordinaryBehind.X + ordinaryBehind.Width);
    }
}
