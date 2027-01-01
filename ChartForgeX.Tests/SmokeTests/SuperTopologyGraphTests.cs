using System;
using System.Linq;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void SuperTopologyBridgeMapsTopologyToGraphExplorerContract() {
        var topology = new TopologyChart()
            .Id("super-topology")
            .Title("Super Topology")
            .Subtitle("Topology projected into graph exploration")
            .LayoutMode(TopologyLayoutMode.Manual)
            .Group("core", "Core", 20, 20, 280, 180, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Warning).Subtitle("Primary services").IconId("common:service"))
            .Group("edge", "Edge", 360, 20, 280, 180, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Healthy))
            .Node("api", "API", 64, 82, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).GroupId("core").Subtitle("Public API").Symbol("API").IconId("common:service"))
            .Node("db", "Database", 180, 84, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning).GroupId("core").Subtitle("SQL").Symbol("SQL"))
            .Node("cdn", "CDN", 440, 92, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Network).Status(TopologyHealthStatus.Healthy).GroupId("edge").Subtitle("Ingress").Symbol("NET"))
            .Edge("cdn-api", "cdn", "api", "routes", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved))
            .Edge("api-db", "api", "db", "queries", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("32 ms"));
        topology.UpdateNode("api", n => n.Color(ChartColor.FromHex("#0F766E"))).UpdateNode("api", n => n.BackgroundColor(ChartColor.FromHex("#CCFBF1"))).UpdateEdge("cdn-api", e => e.Color(ChartColor.FromHex("#7C3AED"))).UpdateEdge("cdn-api", e => e.Emphasis(TopologyEdgeEmphasis.Strong));
        topology.Nodes[0].Metadata["owner"] = "identity";
        topology.Nodes[1].Metrics["latency"] = "32";
        topology.Edges[1].Metrics["transport"] = "tcp";

        var scene = topology.ToGraphScene(options => options.EnableManipulation = true);
        scene.Validate();

        Assert(scene.Id == "super-topology" && scene.Title == "Super Topology" && scene.Subtitle == "Topology projected into graph exploration", "Topology graph bridge should preserve chart identity and title metadata.");
        Assert(scene.Options.HasFeature(GraphSceneFeatures.RuntimePhysics) && scene.Options.HasFeature(GraphSceneFeatures.Manipulation), "Super topology bridge should apply large-graph defaults and opt-in manipulation features.");
        Assert(scene.Options.Cluster.Mode == GraphClusterMode.Hybrid && scene.Options.Cluster.Adaptive, "Super topology bridge should use hybrid adaptive clustering so explicit topology groups and runtime summaries can coexist.");
        Assert(scene.Options.Manipulation.CanAddNodes && scene.Options.Manipulation.CanEditEdges && scene.Options.Manipulation.CanPersistPositions, "Super topology manipulation should advertise reusable edit and persisted-position capabilities.");
        Assert(scene.Nodes.Count == 3 && scene.Edges.Count == 2 && scene.Clusters.Count == 2, "Topology graph bridge should map topology nodes, edges, and groups into graph nodes, edges, and clusters.");
        Assert(scene.Nodes[0].ClusterId == "core" && scene.Clusters[0].NodeIds.Count == 2, "Topology groups should seed graph cluster membership.");
        Assert(scene.Nodes[0].Metadata["topology.meta.owner"] == "identity" && scene.Nodes[1].Metadata["topology.metric.latency"] == "32", "Topology graph nodes should carry source metadata and metrics for inspectors.");
        Assert(scene.Edges[0].Shape == GraphEdgeShape.Curve && scene.Edges[0].Directed, "Topology graph edges should preserve curved directed relationship hints.");
        Assert(scene.Edges[1].Shape == GraphEdgeShape.Polyline && scene.Edges[1].RoutePoints.Count >= 4, "Topology graph bridge should preserve orthogonal route geometry as reusable graph route points.");
        Assert(Math.Abs(scene.Edges[1].RoutePoints[0].X - (topology.Nodes[0].X + topology.Nodes[0].Width)) < 0.01, "Topology graph bridge should align prepared route endpoints to the visible card boundary.");
        var warning = topology.Theme.Resolve(topology.ThemeMode).Status.Medium.Fill.ToCss();
        Assert(scene.Nodes[0].Style.BackgroundColor == "#CCFBF1" && scene.Nodes[0].Style.BorderColor == "#0F766E" && scene.Nodes[1].Style.BorderColor == warning && scene.Edges[0].Style.Color == "#7C3AED" && scene.Edges[0].Style.Width.HasValue, "Topology graph bridge should map explicit, status-derived, and emphasis topology styles into reusable GraphScene styling, not only metadata.");
        Assert(scene.Edges[1].Metadata["topology.metric.transport"] == "tcp" && scene.Edges[1].Metadata["topology.secondaryLabel"] == "32 ms" && scene.Edges[1].Metadata["topology.routePointCount"] == scene.Edges[1].RoutePoints.Count.ToString(), "Topology graph edges should carry topology metrics, secondary labels, and route diagnostics.");
        Assert(scene.Nodes[0].HasExplicitPosition && scene.Nodes[0].Fixed, "Manual topology coordinates should seed fixed graph positions for deterministic opening layouts.");

        var html = topology.ToGraphExplorerHtmlFragment(
            configureScene: options => options.EnableManipulation = true,
            configureHtml: options => options.RenderBackend = HtmlGraphRenderBackend.Canvas);
        Assert(html.Contains("data-cfx-graph-id=\"super-topology\"", StringComparison.Ordinal), "Topology graph explorer output should expose the original topology id.");
        Assert(html.Contains("data-cfx-graph-renderer=\"canvas\"", StringComparison.Ordinal), "Topology graph explorer output should allow Canvas large-scene rendering.");
        Assert(html.Contains("data-cfx-graph-cluster-mode=\"Hybrid\"", StringComparison.Ordinal) && html.Contains("data-cfx-graph-cluster-adaptive=\"true\"", StringComparison.Ordinal), "Topology graph explorer output should expose hybrid adaptive clustering policy.");
        html = CompactAssetSources.Expand(html);
        Assert(html.Contains("data-cfx-graph-manipulation=\"true\"", StringComparison.Ordinal) && html.Contains("persistPositions", StringComparison.Ordinal), "Topology graph explorer output should expose opt-in manipulation capabilities.");
        Assert(html.Contains("clustering: {", StringComparison.Ordinal) && html.Contains("minimumClusterSize", StringComparison.Ordinal) && html.Contains("data-cfx-graph-cluster-count", StringComparison.Ordinal), "Topology graph JSON export should preserve clustering policy and runtime cluster state.");
        Assert(html.Contains("manipulation: {", StringComparison.Ordinal) && html.Contains("data-cfx-graph-manipulation-capabilities", StringComparison.Ordinal), "Topology graph JSON export should preserve opt-in manipulation capability policy.");
        Assert(html.Contains("data-node-id=\"api\"", StringComparison.Ordinal) && html.Contains("data-node-cluster=\"core\"", StringComparison.Ordinal), "Topology graph explorer output should render topology nodes with cluster metadata.");
        Assert(html.Contains("data-node-background-color=\"#CCFBF1\"", StringComparison.Ordinal) && html.Contains("data-node-border-color=\"#0F766E\"", StringComparison.Ordinal) && html.Contains("--cfx-node-stroke:#0F766E", StringComparison.Ordinal) && html.Contains("data-edge-color=\"#7C3AED\"", StringComparison.Ordinal) && html.Contains("data-edge-width=", StringComparison.Ordinal) && html.Contains("data-edge-route-points=", StringComparison.Ordinal), "Topology graph explorer output should serialize topology style and route hints for SVG, Canvas, PNG, and export paths without hiding selected-node feedback.");

        var noClusterScene = topology.ToGraphScene(options => options.IncludeGroupsAsClusters = false);
        noClusterScene.Validate();
        Assert(noClusterScene.Clusters.Count == 0 && noClusterScene.GetEffectiveClusters().Count == 0 && noClusterScene.Nodes.All(node => string.IsNullOrWhiteSpace(node.ClusterId)), "Topology graph bridge should not assign dangling cluster ids or derive replacement clusters when group cluster rendering is disabled.");

        var leanManipulation = topology.ToGraphScene(options => {
            options.SuperTopologyDefaults = false;
            options.EnableManipulation = true;
        });
        leanManipulation.Validate();
        Assert(leanManipulation.Options.HasFeature(GraphSceneFeatures.IncrementalUpdates) && leanManipulation.Options.HasFeature(GraphSceneFeatures.Manipulation) && leanManipulation.Options.Manipulation.CanAddNodes && leanManipulation.Options.Manipulation.CanEditEdges && leanManipulation.Options.Manipulation.CanPersistPositions, "Topology graph bridge should honor valid opt-in manipulation even when large-topology defaults are disabled.");

        var anchored = new TopologyChart()
            .Id("hidden-anchor")
            .Node("source", "Source", 20, 20, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("anchor", "Anchor", 140, 20, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Network).Status(TopologyHealthStatus.Unknown))
            .Node("target", "Target", 260, 20, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy))
            .Edge("source-anchor", "source", "anchor", "route", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy))
            .Edge("anchor-target", "anchor", "target", "route", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional));
        anchored.UpdateNode("anchor", n => n.DisplayMode(TopologyNodeDisplayMode.Hidden).Badge((string?)null));
        var anchoredScene = anchored.ToGraphScene();
        Assert(anchoredScene.Nodes.Single(node => node.Id == "anchor").Hidden && anchoredScene.Edges.Single(edge => edge.Id == "anchor-target").SourceArrow && anchoredScene.Edges.Single(edge => edge.Id == "anchor-target").TargetArrow, "Topology graph bridge should preserve hidden routing anchors and bidirectional edge markers.");
        var anchoredHtml = CompactAssetSources.Expand(anchored.ToGraphExplorerHtmlFragment());
        Assert(anchoredHtml.Contains("data-node-id=\"anchor\"", StringComparison.Ordinal) && anchoredHtml.Contains("data-node-hidden=\"true\"", StringComparison.Ordinal) && anchoredHtml.Contains("endpointVisible(edgeVisualNode", StringComparison.Ordinal) && anchoredHtml.Contains("endpointAvailable(attr(edge, 'data-source-node-id'))", StringComparison.Ordinal) && anchoredHtml.Contains("data-edge-source-arrow=\"true\"", StringComparison.Ordinal), "Graph explorer output should keep hidden topology anchors available for Canvas, PNG, overview, and filter routing without drawing visible node marks.");

        var dashedTopology = new TopologyChart()
            .Id("dash-parity")
            .Node("api", "API", 20, 40, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("db", "DB", 160, 40, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy))
            .Node("queue", "Queue", 300, 40, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Queue).Status(TopologyHealthStatus.Healthy))
            .Edge("api-db", "api", "db", "warning", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning))
            .Edge("db-queue", "db", "queue", "dotted", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy))
            .Edge("queue-api", "queue", "api", "muted", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning));
        dashedTopology.UpdateEdge("db-queue", e => e.LineStyle(TopologyEdgeLineStyle.Dotted));
        dashedTopology.Edges[1].SecondaryLabel = "queue 7";
        dashedTopology.Edges[1].TertiaryLabel = "3m ago";
        dashedTopology.Edges[2].IsMuted = true;
        var dashedScene = dashedTopology.ToGraphScene();
        Assert(dashedScene.Edges.Single(edge => edge.Id == "api-db").Style.DashPattern == "8 5" && dashedScene.Edges.Single(edge => edge.Id == "db-queue").Style.DashPattern == "2 5", "Topology graph bridge should preserve auto status dashes and explicit dotted edge patterns.");
        var dashedColors = dashedTopology.Theme.Resolve(dashedTopology.ThemeMode);
        Assert(dashedScene.Edges.Single(edge => edge.Id == "api-db").Style.Color == dashedColors.Status.Medium.Fill.ToCss() && dashedScene.Edges.Single(edge => edge.Id == "queue-api").Style.Color == dashedColors.Border.ToCss(), "Topology graph bridge should preserve status-derived edge colors and use the shared theme border for muted edges.");
        Assert(!dashedScene.Edges.Single(edge => edge.Id == "queue-api").Dashed && dashedScene.Edges.Single(edge => edge.Id == "db-queue").Label == "dotted / queue 7 / 3m ago", "Topology graph bridge should keep muted auto-dash edges solid while preserving secondary and tertiary edge facts by default.");
        var compactLabels = dashedTopology.ToGraphScene(options => options.IncludeEdgeDetailInLabels = false);
        Assert(compactLabels.Edges.Single(edge => edge.Id == "db-queue").Label == "dotted", "Topology graph consumers should be able to opt into compact primary-only edge labels when their surface keeps detail in an inspector.");
        var dashedHtml = CompactAssetSources.Expand(dashedTopology.ToGraphExplorerHtmlFragment());
        Assert(dashedHtml.Contains("data-edge-dash-pattern=\"8 5\"", StringComparison.Ordinal) && dashedHtml.Contains("data-edge-dash-pattern=\"2 5\"", StringComparison.Ordinal) && dashedHtml.Contains("stroke-dasharray:2 5", StringComparison.Ordinal) && dashedHtml.Contains("dashPattern: dashPattern(attr(el, 'data-edge-dash-pattern'), [8, 6])", StringComparison.Ordinal), "Graph explorer output should carry topology dash patterns into SVG and Canvas/PNG rendering state.");

        dashedTopology.UpdateEdge("db-queue", e => e.Emphasis(TopologyEdgeEmphasis.Subtle));
        var subtleScene = dashedTopology.ToGraphScene();
        Assert(subtleScene.Edges.Single(edge => edge.Id == "db-queue").Style.Width == 1.05 && subtleScene.Edges.Single(edge => edge.Id == "db-queue").Weight == 0.7, "Topology graph bridge should keep subtle topology edges visually thinner than normal graph edges while preserving low runtime force weight.");

        var duplicateEdges = new TopologyChart()
            .Id("duplicate-edge-parity")
            .Node("a", "A", 20, 40, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("b", "B", 160, 40, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy))
            .Node("c", "C", 300, 40, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Queue).Status(TopologyHealthStatus.Healthy))
            .Edge("duplicate-link", "a", "b", "primary", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy))
            .Edge("duplicate-link", "b", "c", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).SecondaryLabel("secondary only"));
        var duplicateScene = duplicateEdges.ToGraphScene();
        duplicateScene.Validate();
        Assert(duplicateScene.Edges.Select(edge => edge.Id).Distinct(StringComparer.Ordinal).Count() == 2 && duplicateScene.Edges.Single(edge => edge.SourceNodeId == "b").Label == "secondary only", "Topology graph bridge should generate unique graph ids for duplicate topology edge ids and keep secondary-only labels visible.");

        var autoOrigin = new TopologyChart()
            .LayoutMode(TopologyLayoutMode.Manual)
            .Node("auto", "Auto", nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("origin", "Origin", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy));
        autoOrigin.Nodes.Single(node => node.Id == "auto").X = 220;
        autoOrigin.Nodes.Single(node => node.Id == "auto").Y = 80;
        var autoOriginScene = autoOrigin.ToGraphScene();
        Assert(autoOriginScene.Nodes.Single(node => node.Id == "auto").Fixed && autoOriginScene.Nodes.Single(node => node.Id == "auto").HasExplicitPosition && autoOriginScene.Nodes.Single(node => node.Id == "origin").Fixed && autoOriginScene.Nodes.Single(node => node.Id == "origin").HasExplicitPosition, "Topology graph bridge should preserve explicit coordinate mutations after automatic placement while preserving explicit manual origin nodes.");

        var freeAutoOrigin = new TopologyChart()
            .LayoutMode(TopologyLayoutMode.Manual)
            .Node("auto", "Auto", nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("free-target", "Free target", nodeOptions => nodeOptions.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy))
            .Edge("free-route", "auto", "free-target", "free", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal));
        var freeAutoOriginScene = freeAutoOrigin.ToGraphScene();
        Assert(!freeAutoOriginScene.Nodes.Single(node => node.Id == "auto").Fixed && !freeAutoOriginScene.Nodes.Single(node => node.Id == "auto").HasExplicitPosition, "Topology graph bridge should not pin untouched automatic placeholder coordinates at the origin.");
        Assert(freeAutoOriginScene.Edges.Single(edge => edge.Id == "free-route").RoutePoints.Count == 0 && freeAutoOriginScene.Edges.Single(edge => edge.Id == "free-route").Shape == GraphEdgeShape.Polyline, "Topology graph bridge should not emit prepared route points when generated node positions will use a different coordinate space.");

        var curvedWaypoint = new TopologyChart()
            .LayoutMode(TopologyLayoutMode.Manual)
            .Node("left", "Left", 20, 40, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("right", "Right", 260, 40, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy))
            .Edge("curved-route", "left", "right", "manual", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved))
            .EdgeWaypoints("curved-route", new ChartForgeX.Primitives.ChartPoint(130, 20), new ChartForgeX.Primitives.ChartPoint(170, 120));
        var curvedWaypointEdge = curvedWaypoint.ToGraphScene().Edges.Single(edge => edge.Id == "curved-route");
        Assert(curvedWaypointEdge.Shape == GraphEdgeShape.Polyline && curvedWaypointEdge.RoutePoints.Count >= 4, "Topology graph bridge should preserve caller-specified manual waypoints even when the edge routing remains curved.");

        var friendlyIds = new TopologyChart()
            .Id("app map")
            .Group("core services", "Core Services", 0, 0, 240, 160, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Healthy))
            .Node("app server", "App Server", 40, 50, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).GroupId("core services"))
            .Node("sql db", "SQL DB", 160, 50, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning).GroupId("core services"))
            .Edge("app link", "app server", "sql db", "queries", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward));
        var friendlyScene = friendlyIds.ToGraphScene();
        friendlyScene.Validate();
        Assert(friendlyScene.Id == "app-map" && friendlyScene.Nodes.Any(node => node.Id == "app-server" && node.Metadata["topology.id"] == "app server") && friendlyScene.Clusters.Any(cluster => cluster.Id == "core-services" && cluster.Metadata["topology.id"] == "core services"), "Topology graph bridge should normalize friendly topology ids while preserving original ids in metadata.");
        Assert(friendlyScene.Edges.Single(edge => edge.Metadata["topology.id"] == "app link").SourceNodeId == "app-server" && friendlyScene.Edges.Single(edge => edge.Metadata["topology.id"] == "app link").TargetNodeId == "sql-db", "Topology graph bridge should rewrite edge references to normalized node ids.");

        var emptyGroupScene = new TopologyChart().Group("empty", "Empty", 0, 0, 120, 80, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Unknown)).ToGraphScene();
        Assert(emptyGroupScene.Clusters.Count == 0, "Topology graph bridge should skip empty topology groups instead of rendering unrelated memberless cluster badges.");
        TopologyGraphExplorerScalesFromCardsToClusteredOverviews();
    }

    private static void TopologyGraphExplorerScalesFromCardsToClusteredOverviews() {
        var small = new TopologyChart()
            .Id("relationship-overview")
            .Title("Relationship overview")
            .LayoutMode(TopologyLayoutMode.RelationshipRadial)
            .Node("a", "alpha.example", nodeOptions => nodeOptions.Icon("microsoft-ad:domain").Status(TopologyHealthStatus.Healthy).Subtitle("Domain").Width(180).Height(72))
            .Node("b", "beta.example", nodeOptions => nodeOptions.Icon("microsoft-ad:domain").Status(TopologyHealthStatus.Warning).Subtitle("Domain").Width(180).Height(72))
            .Node("c", "gamma.example", nodeOptions => nodeOptions.Kind(TopologyNodeKind.Namespace).Status(TopologyHealthStatus.Critical).Subtitle("Domain").Width(180).Height(72).Symbol("AD"))
            .Node("d", "KERBEROS.MICROSOFTONLINE.COM😀", nodeOptions => nodeOptions.Kind(TopologyNodeKind.Namespace).Status(TopologyHealthStatus.Unknown).Subtitle("Domain").Width(180).Height(72).Symbol("AD"))
            .Edge("a-b", "a", "b", "Forest · Bidirectional", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Trust).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional))
            .Edge("a-c", "a", "c", "External · Outbound", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Trust).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward));
        small.UpdateNode("a", n => n.DisplayMode(TopologyNodeDisplayMode.Card).Badge((string?)null))
            .UpdateNode("b", n => n.DisplayMode(TopologyNodeDisplayMode.Card).Badge((string?)null));

        var smallScene = small.ToGraphScene();
        Assert(smallScene.Nodes.All(node => node.HasExplicitPosition && !node.Fixed), "Prepared topology layouts should seed stable opening coordinates while keeping interactive nodes movable.");
        Assert(smallScene.Nodes.All(node => node.Style.LabelColor == null), "Card topology titles should follow the active explorer theme instead of pinning an accent color that may become unreadable after a theme change.");
        Assert(!smallScene.Options.Physics.Stabilization.Enabled, "Prepared topology layouts should remain stable on load until the user explicitly starts browser stabilization.");
        Assert(small.ToGraphScene(options => options.StabilizePreparedLayoutOnLoad = true).Options.Physics.Stabilization.Enabled, "Topology callers should be able to opt into immediate browser stabilization for prepared layouts.");
        Assert(smallScene.Options.LevelOfDetail.DetailScaleThreshold <= 0.72, "Small relationship maps should preserve card subtitles at fitted overview scales instead of hiding the context that explains each object.");
        var radialRoot = smallScene.Nodes.Single(node => node.Id == "a");
        Assert(smallScene.Nodes.Where(node => node.Id != radialRoot.Id).All(node => !CardBoundsOverlap(radialRoot, node, 12)), "Relationship-radial layouts should use card dimensions to leave inspectable space between the root and first-hop relationships.");
        Assert(smallScene.Nodes.All(node => node.Shape == GraphNodeShape.Box && node.Size > 60 && node.Metadata["topology.card"] == "true"), "Card topology nodes should preserve their requested width and explicit card semantics instead of collapsing to tiny blank rectangles.");
        Assert(smallScene.Metadata["topology.preparedLayoutSeeded"] == "true", "Topology graph projection should expose when deterministic source layout seeded the explorer.");
        var embedded = small.ToGraphExplorerHtml(
            configureHtml: options => {
                options.IncludeHeader = false;
                options.IncludeSearch = false;
                options.IncludeFilters = false;
                options.FillAvailableHeight = true;
            });
        Assert(embedded.Contains("cfx-graph-shell-embedded", StringComparison.Ordinal) && embedded.Contains("cfx-graph-fill-available", StringComparison.Ordinal), "Embedded graph pages should fill the host viewport without internal page padding or scrollbars.");
        Assert(!embedded.Contains("data-cfx-role=\"graph-header\"", StringComparison.Ordinal) && !embedded.Contains("data-cfx-role=\"graph-search\"", StringComparison.Ordinal), "Embedded graph pages should allow the host to own the title, search, and filters without duplicate controls.");
        Assert(embedded.Contains("data-cfx-role=\"graph-announcer\"", StringComparison.Ordinal), "Embedded graph pages should retain accessible navigation announcements when the host owns the visible header.");
        Assert(embedded.Contains("height=\"72\" rx=\"10\"", StringComparison.Ordinal) && embedded.Contains("data-node-card=\"true\"", StringComparison.Ordinal) && embedded.Contains("cfx-graph-node-card-label", StringComparison.Ordinal), "Explicit topology cards should render as readable cards with internal labels across the explorer surface.");
        Assert(embedded.Contains("data-cfx-full-label=\"KERBEROS.MICROSOFTONLINE.COM&#128512;\"", StringComparison.Ordinal) && System.Text.RegularExpressions.Regex.IsMatch(embedded, ">KERBEROS\\.[A-Z.]*…</text>") && !embedded.Contains("�", StringComparison.Ordinal), "Topology cards should retain the full label as metadata while fitting a Unicode-safe visible label inside the card.");
        Assert(embedded.Contains("data-edge-source-arrow=\"true\"", StringComparison.Ordinal) && embedded.Contains("data-edge-target-arrow=\"true\"", StringComparison.Ordinal), "Bidirectional relationships should preserve both arrowheads in the explorer contract.");
        var externalLabel = ExtractGraphEdgeLabelPoint(embedded, "a-c");
        Assert(!EdgeLabelBoundsOverlapCard(externalLabel, "External · Outbound", smallScene.Nodes.Single(node => node.Id == "a")) && !EdgeLabelBoundsOverlapCard(externalLabel, "External · Outbound", smallScene.Nodes.Single(node => node.Id == "c")), "Relationship labels should move away from endpoint cards when their readable bounds would overlap a node.");
        Assert(CompactAssetSources.Expand(embedded).Contains("graphReadableNodeColors", StringComparison.Ordinal) && embedded.Contains("--cfx-node-label-halo", StringComparison.Ordinal) && embedded.Contains("--cfx-node-secondary-adaptive", StringComparison.Ordinal), "Node card typography should derive readable primary, secondary, and halo colors from each node surface across light and dark themes.");
        Assert(CompactAssetSources.Expand(embedded).Contains("graphOverviewMinimumItems", StringComparison.Ordinal) && embedded.Contains("cfx-graph-overview-unneeded", StringComparison.Ordinal), "Compact relationship maps should suppress an unnecessary overview overlay while dense expanded graphs retain it.");

        var medium = BuildScaleTopology("medium", 40).ToGraphScene();
        var large = BuildScaleTopology("large", 120).ToGraphScene();
        Assert(medium.Nodes.Count == 40 && medium.Nodes.All(node => node.HasExplicitPosition), "Medium topologies should open from deterministic prepared coordinates.");
        Assert(medium.Options.Cluster.CollapseOnLoad && medium.GetEffectiveClusters().Count == 5 && medium.GetEffectiveClusters().All(cluster => cluster.Collapsed), "Medium grouped topologies should open as readable site summaries that users can expand for controller details.");
        Assert(medium.Options.LevelOfDetail.HideEdgeLabelsThreshold == 32, "Dense topology overviews should hide repetitive relationship labels while preserving them for focus, selection, and inspection.");
        var mediumHtml = CompactAssetSources.Expand(BuildScaleTopology("medium-html", 40).ToGraphExplorerHtmlFragment());
        Assert(mediumHtml.Contains("data-cfx-status=\"healthy\"", StringComparison.Ordinal) && mediumHtml.Contains("graphClusterColors", StringComparison.Ordinal) && mediumHtml.Contains("graphPatchClusterStatus", StringComparison.Ordinal), "Collapsed topology group summaries should carry health through SVG, Canvas, WebGL, overview, export, and runtime patch rendering.");
        Assert(mediumHtml.Contains("data-cluster-node-count=\"8\"", StringComparison.Ordinal) && mediumHtml.Contains(">8 objects</text>", StringComparison.Ordinal) && mediumHtml.Contains("if (!visible(item)) return false", StringComparison.Ordinal) && mediumHtml.Contains("graphItemAccessible(root, item)", StringComparison.Ordinal), "Collapsed topology groups should show their object counts and keep visible cross-site routes keyboard reachable while hidden member relationships remain inaccessible.");
        Assert(mediumHtml.Contains("role === 'graph-cluster' && attr(item, 'data-cluster-collapsed') === 'true'", StringComparison.Ordinal) && mediumHtml.Contains("toggleGraphCluster(root, attr(item, 'data-cluster-id'))", StringComparison.Ordinal) && mediumHtml.Contains("reheatPhysics(root, 'cluster-drill', { rebuild: true, fit: true })", StringComparison.Ordinal) && mediumHtml.Contains("fitViewport(root);", StringComparison.Ordinal), "Cluster summaries should support keyboard drill-down, resolve visible-card collisions, and refit the investigation scope after stabilization.");
        Assert(large.Nodes.Count == 120 && large.Options.LevelOfDetail.ClusterNodeThreshold <= 120 && large.Options.LevelOfDetail.HideEdgeLabelsThreshold <= 120, "Large topologies should activate reusable clustering and semantic label reduction at 100-plus objects.");
        Assert(large.Options.Cluster.CollapseOnLoad && large.GetEffectiveClusters().Count == 5, "Large grouped topologies should start from aggregate summaries instead of a wall of unlabeled cards.");
        Assert(large.Options.LevelOfDetail.CanvasPreferredNodeThreshold > large.Nodes.Count, "Hundred-node topology views should retain rich SVG interaction until the shared Canvas threshold is reached.");
        var callerThreshold = BuildScaleTopology("caller-threshold", 40).ToGraphScene(options => options.DenseEdgeLabelThreshold = 500);
        Assert(callerThreshold.Options.LevelOfDetail.HideEdgeLabelsThreshold == 500, "An explicit dense-edge threshold should replace the preset so callers can retain labels beyond the topology default.");

        var movablePrepared = new TopologyChart()
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Node("left", "Left", nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("right", "Right", nodeOptions => nodeOptions.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy))
            .Edge("route", "left", "right", "route", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal));
        movablePrepared.EdgeWaypoints("route", new ChartForgeX.Primitives.ChartPoint(150, 60), new ChartForgeX.Primitives.ChartPoint(210, 140));
        Assert(movablePrepared.ToGraphScene().Edges.Single().RoutePoints.Count == 0, "Movable prepared nodes should not retain absolute intermediate route bends that become stale after dragging or stabilization.");
        Assert(movablePrepared.ToGraphScene(options => options.FixPreparedLayout = true).Edges.Single().RoutePoints.Count >= 2, "Fixed prepared layouts should retain deterministic route geometry.");

        var hiddenPack = new TopologyIconPack("hidden", "Hidden")
            .Icon(new TopologyIconDefinition("hidden", "marker", "Marker", TopologyNodeKind.Service) { DisplayMode = TopologyNodeDisplayMode.Hidden });
        var hiddenCatalog = new TopologyIconCatalog().Pack(hiddenPack);
        var hiddenTopology = new TopologyChart()
            .Node("hidden", "Hidden", nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Unknown));
        hiddenTopology.Nodes.Single().IconId = "hidden:marker";
        var hiddenScene = hiddenTopology.ToGraphScene(options => options.IconCatalog = hiddenCatalog);
        Assert(hiddenScene.Nodes.Single().Hidden, "A catalog icon's effective hidden display mode should hide the projected graph node even when the source node has no display override.");

        var genericBox = new GraphScene("generic-box", "Generic box");
        genericBox.Nodes.Add(new GraphSceneNode { Id = "box", Label = "Large generic box", Shape = GraphNodeShape.Box, Size = 60 });
        var genericBoxHtml = CompactAssetSources.Expand(genericBox.ToGraphExplorerHtmlFragment());
        Assert(genericBoxHtml.Contains("height=\"126\" rx=\"6\"", StringComparison.Ordinal) && genericBoxHtml.Contains("data-node-card=\"false\"", StringComparison.Ordinal), "Generic large box nodes should retain their public half-size geometry instead of implicitly becoming topology cards.");
        Assert(genericBoxHtml.Contains("rx: node.shape === 'square' ? 4 : node.card ? 10 : 6", StringComparison.Ordinal), "Accelerated and exported SVG should preserve the ordinary box radius while reserving the larger radius for cards.");
    }

    private static TopologyChart BuildScaleTopology(string id, int nodeCount) {
        var chart = new TopologyChart().Id(id).LayoutMode(TopologyLayoutMode.ForceDirected);
        for (var site = 0; site < 5; site++) chart.Group("site-" + site, "Site " + site, 0, 0, 320, 220, n => n.Status(TopologyHealthStatus.Healthy));
        for (var index = 0; index < nodeCount; index++) {
            chart.Node("node-" + index, "Node " + index, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("site-" + index % 5).Subtitle("Site " + index % 5).Width(164).Height(72));
            if (index > 0) chart.Edge("edge-" + index, "node-" + (index - 1), "node-" + index, "Replication", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward));
        }
        return chart;
    }

    private static bool CardBoundsOverlap(GraphSceneNode first, GraphSceneNode second, double gap) {
        var firstHalfWidth = first.Size * 1.45;
        var secondHalfWidth = second.Size * 1.45;
        var firstHalfHeight = Math.Min(first.Size * 1.05, 36);
        var secondHalfHeight = Math.Min(second.Size * 1.05, 36);
        return Math.Abs(first.X - second.X) < firstHalfWidth + secondHalfWidth + gap
            && Math.Abs(first.Y - second.Y) < firstHalfHeight + secondHalfHeight + gap;
    }

    private static bool EdgeLabelBoundsOverlapCard((double X, double Y) labelPoint, string label, GraphSceneNode node) {
        var labelHalfWidth = Math.Max(14, label.Length * 6.1 / 2 + 4);
        var nodeHalfWidth = node.Size * 1.45;
        var nodeHalfHeight = Math.Min(node.Size * 1.05, 36);
        return Math.Abs(labelPoint.X - node.X) < labelHalfWidth + nodeHalfWidth + 6
            && Math.Abs(labelPoint.Y - 4 - node.Y) < 10 + nodeHalfHeight + 6;
    }
}
