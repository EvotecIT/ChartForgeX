using System.Globalization;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;

internal static partial class TopologyVisualExamples {
    public static void WriteForceGraph(string target) {
        Directory.CreateDirectory(target);
        var artifacts = new List<VisualArtifact>();
        var options = new TopologyRenderOptions { IncludeLegend = true }
            .ForceGraphStyle()
            .Html(html => html.ForceGraphControls());
        WriteForceGraphArtifact(target, artifacts, "visual-force-relationship-graph", "Force Relationship Graph", "Moderately dense force-directed relationship graph with low-ink SVG/PNG defaults, HTML search, status/group filtering, zoom, pan, and on-demand edge labels.", BuildForceRelationshipGraph(), options);
        WriteForceGraphArtifact(target, artifacts, "visual-force-busy-relationship-graph", "Busy Force Relationship Graph", "Busy force-directed relationship graph using the relationship solver profile for degree-weighted hub mass, linear repulsion, overlap avoidance, HTML filtering, zoom, pan, and on-demand edge labels.", BuildBusyForceRelationshipGraph(), options);
        var radialOptions = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabels = true }
            .ForceGraphStyle()
            .Html(html => html.ForceGraphControls())
            .RelationshipRadialFocus("application-03", maxDepth: 2, maxFanout: 9);
        radialOptions.IncludeEdgeLabels = true;
        WriteForceGraphArtifact(target, artifacts, "visual-relationship-radial-ego-graph", "Relationship Radial Ego Graph", "Selected application relationship graph with the root in the center, direct conversations around it, second-hop conversations farther out, and capped expansion for large networks.", BuildRelationshipRadialEgoGraph(), radialOptions);
        var largeRadialOptions = new TopologyRenderOptions { IncludeLegend = false }
            .ForceGraphStyle()
            .Html(html => html.ForceGraphControls())
            .RelationshipRadialFocus("app-root", maxDepth: 2, maxFanout: 40);
        WriteForceGraphArtifact(target, artifacts, "visual-relationship-radial-500-ego-graph", "Relationship Radial 500 Ego Graph", "Large 500-node relationship ego graph: all nodes remain present as dots, first-hop conversations spread around the root, second-hop conversations fan out farther, and HTML focus reveals labels on demand.", BuildLargeRelationshipRadialEgoGraph(), largeRadialOptions);
        WriteManifest(target, artifacts);
        WriteCoverageIndex(target, artifacts);
    }

    private static void WriteForceGraphArtifact(string target, List<VisualArtifact> artifacts, string name, string title, string description, TopologyChart chart, TopologyRenderOptions options) {
        Console.WriteLine("Writing " + name + ".svg");
        chart.Save(Path.Combine(target, name + ".svg"), options);
        Console.WriteLine("Writing " + name + ".html");
        chart.SaveInteractiveHtml(Path.Combine(target, name + ".html"), options);
        Console.WriteLine("Writing " + name + ".png");
        chart.Save(Path.Combine(target, name + ".png"), options);
        artifacts.Add(new VisualArtifact(name, title, "topology", description));
    }

    private static TopologyChart BuildForceRelationshipGraph() {
        var chart = new TopologyChart()
            .Id("visual-force-relationship-graph")
            .Title("Force Relationship Graph")
            .Subtitle("Force-directed identity, endpoint, application, data, and owner relationships with graph-first static defaults and interactive HTML filtering.")
            .Viewport(new TopologyViewport(1280, 760, 28))
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Legend(TopologyLegend.Default()
                .NodeKind("Identity", TopologyNodeKind.Person, symbol: "ID")
                .NodeKind("Endpoint", TopologyNodeKind.Endpoint, symbol: "PC")
                .NodeKind("Application", TopologyNodeKind.Service, symbol: "APP")
                .NodeKind("Data", TopologyNodeKind.Database, symbol: "DB")
                .NodeKind("Owner", TopologyNodeKind.Team, symbol: "TM")
                .EdgeKind("Membership", TopologyEdgeKind.Membership)
                .EdgeKind("Dependency", TopologyEdgeKind.Dependency)
                .EdgeKind("Data flow", TopologyEdgeKind.DataFlow)
                .EdgeKind("Ownership", TopologyEdgeKind.Ownership));

        AddForceCluster(chart, "identity", "Identity", TopologyNodeKind.Person, 10, "#2563EB");
        AddForceCluster(chart, "endpoint", "Endpoints", TopologyNodeKind.Endpoint, 9, "#0891B2");
        AddForceCluster(chart, "application", "Applications", TopologyNodeKind.Service, 11, "#7C3AED");
        AddForceCluster(chart, "data", "Data", TopologyNodeKind.Database, 7, "#059669");
        AddForceCluster(chart, "owner", "Owners", TopologyNodeKind.Team, 6, "#EA580C");

        AddForceRing(chart, "identity", "endpoint", 9, TopologyEdgeKind.AuthenticationPath, "sign-in");
        AddForceRing(chart, "endpoint", "application", 11, TopologyEdgeKind.Dependency, "calls");
        AddForceRing(chart, "application", "data", 10, TopologyEdgeKind.DataFlow, "reads");
        AddForceRing(chart, "owner", "application", 8, TopologyEdgeKind.Ownership, "owns");
        AddForceRing(chart, "owner", "identity", 6, TopologyEdgeKind.Membership, "member");

        chart
            .Edge("force-critical-app-data", "application-03", "data-04", "critical dependency", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Bidirectional))
            .Edge("force-warning-id-app", "identity-07", "application-08", "privileged path", n => n.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward))
            .Edge("force-warning-endpoint-data", "endpoint-06", "data-01", "direct data path", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward))
            .Edge("force-owner-data", "owner-02", "data-06", "steward", n => n.Kind(TopologyEdgeKind.Ownership).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward))
            .UpdateEdge("force-critical-app-data", e => e.Emphasis(TopologyEdgeEmphasis.Strong))
            .UpdateEdge("force-warning-id-app", e => e.Emphasis(TopologyEdgeEmphasis.Strong))
            .UpdateEdge("force-warning-endpoint-data", e => e.Emphasis(TopologyEdgeEmphasis.Strong));

        return chart;
    }

    private static TopologyChart BuildBusyForceRelationshipGraph() {
        var chart = new TopologyChart()
            .Id("visual-force-busy-relationship-graph")
            .Title("Busy Force Relationship Graph")
            .Subtitle("Large identity, endpoint, application, data, network, control, and ownership relationship graph using degree-weighted force layout diagnostics.")
            .Viewport(new TopologyViewport(1800, 1120, 32))
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Legend(TopologyLegend.Default()
                .NodeKind("Identity", TopologyNodeKind.Person, symbol: "ID")
                .NodeKind("Endpoint", TopologyNodeKind.Endpoint, symbol: "PC")
                .NodeKind("Application", TopologyNodeKind.Service, symbol: "APP")
                .NodeKind("Data", TopologyNodeKind.Database, symbol: "DB")
                .NodeKind("Network", TopologyNodeKind.Network, symbol: "NET")
                .NodeKind("Control", TopologyNodeKind.Process, symbol: "CTL")
                .NodeKind("Owner", TopologyNodeKind.Team, symbol: "TM")
                .EdgeKind("Membership", TopologyEdgeKind.Membership)
                .EdgeKind("Dependency", TopologyEdgeKind.Dependency)
                .EdgeKind("Data flow", TopologyEdgeKind.DataFlow)
                .EdgeKind("Authentication", TopologyEdgeKind.AuthenticationPath)
                .EdgeKind("Ownership", TopologyEdgeKind.Ownership));

        AddForceCluster(chart, "identity", "Identity", TopologyNodeKind.Person, 24, "#2563EB");
        AddForceCluster(chart, "endpoint", "Endpoints", TopologyNodeKind.Endpoint, 22, "#0891B2");
        AddForceCluster(chart, "application", "Applications", TopologyNodeKind.Service, 28, "#7C3AED");
        AddForceCluster(chart, "data", "Data", TopologyNodeKind.Database, 20, "#059669");
        AddForceCluster(chart, "network", "Network", TopologyNodeKind.Network, 18, "#0F766E");
        AddForceCluster(chart, "control", "Controls", TopologyNodeKind.Process, 14, "#DC2626");
        AddForceCluster(chart, "owner", "Owners", TopologyNodeKind.Team, 16, "#EA580C");

        AddForceRing(chart, "identity", 24, "endpoint", 22, 42, TopologyEdgeKind.AuthenticationPath, "sign-in");
        AddForceRing(chart, "endpoint", 22, "application", 28, 54, TopologyEdgeKind.Dependency, "calls");
        AddForceRing(chart, "application", 28, "data", 20, 48, TopologyEdgeKind.DataFlow, "reads");
        AddForceRing(chart, "network", 18, "endpoint", 22, 28, TopologyEdgeKind.Link, "segment");
        AddForceRing(chart, "control", 14, "application", 28, 30, TopologyEdgeKind.Dependency, "policy");
        AddForceRing(chart, "owner", 16, "application", 28, 34, TopologyEdgeKind.Ownership, "owns");
        AddForceRing(chart, "owner", 16, "identity", 24, 24, TopologyEdgeKind.Membership, "member");
        AddForceRing(chart, "control", 14, "data", 20, 22, TopologyEdgeKind.DataFlow, "governs");

        chart
            .Edge("busy-critical-app-data", "application-03", "data-17", "critical dependency", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Bidirectional))
            .Edge("busy-warning-id-app", "identity-19", "application-08", "privileged path", n => n.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward))
            .Edge("busy-warning-endpoint-data", "endpoint-16", "data-01", "direct data path", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward))
            .Edge("busy-critical-control-network", "control-05", "network-12", "policy gap", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward))
            .Edge("busy-owner-data", "owner-11", "data-06", "steward", n => n.Kind(TopologyEdgeKind.Ownership).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward))
            .UpdateEdge("busy-critical-app-data", e => e.Emphasis(TopologyEdgeEmphasis.Strong))
            .UpdateEdge("busy-warning-id-app", e => e.Emphasis(TopologyEdgeEmphasis.Strong))
            .UpdateEdge("busy-warning-endpoint-data", e => e.Emphasis(TopologyEdgeEmphasis.Strong))
            .UpdateEdge("busy-critical-control-network", e => e.Emphasis(TopologyEdgeEmphasis.Strong));

        return chart;
    }

    private static TopologyChart BuildRelationshipRadialEgoGraph() {
        var chart = new TopologyChart()
            .Id("visual-relationship-radial-ego-graph")
            .Title("Relationship Radial Ego Graph")
            .Subtitle("Start from one application, show direct conversations in different directions, then push second-hop conversations farther away with capped expansion.")
            .Viewport(new TopologyViewport(1320, 820, 32))
            .LayoutMode(TopologyLayoutMode.RelationshipRadial)
            .Group("application", "Applications", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("root").Color(ChartColor.FromHex("#7C3AED")))
            .Group("identity", "Identity", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("users").Color(ChartColor.FromHex("#2563EB")))
            .Group("endpoint", "Endpoints", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("devices").Color(ChartColor.FromHex("#0891B2")))
            .Group("data", "Data", n => n.Status(TopologyHealthStatus.Warning).Subtitle("stores").Color(ChartColor.FromHex("#059669")))
            .Group("control", "Controls", n => n.Status(TopologyHealthStatus.Warning).Subtitle("policies").Color(ChartColor.FromHex("#DC2626")))
            .Group("owner", "Owners", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("teams").Color(ChartColor.FromHex("#EA580C")))
            .Node("application-03", "Payroll API", n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Warning).GroupId("application").Subtitle("root").Width(44).Height(44).Symbol("API").Color(ChartColor.FromHex("#7C3AED")))
            .Node("identity-admins", "Privileged users", n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Warning).GroupId("identity").Subtitle("sign-in").Width(34).Height(34).Symbol("ID").Color(ChartColor.FromHex("#2563EB")))
            .Node("endpoint-admin", "Admin workstation", n => n.Kind(TopologyNodeKind.Endpoint).Status(TopologyHealthStatus.Healthy).GroupId("endpoint").Subtitle("calls").Width(34).Height(34).Symbol("PC").Color(ChartColor.FromHex("#0891B2")))
            .Node("data-payroll", "Payroll DB", n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Critical).GroupId("data").Subtitle("reads").Width(34).Height(34).Symbol("DB").Color(ChartColor.FromHex("#059669")))
            .Node("control-mfa", "MFA policy", n => n.Kind(TopologyNodeKind.Process).Status(TopologyHealthStatus.Warning).GroupId("control").Subtitle("governs").Width(34).Height(34).Symbol("CTL").Color(ChartColor.FromHex("#DC2626")))
            .Node("owner-hr", "HR owners", n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Healthy).GroupId("owner").Subtitle("owns").Width(34).Height(34).Symbol("TM").Color(ChartColor.FromHex("#EA580C")))
            .Edge("radial-admins-api", "application-03", "identity-admins", "sign-in", n => n.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional))
            .Edge("radial-endpoint-api", "application-03", "endpoint-admin", "calls", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional))
            .Edge("radial-api-db", "application-03", "data-payroll", "reads", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward))
            .Edge("radial-policy-api", "application-03", "control-mfa", "governs", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward))
            .Edge("radial-owner-api", "application-03", "owner-hr", "owns", n => n.Kind(TopologyEdgeKind.Ownership).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward))
            .UpdateEdge("radial-api-db", e => e.Emphasis(TopologyEdgeEmphasis.Strong))
            .UpdateEdge("radial-admins-api", e => e.Emphasis(TopologyEdgeEmphasis.Strong));

        AddRadialSecondHop(chart, "identity-admins", "identity-breakglass", "Breakglass", TopologyNodeKind.Person, "identity", "member", "#2563EB");
        AddRadialSecondHop(chart, "identity-admins", "identity-service", "Service account", TopologyNodeKind.Person, "identity", "delegates", "#2563EB");
        AddRadialSecondHop(chart, "endpoint-admin", "endpoint-vpn", "VPN client", TopologyNodeKind.Endpoint, "endpoint", "uses", "#0891B2");
        AddRadialSecondHop(chart, "endpoint-admin", "network-admin", "Admin VLAN", TopologyNodeKind.Network, "endpoint", "segment", "#0891B2");
        AddRadialSecondHop(chart, "data-payroll", "data-export", "Export share", TopologyNodeKind.Storage, "data", "exports", "#059669");
        AddRadialSecondHop(chart, "data-payroll", "data-warehouse", "Warehouse", TopologyNodeKind.Database, "data", "syncs", "#059669");
        AddRadialSecondHop(chart, "control-mfa", "control-exception", "MFA exception", TopologyNodeKind.Process, "control", "bypass", "#DC2626");
        AddRadialSecondHop(chart, "owner-hr", "owner-security", "Security review", TopologyNodeKind.Team, "owner", "approves", "#EA580C");
        return chart;
    }

    private static void AddRadialSecondHop(TopologyChart chart, string parentId, string nodeId, string label, TopologyNodeKind kind, string groupId, string edgeLabel, string color) {
        chart.Node(nodeId, label, n => n.Kind(kind).Status(TopologyHealthStatus.Healthy).GroupId(groupId).Subtitle(edgeLabel).Width(28).Height(28).Symbol(label.Substring(0, 1).ToUpperInvariant()).Color(ChartColor.Parse(color)))
            .Edge("radial-" + parentId + "-" + nodeId, parentId, nodeId, edgeLabel, n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward));
    }

    private static TopologyChart BuildLargeRelationshipRadialEgoGraph() {
        var colors = new[] { "#2563EB", "#0891B2", "#059669", "#7C3AED", "#EA580C", "#DC2626", "#0F766E", "#9333EA", "#0284C7" };
        var chart = new TopologyChart()
            .Id("visual-relationship-radial-500-ego-graph")
            .Title("Relationship Radial 500 Ego Graph")
            .Subtitle("500-node ego graph: first-hop conversations radiate from the root, second-hop conversations fan outward, labels stay hidden until HTML focus.")
            .Viewport(new TopologyViewport(1680, 1060, 32))
            .LayoutMode(TopologyLayoutMode.RelationshipRadial)
            .Group("root", "Root", n => n.Status(TopologyHealthStatus.Warning).Subtitle("1 app").Color(ChartColor.FromHex("#7C3AED")))
            .Node("app-root", "Application Root", n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Warning).GroupId("root").Subtitle("selected").Width(42).Height(42).Symbol("APP").Color(ChartColor.FromHex("#7C3AED")));

        for (var branch = 0; branch < 36; branch++) {
            var groupId = "branch-" + branch.ToString("00", CultureInfo.InvariantCulture);
            var color = colors[branch % colors.Length];
            var branchId = groupId + "-hub";
            chart.Group(groupId, "Conversation " + (branch + 1).ToString(CultureInfo.InvariantCulture), n => n.Status(branch % 8 == 0 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy).Subtitle("14 nodes").Color(ChartColor.Parse(color)));
            chart.Node(branchId, "Hop " + (branch + 1).ToString(CultureInfo.InvariantCulture), n => n.Kind(BranchKind(branch)).Status(branch % 7 == 0 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy).GroupId(groupId).Subtitle("direct").Width(28).Height(28).Symbol(BranchSymbol(branch)).Color(ChartColor.Parse(color)));
            chart.Edge("large-root-" + branchId, "app-root", branchId, BranchEdgeLabel(branch), n => n.Kind(BranchEdgeKind(branch)).Status(branch % 7 == 0 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional));

            for (var leaf = 0; leaf < 13; leaf++) {
                var leafId = groupId + "-leaf-" + leaf.ToString("00", CultureInfo.InvariantCulture);
                chart.Node(leafId, "Leaf " + (branch + 1).ToString(CultureInfo.InvariantCulture) + "." + (leaf + 1).ToString(CultureInfo.InvariantCulture), n => n.Kind(LeafKind(leaf)).Status(leaf % 11 == 0 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy).GroupId(groupId).Subtitle(LeafEdgeLabel(leaf)).Width(20).Height(20).Symbol(LeafSymbol(leaf)).Color(ChartColor.Parse(color)));
                chart.Edge("large-" + branchId + "-" + leaf.ToString("00", CultureInfo.InvariantCulture), branchId, leafId, LeafEdgeLabel(leaf), n => n.Kind(LeafEdgeKind(leaf)).Status(leaf % 11 == 0 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward));
            }
        }

        return chart;
    }

    private static TopologyNodeKind BranchKind(int index) => (index % 5) switch {
        0 => TopologyNodeKind.Person,
        1 => TopologyNodeKind.Endpoint,
        2 => TopologyNodeKind.Database,
        3 => TopologyNodeKind.Team,
        _ => TopologyNodeKind.Network
    };

    private static string BranchSymbol(int index) => (index % 5) switch {
        0 => "ID",
        1 => "PC",
        2 => "DB",
        3 => "TM",
        _ => "NET"
    };

    private static TopologyEdgeKind BranchEdgeKind(int index) => (index % 4) switch {
        0 => TopologyEdgeKind.AuthenticationPath,
        1 => TopologyEdgeKind.Dependency,
        2 => TopologyEdgeKind.DataFlow,
        _ => TopologyEdgeKind.Ownership
    };

    private static string BranchEdgeLabel(int index) => (index % 4) switch {
        0 => "sign-in",
        1 => "calls",
        2 => "reads",
        _ => "owns"
    };

    private static TopologyNodeKind LeafKind(int index) => (index % 6) switch {
        0 => TopologyNodeKind.Person,
        1 => TopologyNodeKind.Endpoint,
        2 => TopologyNodeKind.Database,
        3 => TopologyNodeKind.Storage,
        4 => TopologyNodeKind.Process,
        _ => TopologyNodeKind.Network
    };

    private static TopologyEdgeKind LeafEdgeKind(int index) => (index % 4) switch {
        0 => TopologyEdgeKind.Membership,
        1 => TopologyEdgeKind.Dependency,
        2 => TopologyEdgeKind.DataFlow,
        _ => TopologyEdgeKind.Link
    };

    private static string LeafEdgeLabel(int index) => (index % 6) switch {
        0 => "member",
        1 => "uses",
        2 => "syncs",
        3 => "exports",
        4 => "policy",
        _ => "segment"
    };

    private static string LeafSymbol(int index) => (index % 6) switch {
        0 => "U",
        1 => "E",
        2 => "D",
        3 => "S",
        4 => "P",
        _ => "N"
    };

    private static void AddForceCluster(TopologyChart chart, string groupId, string label, TopologyNodeKind kind, int count, string color) {
        chart.Group(groupId, label, n => n.Status(TopologyHealthStatus.Healthy).Subtitle(count.ToString(CultureInfo.InvariantCulture) + " nodes").Symbol(label.Substring(0, 1).ToUpperInvariant()).Color(ChartColor.Parse(color)));
        chart.Node(groupId + "-hub", label + " Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId(groupId).Subtitle("hub").Width(42).Height(42).Symbol("H").Color(ChartColor.Parse(color)));

        for (var i = 0; i < count; i++) {
            var id = groupId + "-" + i.ToString("00", CultureInfo.InvariantCulture);
            var status = i % 9 == 4 ? TopologyHealthStatus.Critical : i % 5 == 2 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy;
            chart.Node(id, label + " " + (i + 1).ToString(CultureInfo.InvariantCulture), n => n.Kind(kind).Status(status).GroupId(groupId).Subtitle(status.ToString()).Width(32).Height(32).Symbol(label.Substring(0, 1).ToUpperInvariant()).Color(ChartColor.Parse(color)));
            chart.Edge(groupId + "-hub-" + i.ToString("00", CultureInfo.InvariantCulture), groupId + "-hub", id, "cluster", n => n.Kind(TopologyEdgeKind.Membership).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.None))
                .UpdateEdge(groupId + "-hub-" + i.ToString("00", CultureInfo.InvariantCulture), e => e.Emphasis(TopologyEdgeEmphasis.Subtle));
            if (i > 0 && i % 3 != 0) {
                chart.Edge(groupId + "-peer-" + i.ToString("00", CultureInfo.InvariantCulture), groupId + "-" + (i - 1).ToString("00", CultureInfo.InvariantCulture), id, "peer", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.None))
                    .UpdateEdge(groupId + "-peer-" + i.ToString("00", CultureInfo.InvariantCulture), e => e.Emphasis(TopologyEdgeEmphasis.Subtle));
            }
        }
    }

    private static void AddForceRing(TopologyChart chart, string sourcePrefix, string targetPrefix, int count, TopologyEdgeKind kind, string label) {
        AddForceRing(chart, sourcePrefix, ForceClusterSize(sourcePrefix), targetPrefix, ForceClusterSize(targetPrefix), count, kind, label);
    }

    private static void AddForceRing(TopologyChart chart, string sourcePrefix, int sourceCount, string targetPrefix, int targetCount, int count, TopologyEdgeKind kind, string label) {
        for (var i = 0; i < count; i++) {
            var source = sourcePrefix + "-" + (i % sourceCount).ToString("00", CultureInfo.InvariantCulture);
            var target = targetPrefix + "-" + ((i * 2 + 1) % targetCount).ToString("00", CultureInfo.InvariantCulture);
            var status = i % 7 == 3 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy;
            chart.Edge("force-" + sourcePrefix + "-" + targetPrefix + "-" + i.ToString("00", CultureInfo.InvariantCulture), source, target, label, n => n.Kind(kind).Status(status).Direction(VisualLinkDirection.Forward));
        }
    }

    private static int ForceClusterSize(string prefix) => prefix switch {
        "identity" => 10,
        "endpoint" => 9,
        "application" => 11,
        "data" => 7,
        "owner" => 6,
        _ => 1
    };
}
