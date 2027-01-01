using System.Globalization;
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Topology;

internal static partial class TopologyVisualExamples {
    private static readonly ChartColor AmerColor = ChartColor.FromHex("#16A34A");
    private static readonly ChartColor EmeaColor = ChartColor.FromHex("#2563EB");
    private static readonly ChartColor ApacColor = ChartColor.FromHex("#8B5CF6");

    public static void Write(string target) {
        var artifacts = new List<VisualArtifact>();

        var tileOptions = new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeDirectionMarkers = false, IncludeEdgeLabelBackplates = false, LegendMode = TopologyLegendMode.Merge }.MonitoringDashboardStyle();
        var tileSubtitleOptions = new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeTileSubtitles = true, IncludeDirectionMarkers = false, IncludeEdgeLabelBackplates = false, LegendMode = TopologyLegendMode.Merge }.MonitoringDashboardStyle();
        var routeOptions = new TopologyRenderOptions { IncludeIconLabels = true, IncludeEdgeLabelBackplates = false, LegendMode = TopologyLegendMode.Merge }.MonitoringDashboardStyle();
        var meshOptions = new TopologyRenderOptions { IncludeIconLabels = true, LegendMode = TopologyLegendMode.Merge }
            .MonitoringDashboardStyle()
            .ActiveScenarioId("client-request-europe")
            .Html(html => html.ScenarioUrlState());
        meshOptions.Html.Interactions = true;
        var meshMotion = TopologyMotionOptions.RoutePulseForScenario("client-request-europe")
            .DurationSeconds(4)
            .FramesPerSecond(10)
            .MarkerRadius(5).MarkerColor(null);
        var meshMotionOptions = new TopologyRenderOptions { IncludeIconLabels = true, IncludeEdgeLabelBackplates = false, LegendMode = TopologyLegendMode.Merge }
            .MonitoringDashboardStyle()
            .ActiveScenarioId("client-request-europe");
        var replicationHealthOptions = new TopologyRenderOptions { IncludeEdgeLabels = false, IncludeEdgeLabelBackplates = false, LegendMode = TopologyLegendMode.Explicit }
            .MonitoringDashboardStyle()
            .GroupSurfaceStyle(global::ChartForgeX.Topology.TopologyGroupSurfaceStyle.Neutral);
        var denseHierarchyOptions = new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeTileSubtitles = true, IncludeEdgeLabels = false, IncludeEdgeLabelBackplates = false, LegendMode = TopologyLegendMode.Merge }
            .MonitoringDashboardStyle()
            .FitContentToViewport();
        var forceGraphOptions = new TopologyRenderOptions { IncludeLegend = true }
            .ForceGraphStyle()
            .Html(html => html.ForceGraphControls());
        var topologyExplorerOptions = new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Tile, CardSubtitleMode = TopologyCardSubtitleMode.Chip, IncludeDirectionMarkers = false, IncludeEdgeLabelBackplates = false, LegendMode = TopologyLegendMode.Merge }
            .MonitoringDashboardStyle()
            .SelectedGroupId("APAC")
            .SelectedNodeId("anz")
            .SelectedEdgeId("apac-anz")
            .SelectedEdgeId("bh-apac");
        var relationshipOverviewOptions = TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview)
            .SelectedNodeId("domain")
            .SelectedEdgeId("domain-finding");
        var mindMapOptions = new TopologyRenderOptions()
            .MindMapStyle()
            .RequireResolvedIcons()
            .AllowMultilineNodeLabels(true).WrapNodeLabels().MaxNodeLabelLines(2).MaxNodeSubtitleLines(1);
        var miniRelationshipOptions = TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview)
            .SelectedNodeId("domain")
            .SelectedEdgeId("finding-domain");
        miniRelationshipOptions.ArrowMarkerStyle = TopologyArrowMarkerStyle.Diamond;
        var evidenceTimelineOptions = TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview)
            .SelectedNodeId("entity")
            .SelectedEdgeId("finding-entity");
        evidenceTimelineOptions.ArrowMarkerStyle = TopologyArrowMarkerStyle.Circle;
        var secureAccessCatalog = BuildSecureAccessIconCatalog();
        var secureAccessOptions = new TopologyRenderOptions().RelationshipOverviewStyle();
        secureAccessOptions.IncludeTitle = false;
        secureAccessOptions.IncludeLegend = false;
        secureAccessOptions.IncludeStatusBadges = false;
        secureAccessOptions.IncludeEdgeLabelBackplates = false;
        secureAccessOptions.CanvasSurfaceStyle = TopologyCanvasSurfaceStyle.Plain;
        secureAccessOptions.ArrowMarkerStyle = TopologyArrowMarkerStyle.Triangle;
        secureAccessOptions.EdgeCornerStyle = TopologyEdgeCornerStyle.Sharp;
        secureAccessOptions.IconCatalog = secureAccessCatalog;

        SaveTopology(target, artifacts, "visual-topology-explorer", BuildTopologyExplorer(), "Topology Explorer", "Regional grouped topology with hubs, branches, bridgeheads, route ports, labels, links, tooltips, metadata hooks, SVG, HTML, and PNG.", topologyExplorerOptions);
        SaveTopology(target, artifacts, "visual-entity-relationship-overview", BuildEntityRelationshipOverview(), "Entity Relationship Overview", "Screenshot-inspired relationship map with reusable icon ids, color accents, multiline cards, stacked edge labels, dotted/dashed/solid links, selected-state metadata, SVG, HTML, and PNG.", relationshipOverviewOptions);
        SaveTopology(target, artifacts, "visual-identity-mind-map", BuildIdentityMindMap(), "Identity Mind Map", "Centered mind-map topology with balanced left/right branches, required icon resolution, compact descendant pills, rounded branch routes, and SVG/HTML/PNG output.", mindMapOptions);
        SaveTopology(target, artifacts, "visual-secure-access-arbitrary-icons", BuildSecureAccessArbitraryIconTopology(), "Secure Access Arbitrary Icons", "Screenshot-inspired access topology using catalog-supplied inline SVG artwork, custom icon nodes, gateway bars, dashed policy tunnels, and static SVG/HTML/PNG output.", secureAccessOptions);
        SaveTopology(target, artifacts, "visual-mini-correlation-map", BuildMiniCorrelationMap(), "Mini Correlation Map", "Compact selected-asset relationship map for dashboard cards and drilldown panels with panel background, icon cards, and multiple arrow marker choices.", miniRelationshipOptions);
        SaveTopology(target, artifacts, "visual-evidence-timeline-relationship", BuildEvidenceTimelineRelationship(), "Evidence Timeline Relationship", "Timeline-like evidence stream mapped to one selected entity using topology nodes, circular markers, typed links, and multiline event cards.", evidenceTimelineOptions);
        SaveTopology(target, artifacts, "visual-impact-dependency-overview", BuildImpactDependencyOverview(), "Impact Dependency Overview", "Dependency and blast-radius topology with upstream services, owned applications, downstream consumers, risk links, and reusable relationship-label plates.", TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview).SelectedNodeId("platform").SelectedEdgeId("platform-finding"));
        SaveTopology(target, artifacts, "visual-ownership-evidence-bundle", BuildOwnershipEvidenceBundle(), "Ownership Evidence Bundle", "Ownership and evidence topology for selected assets, showing owner teams, certificates, DNS, IP evidence, findings, and exported evidence bundles.", TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview).SelectedNodeId("asset").SelectedEdgeId("asset-finding"));
        SaveTopology(target, artifacts, "visual-reusable-regional-topology", BuildReusableRegionalTopology(), "Reusable Regional Topology", "Coordinate-free regional topology built from generic groups, nodes, links, metrics, symbols, and layout policy.", tileSubtitleOptions);
        SaveTopology(target, artifacts, "visual-readable-dense-replication", BuildReadableDenseReplication(), "Readable Dense Replication", "Opt-in wrapped site rows, card-based medium-sized groups, and routes planned together: clear of cards, captions and group headers, on separate lanes where they share a corridor, with labels on their routes.", new TopologyRenderOptions { ReadableDenseLayout = true, NodeDisplayMode = TopologyNodeDisplayMode.Tile });
        SaveTopology(target, artifacts, "visual-replication-mesh-explorer", BuildReplicationMeshExplorer(), "Replication Mesh Explorer", "Site-to-site replication mesh with icon nodes, bidirectional paths, explicit edge ports, route lanes, metric labels, scenario switching, and offender highlighting support.", meshOptions);
        SaveTopology(target, artifacts, "visual-replication-mesh-route-motion", BuildReplicationMeshExplorer(), "Replication Mesh Route Motion", "Script-free SVG route pulse plus sampled animated GIF and APNG exports for a scenario-driven topology route.", meshMotionOptions, meshMotion);
        SaveTopology(target, artifacts, "visual-force-relationship-graph", BuildForceRelationshipGraph(), "Force Relationship Graph", "Moderately dense force-directed relationship graph with low-ink SVG/PNG defaults, HTML search, status/group filtering, zoom, pan, and on-demand edge labels.", forceGraphOptions);
        SaveTopology(target, artifacts, "visual-force-busy-relationship-graph", BuildBusyForceRelationshipGraph(), "Busy Force Relationship Graph", "Busy force-directed relationship graph using degree-weighted hub mass, linear repulsion, overlap avoidance, HTML filtering, zoom, pan, and on-demand edge labels.", forceGraphOptions);
        var relationshipRadialOptions = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabels = true }
            .ForceGraphStyle()
            .Html(html => html.ForceGraphControls())
            .RelationshipRadialFocus("application-03", maxDepth: 2, maxFanout: 9);
        relationshipRadialOptions.IncludeEdgeLabels = true;
        SaveTopology(target, artifacts, "visual-relationship-radial-ego-graph", BuildRelationshipRadialEgoGraph(), "Relationship Radial Ego Graph", "Selected application relationship graph with the root in the center, direct conversations around it, second-hop conversations farther out, and capped expansion for large networks.", relationshipRadialOptions);
        var largeRelationshipRadialOptions = new TopologyRenderOptions { IncludeLegend = false }
            .ForceGraphStyle()
            .Html(html => html.ForceGraphControls())
            .RelationshipRadialFocus("app-root", maxDepth: 2, maxFanout: 40);
        SaveTopology(target, artifacts, "visual-relationship-radial-500-ego-graph", BuildLargeRelationshipRadialEgoGraph(), "Relationship Radial 500 Ego Graph", "Large 500-node relationship ego graph: all nodes remain present as dots, first-hop conversations spread around the root, second-hop conversations fan out farther, and HTML focus reveals labels on demand.", largeRelationshipRadialOptions);
        SaveTopology(target, artifacts, "visual-subnets-site-links-map", BuildSubnetsSiteLinksMap(), "Subnets and Site Links Map", "Subnet-to-site mapping topology with overlapping/orphan subnet states, bridgehead mapping, site links, and route labels.", tileSubtitleOptions);
        SaveTopology(target, artifacts, "visual-dc-connectivity-map", BuildDcConnectivityMap(), "Domain Controller Connectivity", "Selected-object connectivity topology for domain controllers, connection objects, service checks, and partner health.");
        SaveTopology(target, artifacts, "visual-ad-sites-hierarchy", BuildAdSitesHierarchy(), "AD Sites Hierarchy", "Hierarchy-style site map with hubs, branches, bridgeheads, primary and backup links.", tileSubtitleOptions);
        SaveTopology(target, artifacts, "visual-replication-health-hub", BuildReplicationHealthHub(), "Replication Health Hub", "Compact replication health view with central hub, grouped sites, dense dot nodes, and critical path emphasis.", replicationHealthOptions);
        SaveTopology(target, artifacts, "visual-directory-health-replication", BuildDirectoryHealthReplication(), "Directory Health Replication", "Small directory-health topology with site cards, domain controller nodes, and cross-site replication status.", routeOptions);
        SaveTopology(target, artifacts, "visual-service-dependency-map", BuildServiceDependencyMap(), "Service Dependency Map", "Generic service dependency topology showing upstream/downstream service health without TestimoX-specific types.");
        SaveTopology(target, artifacts, "visual-directory-level-window", BuildDirectoryLevelWindow(), "Directory Level Window", "Forest/domain/group/user hierarchy rendered as levels 2..3 with ancestor breadcrumb context.", new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeTileSubtitles = true, IncludeEdgeLabels = false, IncludeEdgeLabelBackplates = false, LegendMode = TopologyLegendMode.Merge }.MonitoringDashboardStyle());
        SaveTopology(target, artifacts, "visual-team-hierarchy-builder", BuildTeamHierarchyBuilder(), "Team Hierarchy Builder", "Team/org topology generated from parent-child member data with inherited standard, compact, and vertical subtree policies.", new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeTileSubtitles = true, IncludeEdgeLabels = false, IncludeEdgeLabelBackplates = false, LegendMode = TopologyLegendMode.Merge }.MonitoringDashboardStyle());
        SaveTopology(target, artifacts, "visual-nested-user-hierarchy", BuildNestedUserHierarchy(), "Nested User Hierarchy", "Parent-child directory fixture with nested OUs, groups, and users using shared first-band buses, exterior trunks for later bands, and fit-to-panel rendering.", denseHierarchyOptions);
        SaveTopology(target, artifacts, "visual-nested-user-hierarchy-left-right", BuildNestedUserHierarchy(TopologyLayoutDirection.LeftToRight), "Nested User Hierarchy Left-to-Right", "The same parent-child model rendered horizontally to validate alternate hierarchy flow and bus diagnostics.", denseHierarchyOptions);
        SaveTopology(target, artifacts, "visual-nested-user-hierarchy-bottom-top", BuildNestedUserHierarchy(TopologyLayoutDirection.BottomToTop), "Nested User Hierarchy Bottom-to-Top", "The same parent-child model mirrored vertically to validate upward hierarchy flow and bus diagnostics.", denseHierarchyOptions);
        SaveTopology(target, artifacts, "visual-nested-user-hierarchy-right-left", BuildNestedUserHierarchy(TopologyLayoutDirection.RightToLeft), "Nested User Hierarchy Right-to-Left", "The same parent-child model mirrored horizontally to validate reverse hierarchy flow and bus diagnostics.", denseHierarchyOptions);
        SaveTopology(target, artifacts, "visual-geographic-topology-map", BuildGeographicTopologyMap(), "Geographic Topology Map", "Topology-native geographic layout with typed coordinates, projected site markers, curved WAN route arcs, labels, regional callouts, and SVG/PNG metadata hooks.", new TopologyRenderOptions { IncludeGroups = false, Geography = { IncludeCallouts = true, CalloutMaxItems = 3 }, IncludeEdgeLabelBackplates = false, LegendMode = TopologyLegendMode.Merge }.MonitoringDashboardStyle().SelectedGroupId("APAC").SelectedNodeId("apac-hub").SelectedEdgeId("emea-apac"));

        SaveMap(target, artifacts, "visual-geographic-region-map", BuildGeographicRegionMap(), "Geographic Region Map", "Dotted-map chart with AMER, EMEA, and APAC hubs, weighted markers, and cross-region route overlays.");
        SaveMap(target, artifacts, "visual-site-distribution-map", BuildSiteDistributionMap(), "Site Distribution Map", "Dotted-map chart for site distribution, site health, and regional route overlays.");
        SaveMap(target, artifacts, "visual-wan-latency-map", BuildWanLatencyMap(), "WAN Latency Map", "Map-backed route chart for WAN latency paths that can sit behind an HtmlForgeX region panel.");

        WriteRoutingExamples(target, artifacts);
        WriteDenseEstateNavigator(target);

        WriteManifest(target, artifacts);
        WriteCoverageIndex(target, artifacts);
    }

    private static TopologyChart BuildTopologyExplorer() {
        return new TopologyChart()
            .Id("visual-topology-explorer")
            .Title("Topology Explorer")
            .Subtitle("Logical regional topology view: groups, hubs, branches, bridgeheads, site links, statuses, and host-ready data hooks.")
            .Viewport(new TopologyViewport(1280, 720, 28))
            .Theme(VisualTheme.Graphite())
            .Legend(TopologyLegend.Default()
                .NodeKind("Hub Site", TopologyNodeKind.Hub, symbol: "H")
                .NodeKind("Site", TopologyNodeKind.Branch, symbol: "S")
                .NodeKind("Bridgehead DC", TopologyNodeKind.Server, symbol: "BH")
                .EdgeKind("Site Link", TopologyEdgeKind.Link)
                .EdgeKind("Replication", TopologyEdgeKind.Replication))
            .Group("AMER", "AMER", 70, 116, 330, 360, node => node.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites").Href("/regions/amer").CssClass("region-amer"))
            .Group("EMEA", "EMEA", 470, 116, 340, 360, node => node.Status(TopologyHealthStatus.Healthy).Subtitle("56 sites").Href("/regions/emea").CssClass("region-emea"))
            .Group("APAC", "APAC", 880, 116, 330, 360, node => node.Status(TopologyHealthStatus.Critical).Subtitle("39 sites").Href("/regions/apac").CssClass("region-apac"))
            .Node("amer-hub", "AMER Hub", 198, 176, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("47 sites").Width(74).Height(52).Symbol("H").Href("/sites/amer-hub").Tooltip("AMER Hub"))
            .Node("nam-west", "NAM West", 98, 292, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("12 sites").Width(74).Height(52).Symbol("S").Href("/sites/nam-west"))
            .Node("nam-east", "NAM East", 198, 292, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("18 sites").Width(74).Height(52).Symbol("S").Href("/sites/nam-east"))
            .Node("sa-south", "SA South", 298, 292, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("9 sites").Width(74).Height(52).Symbol("S").Href("/sites/sa-south"))
            .Node("la-branch", "LA Branch", 98, 402, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("2 DCs").Width(74).Height(52).Symbol("B").Href("/sites/la"))
            .Node("ny-branch", "NY Branch", 198, 402, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("3 DCs").Width(74).Height(52).Symbol("B").Href("/sites/ny"))
            .Node("sp-branch", "SP Branch", 298, 402, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("2 DCs").Width(74).Height(52).Symbol("B").Href("/sites/sp"))
            .Node("emea-hub", "EMEA Hub", 604, 176, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("56 sites").Width(74).Height(52).Symbol("H").Href("/sites/emea-hub"))
            .Node("eu-west", "EU West", 512, 292, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("16 sites").Width(74).Height(52).Symbol("S").Href("/sites/eu-west"))
            .Node("eu-central", "EU Central", 642, 292, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("22 sites").Width(74).Height(52).Symbol("S").Href("/sites/eu-central"))
            .Node("eu-east", "EU East", 724, 292, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("EMEA").Subtitle("185 ms").Width(74).Height(52).Symbol("S").Href("/sites/eu-east"))
            .Node("uk-branch", "UK Branch", 512, 402, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("2 DCs").Width(74).Height(52).Symbol("B").Href("/sites/uk"))
            .Node("de-branch", "DE Branch", 642, 402, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("3 DCs").Width(74).Height(52).Symbol("B").Href("/sites/de"))
            .Node("tr-branch", "TR Branch", 724, 402, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("EMEA").Subtitle("185 ms").Width(74).Height(52).Symbol("B").Href("/sites/tr"))
            .Node("apac-hub", "APAC Hub", 1008, 176, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("APAC").Subtitle("39 sites").Width(74).Height(52).Symbol("H").Href("/sites/apac-hub"))
            .Node("se-asia", "SE Asia", 908, 292, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("APAC").Subtitle("12 sites").Width(74).Height(52).Symbol("S").Href("/sites/se-asia"))
            .Node("anz", "ANZ", 1008, 292, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("APAC").Subtitle("Critical").Width(74).Height(52).Symbol("S").Href("/sites/anz"))
            .Node("in-india", "IN India", 1108, 292, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("APAC").Subtitle("8 sites").Width(74).Height(52).Symbol("S").Href("/sites/in"))
            .Node("sg-branch", "SG Branch", 908, 402, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("APAC").Subtitle("2 DCs").Width(74).Height(52).Symbol("B").Href("/sites/sg"))
            .Node("syd-branch", "SYD Branch", 1008, 402, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("APAC").Subtitle("Down").Width(74).Height(52).Symbol("B").Href("/sites/syd"))
            .Node("bom-branch", "BOM Branch", 1108, 402, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Unknown).GroupId("APAC").Subtitle("No data").Width(74).Height(52).Symbol("B").Href("/sites/bom"))
            .Node("bh-1", "Bridgehead DC 1", 412, 558, node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("Healthy").Width(168).Height(58).Symbol("BH").Href("/bridgeheads/1"))
            .Node("bh-2", "Bridgehead DC 2", 686, 558, node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).Subtitle("Degraded").Width(168).Height(58).Symbol("BH").Href("/bridgeheads/2"))
            .Edge("amer-hub-west", "amer-hub", "nam-west", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("amer-hub-east", "amer-hub", "nam-east", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("amer-hub-sa", "amer-hub", "sa-south", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("nam-west-la", "nam-west", "la-branch", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("nam-east-ny", "nam-east", "ny-branch", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("sa-sp", "sa-south", "sp-branch", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("emea-hub-west", "emea-hub", "eu-west", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("emea-hub-central", "emea-hub", "eu-central", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("emea-hub-east", "emea-hub", "eu-east", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("eu-west-uk", "eu-west", "uk-branch", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("eu-central-de", "eu-central", "de-branch", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("eu-east-tr", "eu-east", "tr-branch", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("apac-hub-se", "apac-hub", "se-asia", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("apac-hub-anz", "apac-hub", "anz", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("apac-hub-in", "apac-hub", "in-india", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("se-sg", "se-asia", "sg-branch", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("anz-syd", "anz", "syd-branch", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("in-bom", "in-india", "bom-branch", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("amer-emea", "amer-hub", "emea-hub", "24 ms", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("MPLS").Href("/links/amer-emea"))
            .Edge("emea-apac", "emea-hub", "apac-hub", "82 ms", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("MPLS").Href("/links/emea-apac"))
            .Edge("apac-anz", "apac-hub", "anz", "142 ms", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("critical").Href("/links/apac-anz"))
            .Edge("amer-bh", "ny-branch", "bh-1", "32 ms", node => node.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("bridgehead"))
            .Edge("bh-link", "bh-1", "bh-2", "68 ms", node => node.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("queue 44"))
            .Edge("bh-apac", "bh-2", "syd-branch", "142 ms", node => node.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("failed"))
            .UpdateEdge("amer-emea", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("emea-apac", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("apac-anz", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("apac-anz", edge => edge.RouteLane(20))
            .UpdateEdge("amer-bh", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("amer-bh", edge => edge.RouteLane(20))
            .UpdateEdge("bh-apac", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Bottom))
            .UpdateEdge("bh-apac", edge => edge.RouteLane(-22))
            .EdgeWaypoints("amer-bh", new ChartPoint(235, 500), new ChartPoint(338, 500), new ChartPoint(338, 587))
            .EdgeWaypoints("bh-apac", new ChartPoint(928, 587), new ChartPoint(928, 500), new ChartPoint(1045, 500))
            .UpdateEdge("amer-bh", e => e.LabelOffsetX(28).LabelOffsetY(8))
            .UpdateEdge("bh-apac", e => e.LabelOffsetX(-20).LabelOffsetY(12))
            .UpdateEdge("amer-bh", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("amer-emea", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("emea-apac", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("apac-anz", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("bh-link", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("bh-apac", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateGroup("AMER", g => g.Symbol("region"))
            .UpdateGroup("EMEA", g => g.Symbol("region"))
            .UpdateGroup("APAC", g => g.Symbol("region"))
            .UpdateGroup("AMER", g => g.Color(AmerColor))
            .UpdateGroup("EMEA", g => g.Color(EmeaColor))
            .UpdateGroup("APAC", g => g.Color(ApacColor))
            .UpdateNode("amer-hub", n => n.Color(AmerColor))
            .UpdateNode("emea-hub", n => n.Color(EmeaColor))
            .UpdateNode("apac-hub", n => n.Color(ApacColor))
            .UpdateNode("anz", n => n.Color(ApacColor))
            .UpdateNodes(TopologyNodeKind.Server, n => n.DisplayMode(TopologyNodeDisplayMode.Card))
            .UpdateEdge("amer-hub-west", e => e.Muted())
            .UpdateEdge("amer-hub-east", e => e.Muted())
            .UpdateEdge("amer-hub-sa", e => e.Muted())
            .UpdateEdge("nam-west-la", e => e.Muted())
            .UpdateEdge("nam-east-ny", e => e.Muted())
            .UpdateEdge("sa-sp", e => e.Muted())
            .UpdateEdge("emea-hub-west", e => e.Muted())
            .UpdateEdge("emea-hub-central", e => e.Muted())
            .UpdateEdge("emea-hub-east", e => e.Muted())
            .UpdateEdge("eu-west-uk", e => e.Muted())
            .UpdateEdge("eu-central-de", e => e.Muted())
            .UpdateEdge("eu-east-tr", e => e.Muted())
            .UpdateEdge("apac-hub-se", e => e.Muted())
            .UpdateEdge("apac-hub-anz", e => e.Muted())
            .UpdateEdge("apac-hub-in", e => e.Muted())
            .UpdateEdge("se-sg", e => e.Muted())
            .UpdateEdge("anz-syd", e => e.Muted())
            .UpdateEdge("in-bom", e => e.Muted());
    }

    private static TopologyChart BuildReusableRegionalTopology() {
        return new TopologyChart()
            .Id("visual-reusable-regional-topology")
            .Title("Reusable Regional Topology")
            .Subtitle("Data-first grouped topology using automatic placement, typed nodes, health states, route metrics, and reusable render options.")
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Viewport(new TopologyViewport(1280, 620, 28))
            .Theme(VisualTheme.Graphite())
            .Legend(TopologyLegend.Default()
                .NodeKind("Hub Site", TopologyNodeKind.Hub, symbol: "H")
                .NodeKind("Site", TopologyNodeKind.Branch, symbol: "S")
                .NodeKind("Bridgehead DC", TopologyNodeKind.Server, symbol: "BH")
                .EdgeKind("Site Link", TopologyEdgeKind.Link)
                .EdgeKind("Replication", TopologyEdgeKind.Replication))
            .Group("amer", "AMER", node => node.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites").Symbol("region").Color(AmerColor).Href("/regions/amer"))
            .Group("emea", "EMEA", node => node.Status(TopologyHealthStatus.Healthy).Subtitle("56 sites").Symbol("region").Color(EmeaColor).Href("/regions/emea"))
            .Group("apac", "APAC", node => node.Status(TopologyHealthStatus.Critical).Subtitle("39 sites").Symbol("region").Color(ApacColor).Href("/regions/apac"))
            .Node("amer-hub", "AMER Hub", node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("amer").Subtitle("10.0.0.0/16").Symbol("H").Color(AmerColor).Href("/sites/amer-hub"))
            .Node("nam-west", "NAM West", node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("amer").Subtitle("10.1.0.0/24").Symbol("S").Href("/sites/nam-west"))
            .Node("nam-east", "NAM East", node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("amer").Subtitle("10.2.0.0/24").Symbol("S").Href("/sites/nam-east"))
            .Node("bh-1", "Bridgehead DC 1", node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("amer").Subtitle("Healthy").Width(148).Height(58).Symbol("BH").Href("/bridgeheads/1"))
            .Node("emea-hub", "EMEA Hub", node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("emea").Subtitle("10.10.0.0/16").Symbol("H").Color(EmeaColor).Href("/sites/emea-hub"))
            .Node("eu-west", "EU West", node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("emea").Subtitle("10.10.1.0/24").Symbol("S").Href("/sites/eu-west"))
            .Node("eu-east", "EU East", node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("emea").Subtitle("10.10.3.0/24").Symbol("S").Href("/sites/eu-east"))
            .Node("bh-2", "Bridgehead DC 2", node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).GroupId("emea").Subtitle("Queue 44").Width(148).Height(58).Symbol("BH").Href("/bridgeheads/2"))
            .Node("apac-hub", "APAC Hub", node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("apac").Subtitle("10.20.0.0/16").Symbol("H").Color(ApacColor).Href("/sites/apac-hub"))
            .Node("anz", "ANZ", node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("apac").Subtitle("10.20.2.0/24").Symbol("S").Color(ApacColor).Href("/sites/anz"))
            .Node("india", "IN India", node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Unknown).GroupId("apac").Subtitle("10.20.3.0/24").Symbol("S").Href("/sites/in"))
            .Node("bh-3", "Bridgehead DC 3", node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).GroupId("apac").Subtitle("Degraded").Width(148).Height(58).Symbol("BH").Href("/bridgeheads/3"))
            .Edge("amer-emea", "amer-hub", "emea-hub", "24 ms", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("MPLS").Href("/links/amer-emea"))
            .Edge("emea-apac", "emea-hub", "apac-hub", "82 ms", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("MPLS").Href("/links/emea-apac"))
            .Edge("amer-bh", "nam-east", "bh-1", "32 ms", node => node.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("bridgehead"))
            .Edge("bh-replication", "bh-1", "bh-2", "68 ms", node => node.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("queue 44"))
            .Edge("bh-apac", "bh-2", "bh-3", "142 ms", node => node.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("failed"))
            .UpdateNodes(TopologyNodeKind.Server, n => n.DisplayMode(TopologyNodeDisplayMode.Card))
            .UpdateEdge("amer-bh", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("bh-replication", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("bh-apac", e => e.LineStyle(TopologyEdgeLineStyle.Dashed));
    }


    private static TopologyChart BuildSubnetsSiteLinksMap() {
        return new TopologyChart()
            .Id("visual-subnets-site-links-map")
            .Title("Subnets and Site Links Map")
            .Subtitle("Subnet-to-site mapping, site links, bridgeheads, orphan and overlap states.")
            .Viewport(new TopologyViewport(1280, 700, 28))
            .Legend(TopologyLegend.Default().NodeKind("Hub Site", TopologyNodeKind.Hub, symbol: "H").NodeKind("Subnet", TopologyNodeKind.NetworkSegment, symbol: "NET").NodeKind("Bridgehead", TopologyNodeKind.Server, symbol: "BH").EdgeKind("Site Link", TopologyEdgeKind.Link))
            .Group("AMER", "AMER", 70, 126, 330, 350, node => node.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites"))
            .Group("EMEA", "EMEA", 476, 126, 330, 350, node => node.Status(TopologyHealthStatus.Healthy).Subtitle("56 sites"))
            .Group("APAC", "APAC", 882, 126, 330, 350, node => node.Status(TopologyHealthStatus.Critical).Subtitle("39 sites"))
            .Node("amer-hub", "AMER Hub", 170, 184, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("10.0.0.0/16").Symbol("H"))
            .Node("na-west", "NA-West", 112, 300, node => node.Kind(TopologyNodeKind.NetworkSegment).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("10.1.0.0/24").Symbol("NET"))
            .Node("na-east", "NA-East", 242, 300, node => node.Kind(TopologyNodeKind.NetworkSegment).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("10.2.0.0/24").Symbol("NET"))
            .Node("emea-hub", "EMEA Hub", 578, 184, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("10.10.0.0/16").Symbol("H"))
            .Node("eu-west", "EU West", 520, 300, node => node.Kind(TopologyNodeKind.NetworkSegment).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("10.10.1.0/24").Symbol("NET"))
            .Node("eu-east", "EU East", 650, 300, node => node.Kind(TopologyNodeKind.NetworkSegment).Status(TopologyHealthStatus.Warning).GroupId("EMEA").Subtitle("10.10.3.0/24").Symbol("NET"))
            .Node("apac-hub", "APAC Hub", 986, 184, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("APAC").Subtitle("10.20.0.0/16").Symbol("H"))
            .Node("anz", "10.20.2.0/24", 930, 300, node => node.Kind(TopologyNodeKind.NetworkSegment).Status(TopologyHealthStatus.Critical).GroupId("APAC").Subtitle("Overlapping").Symbol("NET"))
            .Node("india", "10.20.3.0/24", 1060, 300, node => node.Kind(TopologyNodeKind.NetworkSegment).Status(TopologyHealthStatus.Healthy).GroupId("APAC").Subtitle("Healthy").Symbol("NET"))
            .Node("bh-1", "Bridgehead DC 1", 380, 560, node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("172.16.0.0/16").Symbol("BH"))
            .Node("bh-2", "Bridgehead DC 2", 640, 560, node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).Subtitle("172.16.1.0/16").Symbol("BH"))
            .Node("bh-3", "Bridgehead DC 3", 900, 560, node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("172.16.2.0/16").Symbol("BH"))
            .Edge("amer-emea", "amer-hub", "emea-hub", "MPLS", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("$1.20 / Mbps").TertiaryLabel("24 ms"))
            .Edge("emea-apac", "emea-hub", "apac-hub", "MPLS", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("$1.35 / Mbps").TertiaryLabel("82 ms"))
            .Edge("apac-anz", "apac-hub", "anz", "MPLS", node => node.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("$1.10 / Mbps").TertiaryLabel("62 ms"))
            .Edge("amer-bh", "na-east", "bh-1", "mapped", node => node.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("emea-bh", "eu-east", "bh-2", "degraded", node => node.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("apac-bh", "india", "bh-3", "mapped", node => node.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("amer-emea", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("emea-apac", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("apac-anz", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("apac-anz", edge => edge.RouteLane(18))
            .UpdateEdge("amer-bh", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("emea-bh", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("apac-bh", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("amer-bh", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("emea-bh", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("apac-bh", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateGroup("AMER", g => g.Symbol("region"))
            .UpdateGroup("EMEA", g => g.Symbol("region"))
            .UpdateGroup("APAC", g => g.Symbol("region"))
            .UpdateGroup("AMER", g => g.Color(AmerColor))
            .UpdateGroup("EMEA", g => g.Color(EmeaColor))
            .UpdateGroup("APAC", g => g.Color(ApacColor))
            .UpdateNode("amer-hub", n => n.Color(AmerColor))
            .UpdateNode("emea-hub", n => n.Color(EmeaColor))
            .UpdateNode("apac-hub", n => n.Color(ApacColor))
            .UpdateNode("anz", n => n.Color(ApacColor));
    }

    private static TopologyChart BuildDcConnectivityMap() {
        return new TopologyChart()
            .Id("visual-dc-connectivity-map")
            .Title("Domain Controller Connectivity")
            .Subtitle("Selected domain controller and connected partners with service health paths.")
            .Viewport(new TopologyViewport(1180, 560, 28))
            .Legend(TopologyLegend.Default().NodeKind("Domain Controller", TopologyNodeKind.Server, symbol: "DC").NodeKind("Global Catalog", TopologyNodeKind.Server, symbol: "GC").EdgeKind("Connection", TopologyEdgeKind.Connectivity))
            .Node("na-dc01", "NA-DC01", 510, 240, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("PDC, RID").Symbol("GC").Href("/dcs/na-dc01").Tooltip("Selected DC"))
            .Node("na-dc02", "NA-DC02", 160, 132, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("Inbound").Symbol("DC"))
            .Node("na-dc03", "NA-DC03", 160, 218, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("Inbound").Symbol("DC"))
            .Node("na-rodc01", "NA-RODC01", 160, 304, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Unknown).Subtitle("Branch").Symbol("RO"))
            .Node("eu-dc01", "EU-DC01", 850, 132, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("Schema Master").Symbol("GC"))
            .Node("ap-dc01", "AP-DC01", 850, 218, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Subtitle("High lag").Symbol("DC"))
            .Node("na-dc04", "NA-DC04", 850, 304, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).Subtitle("LDAP down").Symbol("DC"))
            .Edge("na-dc02-na-dc01", "na-dc02", "na-dc01", "LDAP OK", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Kerberos OK"))
            .Edge("na-dc03-na-dc01", "na-dc03", "na-dc01", "DNS OK", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("RPC"))
            .Edge("rodc-na-dc01", "na-rodc01", "na-dc01", "RODC", n => n.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("No recent bind"))
            .Edge("na-dc01-eu-dc01", "na-dc01", "eu-dc01", "72 ms", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("RPC"))
            .Edge("na-dc01-ap-dc01", "na-dc01", "ap-dc01", "168 ms", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Queue 18"))
            .Edge("na-dc01-na-dc04", "na-dc01", "na-dc04", "LDAP fail", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("DNS OK"))
            .UpdateEdge("na-dc02-na-dc01", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("na-dc03-na-dc01", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("rodc-na-dc01", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("na-dc01-eu-dc01", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("na-dc01-ap-dc01", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("na-dc01-na-dc04", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
    }

    private static TopologyChart BuildAdSitesHierarchy() {
        return new TopologyChart()
            .Id("visual-ad-sites-hierarchy")
            .Title("AD Sites Topology")
            .Subtitle("Hub-and-branch hierarchy with primary and backup site links.")
            .Viewport(new TopologyViewport(1180, 560, 28))
            .Legend(TopologyLegend.Default().NodeKind("Site", TopologyNodeKind.Branch, symbol: "S").NodeKind("Hub Site", TopologyNodeKind.Hub, symbol: "H").EdgeKind("Primary Link", TopologyEdgeKind.Link))
            .Node("amer-hub", "AMER-HUB", 160, 120, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Subtitle("New York").Symbol("H"))
            .Node("emea-hub", "EMEA-HUB", 500, 120, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Subtitle("London").Symbol("H"))
            .Node("apac-hub", "APAC-HUB", 840, 120, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Subtitle("Singapore").Symbol("H"))
            .Node("dallas", "Dallas", 80, 270, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).Subtitle("AMER").Symbol("S"))
            .Node("chicago", "Chicago", 190, 270, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).Subtitle("AMER").Symbol("S"))
            .Node("miami", "Miami", 300, 270, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).Subtitle("AMER").Symbol("S"))
            .Node("frankfurt", "Frankfurt", 430, 270, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).Subtitle("EMEA").Symbol("S"))
            .Node("paris", "Paris", 540, 270, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).Subtitle("EMEA").Symbol("S"))
            .Node("sydney", "Sydney", 770, 270, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).Subtitle("APAC").Symbol("S"))
            .Node("tokyo", "Tokyo", 880, 270, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).Subtitle("APAC").Symbol("S"))
            .Edge("amer-emea", "amer-hub", "emea-hub", "72 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight))
            .Edge("emea-apac", "emea-hub", "apac-hub", "168 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight))
            .Edge("amer-dallas", "amer-hub", "dallas", "IP", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy))
            .Edge("amer-chicago", "amer-hub", "chicago", "IP", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy))
            .Edge("amer-miami", "amer-hub", "miami", "backup", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning))
            .Edge("emea-frankfurt", "emea-hub", "frankfurt", "IP", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy))
            .Edge("emea-paris", "emea-hub", "paris", "IP", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy))
            .Edge("apac-sydney", "apac-hub", "sydney", "down", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Critical))
            .Edge("apac-tokyo", "apac-hub", "tokyo", "IP", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy))
            .UpdateEdge("amer-emea", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("emea-apac", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
    }


    private static TopologyChart BuildDirectoryHealthReplication() {
        return new TopologyChart()
            .Id("visual-directory-health-replication")
            .Title("AD Site / Replication Topology")
            .Subtitle("Directory health topology with compact DC lists and cross-site replication paths.")
            .Viewport(new TopologyViewport(1080, 520, 28))
            .Legend(TopologyLegend.Default().NodeKind("Site", TopologyNodeKind.Location, symbol: "S").NodeKind("Domain Controller", TopologyNodeKind.Server, symbol: "DC").EdgeKind("Replication", TopologyEdgeKind.Replication))
            .Group("KATOWICE-1", "KATOWICE-1", 220, 130, 240, 260, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("3 DCs"))
            .Group("KATOWICE-2", "KATOWICE-2", 700, 130, 240, 260, n => n.Status(TopologyHealthStatus.Warning).Subtitle("3 DCs"))
            .Node("dc-ktw1-01", "DC-KTW1-01", 250, 224, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("KATOWICE-1").Subtitle("192.168.241.4").Width(180).Height(48).Symbol("DC"))
            .Node("dc-ktw1-02", "DC-KTW1-02", 250, 286, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("KATOWICE-1").Subtitle("192.168.241.5").Width(180).Height(48).Symbol("DC"))
            .Node("dc-ktw1-04", "DC-KTW1-04", 250, 346, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).GroupId("KATOWICE-1").Subtitle("Kerberos warn").Width(180).Height(48).Symbol("DC"))
            .Node("dc-ktw2-01", "DC-KTW2-01", 730, 224, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("KATOWICE-2").Subtitle("192.168.242.4").Width(180).Height(48).Symbol("DC"))
            .Node("dc-ktw2-02", "DC-KTW2-02", 730, 286, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).GroupId("KATOWICE-2").Subtitle("Replication lag").Width(180).Height(48).Symbol("DC"))
            .Node("dc-ktw2-03", "DC-KTW2-03", 730, 346, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("KATOWICE-2").Subtitle("192.168.242.6").Width(180).Height(48).Symbol("DC"))
            .Edge("rep-1", "dc-ktw1-01", "dc-ktw2-01", "healthy · 1m ago", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight))
            .Edge("rep-2", "dc-ktw1-02", "dc-ktw2-02", "warning · 27m lag", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight))
            .Edge("rep-3", "dc-ktw1-04", "dc-ktw2-03", "healthy · 2m ago", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight))
            .UpdateEdge("rep-1", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("rep-2", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("rep-3", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
    }

    private static TopologyChart BuildServiceDependencyMap() {
        return new TopologyChart()
            .Id("visual-service-dependency-map")
            .Title("Service Dependency Map")
            .Subtitle("Generic service topology: upstream, service tier, stores, queues, ownership, and failed dependencies.")
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Viewport(new TopologyViewport(1180, 600, 28))
            .Legend((TopologyLegend?)null)
            .Node("dns", "DNS", 0, 0, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Symbol("DNS"))
            .Node("ldap", "LDAP", 0, 0, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Symbol("LDAP"))
            .Node("kerberos", "Kerberos", 0, 0, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Warning).Symbol("KRB"))
            .Node("api", "Directory API", 0, 0, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Symbol("API"))
            .Node("queue", "Probe Queue", 0, 0, n => n.Kind(TopologyNodeKind.Queue).Status(TopologyHealthStatus.Warning).Symbol("Q"))
            .Node("sql", "State Store", 0, 0, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Critical).Symbol("SQL"))
            .Node("team", "Ops Team", 0, 0, n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Healthy).Symbol("TM"))
            .Edge("dns-api", "dns", "api", "100%", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward))
            .Edge("ldap-api", "ldap", "api", "98.4%", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward))
            .Edge("krb-api", "kerberos", "api", "96.2%", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward))
            .Edge("api-queue", "api", "queue", "1,287", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward))
            .Edge("api-sql", "api", "sql", "P95 412 ms", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward))
            .Edge("team-api", "team", "api", "owns", n => n.Kind(TopologyEdgeKind.Ownership).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved));
    }

    private static TopologyChart BuildTeamHierarchyBuilder() {
        return new TopologyChart()
            .Id("visual-team-hierarchy-builder")
            .Title("Team Hierarchy Builder")
            .Subtitle("One hierarchy mixes standard, compact, and vertical descendant branches.")
            .Viewport(new TopologyViewport(1180, 620, 28))
            .Legend(TopologyLegend.Default()
                .NodeKind("Team", TopologyNodeKind.Team, symbol: "TM")
                .NodeKind("Person", TopologyNodeKind.Person, symbol: "U")
                .EdgeKind("Ownership", TopologyEdgeKind.Ownership))
            .Team("platform-team", "Platform Team", new[] {
                new TopologyTeamMember("marcel", "Marcel", "Founder") { Status = TopologyHealthStatus.Healthy, LayoutPolicy = TopologyHierarchyLayoutPolicy.Standard },
                new TopologyTeamMember("jeremiah", "Jeremiah", "Head of Sales") { ParentId = "marcel", Status = TopologyHealthStatus.Healthy, LayoutPolicy = TopologyHierarchyLayoutPolicy.Vertical },
                new TopologyTeamMember("deniz", "Deniz", "Project Manager") { ParentId = "marcel", Status = TopologyHealthStatus.Healthy, LayoutPolicy = TopologyHierarchyLayoutPolicy.Compact },
                new TopologyTeamMember("ersad", "Ersad", "Product Designer") { ParentId = "deniz", Status = TopologyHealthStatus.Healthy },
                new TopologyTeamMember("pawel", "Pawel", "Illustration Designer") { ParentId = "deniz", Status = TopologyHealthStatus.Warning },
                new TopologyTeamMember("darius", "Darius", "Illustration Designer") { ParentId = "deniz", Status = TopologyHealthStatus.Healthy },
                new TopologyTeamMember("ruben", "Ruben", "Head of Branding") { ParentId = "deniz", Status = TopologyHealthStatus.Healthy },
                new TopologyTeamMember("emre", "Emre", "Product Designer") { ParentId = "deniz", Status = TopologyHealthStatus.Healthy },
                new TopologyTeamMember("halil", "Halil", "Product Designer") { ParentId = "deniz", Status = TopologyHealthStatus.Warning },
                new TopologyTeamMember("choirul", "Choirul", "Product Designer") { ParentId = "deniz", Status = TopologyHealthStatus.Healthy },
                new TopologyTeamMember("vipul", "Vipul", "Frontend Developer") { ParentId = "jeremiah", Status = TopologyHealthStatus.Healthy },
                new TopologyTeamMember("karan", "Karan", "Frontend Developer") { ParentId = "jeremiah", Status = TopologyHealthStatus.Critical },
                new TopologyTeamMember("vishesh", "Vishesh", "Brand Designer") { ParentId = "jeremiah", Status = TopologyHealthStatus.Healthy },
                new TopologyTeamMember("kacper", "Kacper", "Motion Designer") { ParentId = "jeremiah", Status = TopologyHealthStatus.Healthy }
            }, new TopologyTeamOptions { MaxLevel = 3 });
    }

    private static TopologyChart BuildDirectoryLevelWindow() {
        return new TopologyChart()
            .Id("visual-directory-level-window")
            .Title("Directory Level Window")
            .Subtitle("Levels 2..3 with forest and domain kept as breadcrumb context.")
            .Viewport(new TopologyViewport(1180, 560, 28))
            .Legend(TopologyLegend.Default()
                .NodeKind("Forest / Domain", TopologyNodeKind.Namespace, symbol: "DOM")
                .NodeKind("Group", TopologyNodeKind.Team, symbol: "GRP")
                .NodeKind("User", TopologyNodeKind.Person, symbol: "U")
                .EdgeKind("Membership", TopologyEdgeKind.Membership))
            .Hierarchy(new[] {
                new TopologyHierarchyItem("forest", "evotec.xyz") { Kind = TopologyNodeKind.Namespace, IconId = "forest", Symbol = "FOR", Subtitle = "Forest" },
                new TopologyHierarchyItem("domain", "ad.evotec.xyz", "forest") { Kind = TopologyNodeKind.Namespace, IconId = "domain", Symbol = "DOM", Subtitle = "Domain" },
                new TopologyHierarchyItem("domain-admins", "Domain Admins", "domain") { Kind = TopologyNodeKind.Team, IconId = "team", Symbol = "DA", Status = TopologyHealthStatus.Critical, Subtitle = "Privileged group" },
                new TopologyHierarchyItem("enterprise-admins", "Enterprise Admins", "domain") { Kind = TopologyNodeKind.Team, IconId = "team", Symbol = "EA", Status = TopologyHealthStatus.Warning, Subtitle = "Privileged group" },
                new TopologyHierarchyItem("schema-admins", "Schema Admins", "domain") { Kind = TopologyNodeKind.Team, IconId = "team", Symbol = "SA", Subtitle = "Privileged group" },
                new TopologyHierarchyItem("przemyslaw", "Przemyslaw Klys", "domain-admins") { Kind = TopologyNodeKind.Person, IconId = "person", Symbol = "U", Status = TopologyHealthStatus.Warning, Subtitle = "Direct member" },
                new TopologyHierarchyItem("administrator", "Administrator", "enterprise-admins") { Kind = TopologyNodeKind.Person, IconId = "person", Symbol = "U", Status = TopologyHealthStatus.Critical, Subtitle = "Nested member" },
                new TopologyHierarchyItem("svc-backup", "svc_backup", "schema-admins") { Kind = TopologyNodeKind.Person, IconId = "operator", Symbol = "SVC", Subtitle = "Service account" },
                new TopologyHierarchyItem("admin-ws", "Admin Workstation", "przemyslaw") { Kind = TopologyNodeKind.Endpoint, IconId = "desktop", Symbol = "PC", Status = TopologyHealthStatus.Warning, Subtitle = "Level 4 hidden" }
            }, new TopologyHierarchyOptions { MinLevel = 2, MaxLevel = 3, IncludeAncestorContext = true, NodeDisplayMode = TopologyNodeDisplayMode.Tile, EdgeKind = TopologyEdgeKind.Membership, EdgeStatus = TopologyHealthStatus.Healthy });
    }

    private static Chart BuildGeographicRegionMap() {
        return new Chart()
            .Title("Geographic Topology View")
            .Subtitle("Map-backed region markers and WAN route overlays for HtmlForgeX-hosted region panels")
            .Theme(VisualTheme.Graphite())
            .Size(800, 420)
            .Legend(false)
            .Map(m => m.Viewport(ChartMapViewport.World()))
            .DataLabels()
            .FormatValuesBy(value => value.ToString("0", CultureInfo.InvariantCulture) + " sites")
            .DottedMap("Regions", new[] {
                new ChartMapPoint("AMER", -98.5795, 39.8283, 47, ChartColor.FromRgb(22, 163, 74)),
                new ChartMapPoint("EMEA", 10.0, 50.0, 56, ChartColor.FromRgb(37, 99, 235)),
                new ChartMapPoint("APAC", 103.8198, 1.3521, 39, ChartColor.FromRgb(124, 58, 237))
            })
            .MapConnectorBetweenPoints("AMER to EMEA 68 ms", "AMER", "EMEA", ChartColor.FromRgb(22, 163, 74))
            .MapConnectorBetweenPoints("EMEA to APAC 92 ms", "EMEA", "APAC", ChartColor.FromRgb(239, 68, 68))
            .MapConnectorBetweenPoints("AMER to APAC 142 ms", "AMER", "APAC", ChartColor.FromRgb(245, 158, 11));
    }

    private static Chart BuildSiteDistributionMap() {
        return new Chart()
            .Title("Sites by Geography")
            .Subtitle("Weighted dotted map with healthy/degraded/down site markers")
            .Theme(VisualTheme.Graphite())
            .Size(800, 420)
            .Legend(false)
            .Map(m => m.Viewport(ChartMapViewport.World()))
            .DataLabels()
            .FormatValuesBy(value => value.ToString("0", CultureInfo.InvariantCulture) + " sites")
            .DottedMap("Sites", new[] {
                new ChartMapPoint("New York", -74.006, 40.7128, 18, ChartColor.FromRgb(22, 163, 74)),
                new ChartMapPoint("Chicago", -87.6298, 41.8781, 8, ChartColor.FromRgb(245, 158, 11)),
                new ChartMapPoint("London", -0.1276, 51.5072, 22, ChartColor.FromRgb(37, 99, 235)),
                new ChartMapPoint("Frankfurt", 8.6821, 50.1109, 14, ChartColor.FromRgb(245, 158, 11)),
                new ChartMapPoint("Singapore", 103.8198, 1.3521, 15, ChartColor.FromRgb(124, 58, 237)),
                new ChartMapPoint("Sydney", 151.2093, -33.8688, 8, ChartColor.FromRgb(239, 68, 68))
            })
            .MapConnectorBetweenPoints("New York to London", "New York", "London", ChartColor.FromRgb(22, 163, 74))
            .MapConnectorBetweenPoints("London to Singapore", "London", "Singapore", ChartColor.FromRgb(245, 158, 11))
            .MapConnectorBetweenPoints("Singapore to Sydney", "Singapore", "Sydney", ChartColor.FromRgb(239, 68, 68));
    }

    private static Chart BuildWanLatencyMap() {
        return new Chart()
            .Title("Top Cross-Region Links")
            .Subtitle("WAN latency routes rendered as a reusable map chart")
            .Theme(VisualTheme.Graphite())
            .Size(800, 420)
            .Legend(false)
            .Map(m => m.Viewport(ChartMapViewport.World()))
            .DataLabels()
            .DottedMap("Hubs", new[] {
                new ChartMapPoint("Dallas", -96.797, 32.7767, ChartColor.FromRgb(22, 163, 74)),
                new ChartMapPoint("Frankfurt", 8.6821, 50.1109, ChartColor.FromRgb(37, 99, 235)),
                new ChartMapPoint("Singapore", 103.8198, 1.3521, ChartColor.FromRgb(124, 58, 237)),
                new ChartMapPoint("Sydney", 151.2093, -33.8688, ChartColor.FromRgb(239, 68, 68))
            })
            .MapConnectorBetweenPoints("Dallas to Frankfurt 68 ms", "Dallas", "Frankfurt", ChartColor.FromRgb(22, 163, 74))
            .MapConnectorBetweenPoints("Frankfurt to Singapore 92 ms", "Frankfurt", "Singapore", ChartColor.FromRgb(239, 68, 68))
            .MapConnectorBetweenPoints("Singapore to Sydney 142 ms", "Singapore", "Sydney", ChartColor.FromRgb(245, 158, 11));
    }

    private static void AddSiteDots(TopologyChart chart, string prefix, double x, double y, int count, TopologyHealthStatus status) {
        for (var i = 0; i < count; i++) {
            var col = i % 4;
            var row = i / 4;
            chart.Node(prefix + "-" + (i + 1).ToString(CultureInfo.InvariantCulture), "DC " + (i + 1).ToString(CultureInfo.InvariantCulture), x + col * 42, y + row * 34, node => node.Kind(TopologyNodeKind.Server).Status(status).GroupId(prefix).Width(11).Height(11).Symbol("DC"))
                .UpdateNode(prefix + "-" + (i + 1).ToString(CultureInfo.InvariantCulture), n => n.DisplayMode(TopologyNodeDisplayMode.Dot).Badge((string?)null));
            if (i > 0 && col != 0) {
                chart.Edge(prefix + "-mesh-" + i.ToString(CultureInfo.InvariantCulture), prefix + "-" + i.ToString(CultureInfo.InvariantCulture), prefix + "-" + (i + 1).ToString(CultureInfo.InvariantCulture), node => node.Kind(TopologyEdgeKind.Replication).Status(status).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
                    .UpdateEdge(prefix + "-mesh-" + i.ToString(CultureInfo.InvariantCulture), e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
                    .UpdateEdge(prefix + "-mesh-" + i.ToString(CultureInfo.InvariantCulture), e => e.Muted());
            }
        }
    }

    private static void AddSiteAnchors(TopologyChart chart, string prefix, double x, double y, double dx, double dy, int count) {
        for (var i = 0; i < count; i++) AddSiteAnchor(chart, prefix + "-" + (i + 1).ToString(CultureInfo.InvariantCulture), x + dx * i, y + dy * i);
    }

    private static void AddSiteAnchor(TopologyChart chart, string id, double x, double y) {
        chart.Node(id, id, x, y, node => node.Kind(TopologyNodeKind.Generic).Status(TopologyHealthStatus.Unknown).Width(1).Height(1))
            .UpdateNode(id, n => n.DisplayMode(TopologyNodeDisplayMode.Hidden).Badge((string?)null));
    }

    private static void AddReplicationFan(TopologyChart chart, string hubId, string sitePrefix, int start, int count, TopologyHealthStatus status, TopologyEdgePort sourcePort, TopologyEdgePort targetPort) {
        for (var i = start; i < start + count; i++) {
            var edgeId = sitePrefix + "-fan-" + i.ToString(CultureInfo.InvariantCulture);
            chart.Edge(edgeId, hubId, sitePrefix + "-" + i.ToString(CultureInfo.InvariantCulture), n => n.Kind(TopologyEdgeKind.Replication).Status(status).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
                .UpdateEdge(edgeId, e => e.SourcePort(sourcePort).TargetPort(targetPort))
                .UpdateEdge(edgeId, e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
                .UpdateEdge(edgeId, e => e.Emphasis(TopologyEdgeEmphasis.Subtle));
        }
    }

    private static void SaveTopology(string target, List<VisualArtifact> artifacts, string name, TopologyChart chart, string title, string notes, TopologyRenderOptions? options = null, TopologyMotionOptions? motion = null) {
        if (motion != null) {
            var presentation = chart.Motion(motion, options);
            File.WriteAllText(Path.Combine(target, name + ".svg"), presentation.ToSvg());
            File.WriteAllText(Path.Combine(target, name + ".html"), presentation.ToHtml());
            File.WriteAllBytes(Path.Combine(target, name + ".png"), presentation.ToPng());
            File.WriteAllBytes(Path.Combine(target, name + ".gif"), presentation.ToGif());
            File.WriteAllBytes(Path.Combine(target, name + ".apng"), presentation.ToApng());
        } else {
            chart.Save(Path.Combine(target, name + ".svg"), options);
            if (options?.Html.Interactions == true) chart.SaveInteractiveHtml(Path.Combine(target, name + ".html"), options);
            else chart.Save(Path.Combine(target, name + ".html"), options);
            chart.Save(Path.Combine(target, name + ".png"), options);
        }
        artifacts.Add(new VisualArtifact(name, title, "topology", notes, motion != null, motion != null));
    }

    private static void SaveMap(string target, List<VisualArtifact> artifacts, string name, Chart chart, string title, string notes) {
        chart.Raster(p => p.OutputScale((int)ChartRasterScale.Retina));
        chart.Save(Path.Combine(target, name + ".svg"));
        chart.Save(Path.Combine(target, name + ".html"));
        chart.Save(Path.Combine(target, name + ".png"));
        artifacts.Add(new VisualArtifact(name, title, "map", notes));
    }

}
