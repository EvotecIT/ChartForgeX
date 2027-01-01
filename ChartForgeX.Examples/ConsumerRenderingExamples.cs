using ChartForgeX.Topology;
using ChartForgeX.Primitives;
using ChartForgeX.VisualArtifacts;
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Mermaid;
using ChartForgeX.Themes;
using ChartForgeX.VisualBlocks;

/// <summary>Small consumer repros for reviewing SVG and native PNG together.</summary>
public static class ConsumerRenderingExamples {
    /// <summary>Writes the reported consumer cases without changing their source data.</summary>
    public static void Write(string output) {
        Directory.CreateDirectory(output);
        var generatedNames = new List<string>();
        void SaveExample(string name, string svg, byte[] png) {
            Save(output, name, svg, png);
            generatedNames.Add(name);
        }
        var flow = "flowchart TD\n alert([Alert raised]) --> triage{Known issue?}\n triage -->|yes| runbook[Run the runbook]\n triage -->|no| owner[Page the service owner]\n runbook --> verify[Verify recovery]\n owner --> fix[Ship a fix]\n fix --> verify";
        var sources = new Dictionary<string, string> {
            ["sequence"] = "sequenceDiagram\n participant App\n participant IdP as Identity provider\n App->>IdP: Authorization request\n alt valid token\n IdP-->>App: Success\n else expired token\n IdP-->>App: Sign in again\n end",
            ["flow-td"] = flow,
            ["flow-lr"] = flow.Replace("flowchart TD", "flowchart LR") + "\n verify --> close((Close))",
            ["flow-branching-skip"] = "flowchart TD\n start[Alert] --> decision{Known issue?}\n decision -->|yes| short[Use runbook]\n decision -->|no| investigate[Investigate service]\n short --> verify[Verify recovery]\n investigate --> verify\n start -. escalation bypass .-> verify\n classDef oncall color:#ef4444,fill:#111827,stroke:#64748b\n class investigate oncall",
            ["state"] = "stateDiagram-v2\n [*] --> Draft\n Draft --> Review: submit\n Review --> Draft: request changes\n Review --> Approved: approve\n Approved --> Published: release\n Published --> [*]"
        };
        foreach (var pair in sources) {
            var result = MermaidRenderer.Render(pair.Value);
            if (result.HasErrors) throw new InvalidOperationException(string.Join("; ", result.Diagnostics.Select(d => d.Message)));
            SaveExample( pair.Key, result.Artifact!.ToSvg(StandaloneSvg), result.Artifact!.ToPng());
            var dark = MermaidRenderer.Render("%%{init: {'theme':'dark'}}%%\n" + pair.Value);
            if (dark.HasErrors) throw new InvalidOperationException("Cannot render dark " + pair.Key);
            SaveExample( pair.Key + "-dark", dark.Artifact!.ToSvg(StandaloneSvg), dark.Artifact!.ToPng());
            if (result.Artifact!.Model is TopologyChart fit) {
                fit.Viewport(new TopologyViewport(520, 260, 12));
                var options = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false };
                SaveExample( pair.Key + "-fit", fit.ToSvg(options), fit.ToPng(options));
            }
        }
        var primaryBranchCase = new SequenceArtifact("sequence-primary-case").Width(600).Height(375)
            .Participant("client", "Client").Participant("service", "Service")
            .Message("client", "service", "Request")
            .Block(SequenceArtifactBlockKind.Alt, "Success", 0, 1)
            .Branch(SequenceArtifactBlockKind.Alt, "PRIMARY", "Success", 0, 1);
        var preparedPrimaryBranchCase = primaryBranchCase.Prepare(new VisualRenderContext(
            new VisualLayoutOptions(new VisualSize(600, 375)), frame: new VisualFrame(showLegend: false)));
        SaveExample("sequence-primary-branch-case", preparedPrimaryBranchCase.ToSvg(), preparedPrimaryBranchCase.ToPng());
        var wideFlow = MermaidRenderer.Render("%%{init: {'theme':'dark'}}%%\n" + flow.Replace("flowchart TD", "flowchart LR"), new MermaidRenderOptions {
            Flowchart = new MermaidFlowchartRenderOptions { Width = 3440, Height = 1440 }
        });
        if (wideFlow.HasErrors) throw new InvalidOperationException("Cannot render the wide Mermaid flowchart example.");
        SaveExample("flow-wide-panel-dark", wideFlow.Artifact!.ToSvg(StandaloneSvg), wideFlow.Artifact!.ToPng());
        var actorColor = MermaidRenderer.Render("flowchart LR\n A[Escalation] --> B[Response]\n classDef oncall color:#ef4444,fill:#111827,stroke:#64748b\n class A oncall");
        if (actorColor.HasErrors) throw new InvalidOperationException("Cannot render the Mermaid actor label-color example.");
        if (actorColor.Artifact!.Model is not TopologyChart actorChart)
            throw new InvalidOperationException("The Mermaid actor label-color example did not produce a topology chart.");
        actorChart.Nodes.Single(node => node.Id == "A").Shape = TopologyNodeShape.Actor;
        SaveExample("flow-class-color-actor", actorChart.ToSvg(), actorChart.ToPng());
        var fittedActorOptions = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false };
        actorChart.Viewport(new TopologyViewport(480, 260, 12));
        SaveExample("topology-fit-actor-caption", actorChart.ToSvg(fittedActorOptions), actorChart.ToPng(fittedActorOptions));
        actorChart.Nodes.Single(node => node.Id == "A").Shape = null;
        actorChart.Nodes.Single(node => node.Id == "A").DisplayMode = TopologyNodeDisplayMode.Tile;
        var highlightOptions = new TopologyRenderOptions { IncludeLegend = false, DimmedOpacity = .5 };
        highlightOptions.HighlightNodeIds.Add("B");
        SaveExample("flow-class-color-highlight-dimming", actorChart.ToSvg(highlightOptions), actorChart.ToPng(highlightOptions));
        var topology = new TopologyChart().Viewport(new TopologyViewport(680, 330)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("edge", "Edge").Group("core", "Core")
            .Node("gw", "PAW-ADM-03", n => n.Kind(TopologyNodeKind.Network).GroupId("edge"))
            .Node("api", "Application API", n => n.Kind(TopologyNodeKind.Service).GroupId("core"))
            .Node("db", "SQL database", n => n.Kind(TopologyNodeKind.Database).GroupId("core"))
            .Edge("gw-api", "gw", "api", "HTTPS").Edge("api-db", "api", "db", "SQL");
        SaveExample( "layered-groups", topology.ToSvg(), topology.ToPng());
        var fittedTopologyOptions = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false };
        SaveExample("topology-fit-layered-groups", topology.ToSvg(fittedTopologyOptions), topology.ToPng(fittedTopologyOptions));
        var longRoute = new TopologyChart().Viewport(new TopologyViewport(1200, 800)).Legend((TopologyLegend?)null).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight).Group("a", "A").Group("b", "B")
            .Node("one", "One", n => n.GroupId("a")).Node("middle", "Middle", n => n.GroupId("a"))
            .Node("last", "Last", n => n.GroupId("a")).Node("other", "Other", n => n.GroupId("b"))
            .Edge("first", "one", "middle").Edge("second", "middle", "last").Edge("skip", "one", "last", "Bypass");
        SaveExample( "layered-group-long-edge", longRoute.ToSvg(), longRoute.ToPng());
        SaveExample("topology-fit-layered-group-long-edge", longRoute.ToSvg(fittedTopologyOptions), longRoute.ToPng(fittedTopologyOptions));
        var reversedGroups = new TopologyChart().Viewport(new TopologyViewport(300, 330)).Legend((TopologyLegend?)null).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight).Group("b", "B").Group("a", "A")
            .Node("source", "Source", n => n.GroupId("a")).Node("target", "Target", n => n.GroupId("b")).Edge("link", "source", "target");
        SaveExample( "layered-group-declaration-order", reversedGroups.ToSvg(), reversedGroups.ToPng());
        var wideGrid = new TopologyChart().Viewport(new TopologyViewport(1200, 260)).Legend((TopologyLegend?)null).LayoutMode(TopologyLayoutMode.GroupGrid)
            .Group("site-a", "Primary authentication and directory services").Group("site-b", "Secondary recovery services")
            .Node("dc1", "DC01", n => n.GroupId("site-a")).Node("dns1", "DNS and catalog", n => n.GroupId("site-a"))
            .Node("dc2", "DC02", n => n.GroupId("site-b")).Node("backup", "Recovery coordinator", n => n.GroupId("site-b"))
            .Edge("skip-grid", "dc1", "backup", "Site failover");
        var wideGridOptions = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false };
        SaveExample( "topology-group-grid-wide-short", wideGrid.ToSvg(wideGridOptions), wideGrid.ToPng(wideGridOptions));
        var growing = new TopologyChart().Viewport(new TopologyViewport(1300, 560)).Legend((TopologyLegend?)null).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight).Node("gateway", "Gateway")
            .Node("identity", "Identity service").Edge("request", "gateway", "identity", "HTTPS");
        var growingOptions = new TopologyRenderOptions { FitContentToViewport = true, IncludeTitle = false, IncludeLegend = false, IncludeIconLabels = true };
        SaveExample( "topology-fit-growth", growing.ToSvg(growingOptions), growing.ToPng(growingOptions));
        var shapedPorts = new TopologyChart().Viewport(new TopologyViewport(900, 360)).LayoutMode(TopologyLayoutMode.Manual).Legend((TopologyLegend?)null)
            .Node("source", "Source", 70, 90, n => n.Width(140).Height(120))
            .Node("target", "Target", 650, 90, n => n.Width(140).Height(120))
            .NodePort("source", "upper", TopologyEdgePort.Right, .2)
            .NodePort("target", "lower", TopologyEdgePort.Left, .8)
            .Edge("link", "source", "target", "HTTPS").UpdateEdge("link", e => e.SourcePortId("upper").TargetPortId("lower"));
        shapedPorts.Nodes[0].Shape = TopologyNodeShape.Diamond;
        shapedPorts.Nodes[1].Shape = TopologyNodeShape.Diamond;
        SaveExample("topology-fit-shaped-named-ports", shapedPorts.ToSvg(fittedTopologyOptions), shapedPorts.ToPng(fittedTopologyOptions));
        var artworkFallback = new TopologyChart().Viewport(new TopologyViewport(460, 240, 8)).Legend((TopologyLegend?)null)
            .Node("fallback", "Artwork fallback caption", 12, 10, n => n.Artwork(TopologyIconArtwork.Image("data:image/png;base64,AA=="), TopologyNodeDisplayMode.Artwork).Width(88).Height(52));
        SaveExample("topology-fit-artwork-fallback-caption", artworkFallback.ToSvg(fittedTopologyOptions), artworkFallback.ToPng(fittedTopologyOptions));
        var sharedTrunk = new TopologyChart().Viewport(new TopologyViewport(900, 460)).LayoutMode(TopologyLayoutMode.Manual).Legend((TopologyLegend?)null)
            .Node("target", "Service", 700, 180, n => n.Width(100).Height(44))
            .Node("north", "North input", 100, 60, n => n.Width(100).Height(44))
            .Node("middle", "Middle input", 100, 180, n => n.Width(100).Height(44))
            .Node("south", "South input", 100, 300, n => n.Width(100).Height(44))
            .Edge("north-link", "north", "target", "HTTPS").Edge("middle-link", "middle", "target", "HTTPS")
            .Edge("south-link", "south", "target", "HTTPS");
        foreach (var edge in sharedTrunk.Edges) edge.Routing = TopologyEdgeRouting.ObstacleAvoidingOrthogonal;
        var sharedTrunkOptions = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false, ShareIncomingTrunks = true };
        SaveExample("topology-fit-shared-trunk", sharedTrunk.ToSvg(sharedTrunkOptions), sharedTrunk.ToPng(sharedTrunkOptions));
        var groupedRanks = new TopologyChart().Viewport(new TopologyViewport(1400, 620)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight).Legend((TopologyLegend?)null)
            .Group("group", "Grouped services")
            .Node("source-a", "Source A").Node("source-b", "Source B")
            .Node("group-one", "Grouped one", n => n.GroupId("group")).Node("peer-one", "Peer one")
            .Node("group-two", "Grouped two", n => n.GroupId("group")).Node("peer-two", "Peer two")
            .Node("target-a", "Target A").Node("target-b", "Target B")
            .Edge("source-a-group", "source-a", "group-one").Edge("source-b-peer", "source-b", "peer-one")
            .Edge("group-to-peer", "group-one", "peer-two").Edge("peer-to-group", "peer-one", "group-two")
            .Edge("group-target", "group-two", "target-a").Edge("peer-target", "peer-two", "target-b");
        SaveExample("topology-layered-ungrouped-rank-compaction", groupedRanks.ToSvg(), groupedRanks.ToPng());
        var selectedRoute = new TopologyChart().Viewport(new TopologyViewport(560, 320)).LayoutMode(TopologyLayoutMode.Manual).Legend((TopologyLegend?)null)
            .Node("source", "Source", 70, 130, n => n.Width(100).Height(64)).Node("target", "Target", 390, 130, n => n.Width(100).Height(64))
            .Edge("link", "source", "target", "Selected route").EdgeWaypoints("link", new ChartPoint(260, 18));
        var selectedRouteOptions = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false };
        selectedRouteOptions.SelectedEdgeIds.Add("link");
        SaveExample("topology-fit-selected-route-stroke", selectedRoute.ToSvg(selectedRouteOptions), selectedRoute.ToPng(selectedRouteOptions));
        var namedPorts = new TopologyChart().Viewport(new TopologyViewport(900, 340)).LayoutMode(TopologyLayoutMode.Manual).Legend((TopologyLegend?)null)
            .Node("source", "Source", 50, 70, n => n.Width(130).Height(72)).Node("target", "Target", 390, 70, n => n.Width(130).Height(72))
            .NodePort("source", "upper", TopologyEdgePort.Right, 0.2).NodePort("target", "lower", TopologyEdgePort.Left, 0.8)
            .Edge("link", "source", "target", "HTTPS").UpdateEdge("link", e => e.SourcePortId("upper").TargetPortId("lower"));
        SaveExample("topology-fit-named-ports", namedPorts.ToSvg(fittedTopologyOptions), namedPorts.ToPng(fittedTopologyOptions));
        var portFanOut = new TopologyChart().Viewport(new TopologyViewport(900, 400)).LayoutMode(TopologyLayoutMode.Manual).Legend((TopologyLegend?)null)
            .Node("source", "Source", 50, 150, n => n.Width(120).Height(72))
            .Node("upper", "Upper target", 420, 40, n => n.Width(120).Height(72))
            .Node("lower", "Lower target", 420, 270, n => n.Width(120).Height(72))
            .Edge("upper-link", "source", "upper", "Primary").Edge("lower-link", "source", "lower", "Backup");
        SaveExample("topology-fit-port-fanout", portFanOut.ToSvg(fittedTopologyOptions), portFanOut.ToPng(fittedTopologyOptions));
        foreach (var mode in new[] { TopologyNodeDisplayMode.Tile, TopologyNodeDisplayMode.Icon }) {
            var badge = new TopologyChart().Viewport(new TopologyViewport(720, 300)).LayoutMode(TopologyLayoutMode.Layered)
                .LayoutDirection(TopologyLayoutDirection.TopToBottom).Legend((TopologyLegend?)null)
                .Node("one", "Database cluster").Node("two", "Directory service")
                .Node("three", "Recovery controller").Edge("first", "one", "two").Edge("second", "two", "three");
            foreach (var node in badge.Nodes) { node.DisplayMode = mode; node.Badge = "CRITICAL STATUS"; }
            SaveExample("topology-fit-external-badge-" + mode.ToString().ToLowerInvariant(), badge.ToSvg(growingOptions), badge.ToPng(growingOptions));
        }
        var endpointLabels = new TopologyChart().Viewport(new TopologyViewport(900, 360)).LayoutMode(TopologyLayoutMode.Manual).Legend((TopologyLegend?)null)
            .Node("source", "Source", 120, 100, n => n.Width(80).Height(60)).Node("target", "Target", 330, 100, n => n.Width(80).Height(60))
            .Edge("link", "source", "target").UpdateEdge("link", e => e.SourceLabel("Long source relationship label").TargetLabel("Long target relationship label"));
        SaveExample("topology-fit-endpoint-labels", endpointLabels.ToSvg(fittedTopologyOptions), endpointLabels.ToPng(fittedTopologyOptions));
        var selectedStroke = new TopologyChart().Viewport(new TopologyViewport(520, 260)).LayoutMode(TopologyLayoutMode.Manual).Legend((TopologyLegend?)null)
            .Group("selected-group", "Selected group", 24, 24, 240, 150)
            .Node("selected", "Selected service", 30, 30, n => n.GroupId("selected-group").Width(160).Height(84));
        var selectedStrokeOptions = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false };
        selectedStrokeOptions.SelectedNodeIds.Add("selected");
        selectedStrokeOptions.SelectedGroupIds.Add("selected-group");
        SaveExample("topology-fit-selected-stroke", selectedStroke.ToSvg(selectedStrokeOptions), selectedStroke.ToPng(selectedStrokeOptions));
        var fittedCloud = new TopologyChart().Viewport(new TopologyViewport(560, 300)).LayoutMode(TopologyLayoutMode.Manual).Legend((TopologyLegend?)null)
            .Node("cloud", "Cloud service", 10, 10, n => n.Width(180).Height(120));
        fittedCloud.Nodes[0].Shape = TopologyNodeShape.Cloud;
        var fittedCloudOptions = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false, IncludeNodeLabels = false };
        SaveExample("topology-fit-cloud-shape", fittedCloud.ToSvg(fittedCloudOptions), fittedCloud.ToPng(fittedCloudOptions));
        var unwrappedLabel = new TopologyChart().Viewport(new TopologyViewport(520, 260)).LayoutMode(TopologyLayoutMode.Manual).Legend((TopologyLegend?)null)
            .Node("service", "A long service label that stays on one line", 40, 80, n => n.Width(260).Height(72));
        var unwrappedOptions = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false, WrapNodeLabels = false };
        SaveExample("topology-fit-unwrapped-label", unwrappedLabel.ToSvg(unwrappedOptions), unwrappedLabel.ToPng(unwrappedOptions));
        var packedGroup = new TopologyChart().Viewport(new TopologyViewport(1000, 520)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight).Group("fixed", "Fixed shell", 0, 0, 520, 360)
            .Group("automatic", "Automatic shell").Node("fixed-node", "Fixed member", n => n.GroupId("fixed"))
            .Node("automatic-node", "Automatic member", n => n.GroupId("automatic")).Edge("link", "fixed-node", "automatic-node");
        packedGroup.Groups[0].X = 0; // Pins the shell; a size alone is only a minimum.
        SaveExample("topology-layered-single-automatic-group", packedGroup.ToSvg(), packedGroup.ToPng());
        var reverseFlowGroup = new TopologyChart().Viewport(new TopologyViewport(1000, 520)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.RightToLeft)
            .Group("fixed", "Fixed shell", 0, 0, 520, 360).Group("automatic", "Automatic shell")
            .Node("fixed-node", "Fixed member", n => n.GroupId("fixed")).Node("automatic-node", "Automatic member", n => n.GroupId("automatic"));
        reverseFlowGroup.Groups[0].X = 0; // Pins the shell; a size alone is only a minimum.
        SaveExample("topology-layered-rtl-automatic-group", reverseFlowGroup.ToSvg(), reverseFlowGroup.ToPng());
        var interleavedGroup = new TopologyChart().Viewport(new TopologyViewport(1200, 620)).Legend((TopologyLegend?)null).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("before", "Explicit before", 300, 0, 220, 300).Group("middle", "Automatic middle")
            .Group("after", "Explicit after", 0, 0, 220, 300)
            .Node("before-node", "Before", 350, 90, n => n.GroupId("before").Width(120).Height(64)).Node("middle-node", "Middle", n => n.GroupId("middle"))
            .Node("after-node", "After", 50, 90, n => n.GroupId("after").Width(120).Height(64))
            .Edge("first", "before-node", "middle-node").Edge("second", "middle-node", "after-node");
        SaveExample("topology-layered-interleaved-explicit-groups", interleavedGroup.ToSvg(), interleavedGroup.ToPng());
        var labelColorModes = new TopologyChart().Viewport(new TopologyViewport(1120, 260)).LayoutMode(TopologyLayoutMode.Manual).Legend((TopologyLegend?)null)
            .Node("card", "Card label", 20, 60, n => n.Width(150).Height(70)).Node("shape", "Shape label", 230, 60, n => n.Width(150).Height(70))
            .Node("icon", "Icon label", 440, 60, n => n.Width(150).Height(70)).Node("tile", "Tile label", 650, 60, n => n.Width(150).Height(70))
            .Node("diagram", "Diagram label", 860, 60, n => n.Width(150).Height(70));
        labelColorModes.Nodes[1].Shape = TopologyNodeShape.Diamond;
        labelColorModes.Nodes[2].DisplayMode = TopologyNodeDisplayMode.Icon;
        labelColorModes.Nodes[3].DisplayMode = TopologyNodeDisplayMode.Tile;
        labelColorModes.Nodes[4].Shape = TopologyNodeShape.Actor;
        foreach (var node in labelColorModes.Nodes) node.LabelColor = ChartColor.FromHex("#ef4444").WithCssVariable("--host-label");
        var labelColorOptions = new TopologyRenderOptions {
            IncludeLegend = false, IncludeIconLabels = true,
            SvgColorVariables = new SvgColorVariables().Add("--host-label", ChartColor.FromHex("#ef4444"), ChartForgeX.Themes.SvgColorRole.Text)
        };
        labelColorOptions.HighlightNodeIds.Add("card");
        SaveExample("topology-label-colors-all-modes", labelColorModes.ToSvg(labelColorOptions), labelColorModes.ToPng(labelColorOptions));
        foreach (var mode in new[] { TopologyNodeDisplayMode.Tile, TopologyNodeDisplayMode.Icon }) {
            var captions = new TopologyChart().Viewport(new TopologyViewport(520, 150)).LayoutMode(TopologyLayoutMode.Layered)
                .LayoutDirection(TopologyLayoutDirection.TopToBottom)
                .Node("one", "Primary directory controller")
                .Node("two", "Secondary directory controller")
                .Node("three", "Recovery services controller")
                .Edge("first", "one", "two").Edge("second", "two", "three");
            foreach (var node in captions.Nodes) node.DisplayMode = mode;
            SaveExample("topology-fit-captions-" + mode.ToString().ToLowerInvariant(), captions.ToSvg(growingOptions), captions.ToPng(growingOptions));
        }
        foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark }) {
            var suffix = mode.ToString().ToLowerInvariant();
            var radar = new Chart().Theme(VisualTheme.Graphite()).ThemeMode(mode).Size(600, 369)
                .XLabels("Mail auth", "DNSSEC", "TLS", "CT", "Policy", "Monitoring")
                .Radar("Current", new[] { 78d, 62, 74, 80, 70, 66 }.Select((v, i) => new ChartPoint(i + 1, v)).ToArray())
                .Radar("Target", Enumerable.Range(1, 6).Select(i => new ChartPoint(i, 80)).ToArray());
            SaveExample( "radar-" + suffix, radar.ToSvg(), radar.ToPng());
            var card = new MetricCard().Theme(VisualTheme.Graphite()).ThemeMode(mode).Size(330, 150).Padding(0)
                .Metric("CPU", "38").Tone(Tone.Info).Symbol("CPU")
                .MiniSparkline(new[] { 12d, 24, 18, 38, 27, 38 });
            SaveExample( "metric-" + suffix, card.ToSvg(), card.ToPng());
            var compactMetric = new MetricCard().Theme(VisualTheme.Graphite().WithTypography(new VisualTypography(subtitleSize: 9))).ThemeMode(mode)
                .Size(281, 55).Padding(6.5).ShowCard(false).Metric("Memory", 68, unit: "%").Tone(Tone.Success);
            SaveExample("metric-compact-" + suffix, compactMetric.ToSvg(), compactMetric.ToPng());
            var markerTheme = VisualTheme.Graphite().WithPalette(ChartColor.FromRgb(210, 30, 45), ChartColor.FromRgb(20, 170, 90), ChartColor.FromRgb(40, 90, 220));
            var list = new ChartList().Theme(markerTheme).ThemeMode(mode).Size(330, 140).Padding(0).ShowCard(false)
                .CheckItem("Backups verified", true, "02:10").CheckItem("DR test", false, "due 30 Oct");
            SaveExample( "list-" + suffix, list.ToSvg(), list.ToPng());
            var scaledListTheme = markerTheme.WithTypography(new VisualTypography(dataLabelSize: 18));
            var scaledList = new ChartList().Theme(scaledListTheme).ThemeMode(mode).Size(380, 170).Marker(VisualListMarker.Check)
                .CheckItem("Backup integrity", true, "verified").CheckItem("Recovery exercise", false, "scheduled");
            SaveExample("list-typography-" + suffix, scaledList.ToSvg(), scaledList.ToPng());
            var bars = new Chart().Theme(VisualTheme.Graphite()).ThemeMode(mode).Size(600, 254)
                .XLabels("Alpha", "Beta", "Gamma").DataLabels(true)
                .Bar("Count", new[] { new ChartPoint(1, 26), new ChartPoint(2, 24), new ChartPoint(3, 19) });
            SaveExample( "bars-" + suffix, bars.ToSvg(), bars.ToPng());
            var horizontal = new Chart().Theme(VisualTheme.Graphite()).ThemeMode(mode).Size(600, 254)
                .XLabels("Alpha", "Beta", "Gamma").DataLabels(true)
                .HorizontalBar("Count", new[] { new ChartPoint(1, 26), new ChartPoint(2, 24), new ChartPoint(3, 19) });
            horizontal.Series[0].PointColor(0, ChartColor.FromRgb(255, 0, 0)).PointColor(1, ChartColor.FromRgb(0, 180, 0));
            SaveExample( "horizontal-" + suffix, horizontal.ToSvg(), horizontal.ToPng());
            var tree = new Chart().Theme(VisualTheme.Graphite()).ThemeMode(mode).Size(600, 346)
                .Treemap("Work", new[] { new ChartHierarchyItem("a", "Alpha", value: 3), new ChartHierarchyItem("b", "Beta", value: 2) });
            SaveExample( "treemap-" + suffix, tree.ToSvg(), tree.ToPng());
            var start = new DateTime(2026, 1, 1);
            var calendar = new Chart().Theme(VisualTheme.Graphite()).ThemeMode(mode).Size(800, 126)
                .CalendarHeatmap("Sign-ins", Enumerable.Range(0, 126).Select(i => new ChartCalendarHeatmapItem(start.AddDays(i), i % 5 + 1)));
            SaveExample( "calendar-" + suffix, calendar.ToSvg(), calendar.ToPng());
            var largeText = VisualTheme.Graphite().WithTypography(new VisualTypography(dataLabelSize: 24));
            var table = new ChartTable().Theme(largeText).ThemeMode(mode).Size(600, 339)
                .Columns("Check", "State").Row("Backups", "Verified").Row("Recovery test", "Scheduled");
            table.UpdateRow(0, row => row.Cells[1].Badge("Verified", Tone.Success));
            SaveExample( "table-typography-" + suffix, table.ToSvg(), table.ToPng());
            var bullet = new Chart().Theme(VisualTheme.Graphite()).ThemeMode(mode).Size(600, 231).Bullet("Coverage", 72, 85);
            SaveExample( "bullet-" + suffix, bullet.ToSvg(), bullet.ToPng());
        }
        var timelineStart = new DateTime(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc);
        var timeline = new Chart().Theme(VisualTheme.Graphite()).Size(800, 379).Legend(false).Axes(true).YAxis(y => y.Visible(true))
            .StateCategories(new VisualStatusTokens().SeverityCategories())
            .GanttLane("Escalation lane", new[] { new ChartGanttLaneItem(timelineStart, timelineStart.AddMinutes(2), "high", "Investigate") })
            .GanttLane("Directory replication", new[] { new ChartGanttLaneItem(timelineStart, timelineStart.AddDays(2), "low", "Replication window") });
        for (var index = 0; index < 3; index++)
            timeline.GanttLane("Service " + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                new[] { new ChartGanttLaneItem(timelineStart, timelineStart.AddHours(4), "low") });
        SaveExample("timeline-dense-labels", timeline.ToSvg(), timeline.ToPng());
        File.WriteAllText(Path.Combine(output, "index.html"), ExampleTypography.EmbedInHost("<!doctype html><html><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><link rel=icon href=\"data:,\"><title>Consumer rendering cases</title><style>body{font-size:16px;background:#ccc}article{margin:30px}img{max-width:48%;vertical-align:top}</style></head><body>" +
            string.Join("", generatedNames.OrderBy(name => name, StringComparer.Ordinal).Select(name => "<article><h2>" + name + "</h2><img src='" + name + ".svg'><img src='" + name + ".png'></article>")) + "</body></html>"));
    }
    // Saved example files are standalone, so they carry the product fonts that artifact hand-off SVG omits.
    private static readonly VisualArtifactRenderOptions StandaloneSvg = new() { EmbedProductFonts = true };

    private static void Save(string output, string name, string svg, byte[] png) {
        File.WriteAllText(Path.Combine(output, name + ".svg"), svg);
        File.WriteAllBytes(Path.Combine(output, name + ".png"), png);
        File.WriteAllText(Path.Combine(output, name + ".html"), "<!doctype html><meta charset=utf-8><link rel=icon href=\"data:,\"><title>" + name + "</title>" + svg);
    }
}
