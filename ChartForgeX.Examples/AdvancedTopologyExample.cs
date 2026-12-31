using ChartForgeX.Composition;
using ChartForgeX.Core;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;

internal static class AdvancedTopologyExample {
    public static void Write(string target) {
        var chart = new TopologyChart()
            .Id("advanced-topology")
            .Title("Application Delivery Path")
            .Subtitle("Named ports, endpoint labels, typed details, custom edge styling, and layout hints.")
            .Viewport(new TopologyViewport(920, 520, 30))
            .LayoutMode(TopologyLayoutMode.Layered)
            .Legend((TopologyLegend?)null)
            .Node("gateway", "API Gateway", n => n.Kind(TopologyNodeKind.Gateway).Status(TopologyHealthStatus.Healthy).Subtitle("Public ingress"))
            .Node("service", "Order Service", n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Warning).Subtitle("Application tier"))
            .Node("database", "Orders DB", n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy).Subtitle("Primary writer"))
            .NodePort("gateway", "https", TopologyEdgePort.Bottom, 0.34, "HTTPS")
            .NodePort("service", "grpc-in", TopologyEdgePort.Top, 0.28, "gRPC in")
            .NodePort("service", "sql-out", TopologyEdgePort.Bottom, 0.72, "SQL out")
            .NodePort("database", "writer", TopologyEdgePort.Top, 0.62, "Writer")
            .NodeDetail("service", "Region", "West Europe", TopologyHealthStatus.Healthy)
            .NodeDetail("service", "P95", "84 ms", TopologyHealthStatus.Warning)
            .NodeDetail("database", "Role", "Primary", TopologyHealthStatus.Healthy)
            .Edge("gateway-service", "gateway", "service", "Requests", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("gateway-service", e => e.SourcePortId("https").TargetPortId("grpc-in"))
            .EdgeStroke("gateway-service", width: 3.4, opacity: 0.82, dashPattern: new[] { 10.0, 3.0 })
            .UpdateEdge("gateway-service", e => e.SourceMarker(TopologyMarkerKind.Circle).TargetMarker(TopologyMarkerKind.Arrow))
            .UpdateEdge("gateway-service", e => e.SourceLabel("443").TargetLabel("gRPC"))
            .UpdateEdge("gateway-service", e => e.PreferredLength(190).MinimumRankSpan(1).RoutingPriority(20))
            .Edge("service-database", "service", "database", "Queries", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("service-database", e => e.SourcePortId("sql-out").TargetPortId("writer"))
            .EdgeStroke("service-database", width: 3.8, opacity: 0.74, dashPattern: new[] { 7.0, 3.0, 2.0, 3.0 })
            .UpdateEdge("service-database", e => e.SourceMarker(TopologyMarkerKind.Diamond).TargetMarker(TopologyMarkerKind.Arrow))
            .UpdateEdge("service-database", e => e.SourceLabel("SQL").TargetLabel("5432"))
            .UpdateEdge("service-database", e => e.PreferredLength(220).MinimumRankSpan(2).RoutingPriority(30))
            .Accessibility(accessibility => accessibility.TextAlternative("Application delivery topology", "Gateway, service, and database request path with health and endpoint details.", "en"));

        var artifact = chart.ToVisualArtifact();
        var render = new VisualArtifactRenderOptions {
            Topology = new TopologyRenderOptions { IncludeLegend = false, IncludeEndpointLabels = true }.ApplyLayoutPreset(TopologyLayoutPreset.Presentation),
            Raster = new RasterImageOptions { Dpi = 144 }
        };
        var watermark = VisualWatermark.FromText("ARCHITECTURE PREVIEW");
        watermark.Anchor = VisualCanvasAnchor.Center;
        watermark.RotationDegrees = -24;
        watermark.Opacity = 0.075;
        watermark.FontSize = 34;
        watermark.Scale = 1.2;
        artifact.Watermarks(render, watermark);

        artifact.Save(Path.Combine(target, "advanced-topology.svg"), render);
        artifact.Save(Path.Combine(target, "advanced-topology.html"), render);
        artifact.Save(Path.Combine(target, "advanced-topology.png"), render);

        var diagnostic = new VisualArtifactRenderOptions {
            Topology = render.Topology!.Clone()
        };
        diagnostic.Topology.IncludeLayoutDiagnosticOverlay = true;
        chart.ToVisualArtifact().Watermarks(diagnostic, watermark)
            .Save(Path.Combine(target, "advanced-topology-diagnostics.svg"), diagnostic);
    }
}
