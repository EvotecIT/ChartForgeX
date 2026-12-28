# ChartForgeX Topology

`ChartForgeX.Topology` is a reusable diagram family for deterministic, SVG-first topology views. It is intentionally product-neutral: ChartForgeX owns the model, validation, layout helpers, SVG rendering, and export-ready output; dashboard shells and data collection belong to host projects.

Use it for static or embeddable diagrams such as service maps, SQL/server dependency views, people/team relationship diagrams, network connectivity maps, replication meshes, geographic-style location views, and product-specific topology views supplied by host applications.

## Circular nodes in regions

Set a group's `StatusText` to show an optional status chip in its header; null omits it. Its editable anatomy is in `topology-region-status.svg`.

The HTML adapter reuses native preparations at container width bands, so automatic regions wrap before the phone breakpoint without a second layout engine. Authored positions preserve their arrangement on resize. Fitting a detached preparation keeps its original layout and actual shaped glyphs; prepare the model at a narrow width to choose the stacked phone arrangement instead.

`TopologyLayoutMode.Regions` arranges circular nodes inside wrapping regions. At container widths below 640 pixels, the HTML adapter switches to stacked regions, cross-region link rows and overlay chips. The server also prepares this narrow arrangement when the requested SVG width is below 640 pixels. Static output has no script and always includes the used legend entries.

```csharp
var map = TopologyChart.Create().Id("services")
    .Viewport(new TopologyViewport(860, 500, 20)).LayoutMode(TopologyLayoutMode.Regions)
    .AddAutoGroup("north", "North region", subtitle: "Primary processing")
    .AddAutoGroup("south", "South region", subtitle: "Recovery processing")
    .AddAutoNode("api", "API", groupId: "north", status: TopologyHealthStatus.Healthy)
    .AddAutoNode("replica", "REPL", groupId: "south", status: TopologyHealthStatus.Warning)
    .AddEdge("sync", "api", "replica", "42 s lag", status: TopologyHealthStatus.Warning);
map.Nodes[0].Weight = TopologyNodeWeight.Primary;
map.Nodes[0].AddBadge(new TopologyNodeBadge("crown", "Primary role"));
map.Nodes[1].StatusText = "Warning: last update 42 seconds ago";
var svg = map.ToSvg();
var page = new HtmlInteractiveTopologyRenderer().RenderPage(map,
    new TopologyRenderOptions { IncludeRegionDetails = true });
var printSvg = map.ToSvg(new TopologyRenderOptions { RegionPrint = true });
```

Weights are `Primary`, `Standard` and `Minor`. `Tone` optionally overrides the health-derived presentation with `Tone.Success`, `Tone.Warning`, `Tone.Danger`, `Tone.Info`, `Tone.Neutral`, `Tone.Muted` or a named theme role such as `Tone.Named("accent")`; `Tone.None` keeps the health status. It does not replace the host's full `StatusText`. Named badges use the crown, star or lock anatomy. The first two are drawn; tooltips and accessible details retain every meaning. `IsOverlay` marks a spanning relationship. Node and group positions use the existing chart-coordinate overrides. Automatic nodes leave room for positioned nodes; overlapping manual node cores produce a clear error. Preparation does not mutate the source model.

The visual contract is split between `ChartForgeX/Topology/Assets/topology-regions.svg` and `topology-regions.css`. The SVG asset contains editable anatomy and theme-role substitutions, compiled into the shared native scene. The stylesheet owns responsive layout and browser states. Keep `.cfx-topo`, `.cfx-region`, `.cfx-node`, `.cfx-edge`, `.cfx-edge-label`, `.cfx-legend` and `tone-*` class names stable. Literal model text is substituted as data, not interpreted as SVG markup. The examples add licensed IBM Plex Sans reference faces so browser and native measurements match.

The HTML adapter has one visible chart tab stop. Arrow keys choose the nearest node in that direction, Enter selects, and Escape clears the focus dim. Hover and keyboard focus show the full node text, badge meanings and status. Edge hover shows the label and host metadata. Selection emits the existing `cfx-topology-select` event plus `node:select` or `edge:select`, with stable chart/model IDs. No record panel is created. Dispatch `cfx-topology-update-tones` with `{ nodes: [{ id, status, statusText }] }` to change health without moving prepared geometry; reduced-motion preferences disable the color transition. Membership changes require a new render.

Print output uses the light theme and warning/failure dash patterns. `IncludeRegionDetails` adds a hidden nodes/links table to HTML and exposes it under Details when printing. Register the normal topology stylesheet/runtime when using the asset-free fragment API.

## Shared themes

Topology uses the same immutable `VisualTheme` as charts, grids and other visual models. Reuse one paired theme and select `ThemeMode.Light` or `Dark` explicitly for each model. `WithFontFamily(...)` and `Configure(...)` return new theme snapshots; assign the returned value when customizing a shared theme.

```csharp
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Topology;

var theme = VisualTheme.Graphite();
var mode = ThemeMode.Dark;
var trend = Chart.Create().Theme(theme).ThemeMode(mode)
    .AddLine("Requests", new[] { new ChartPoint(1, 12), new ChartPoint(2, 18) });
var topology = TopologyChart.Create().Theme(theme).ThemeMode(mode)
    .AddNode("api", "API", 100, 100, status: TopologyHealthStatus.Healthy);

var variables = new SvgColorVariables()
    .AddThemeToken(VisualThemeColorToken.Background, "--report-page")
    .AddThemeToken(VisualThemeColorToken.Surface, "--report-node-surface")
    .AddThemeToken(VisualThemeColorToken.ElevatedSurface, "--report-frame")
    .AddThemeToken(VisualThemeColorToken.Foreground, "--report-text")
    .AddThemeToken(VisualThemeColorToken.MutedForeground, "--report-secondary-text")
    .AddThemeToken(VisualThemeColorToken.Positive, "--report-healthy");

var trendSvg = trend.ToSvg();
var topologySvg = topology.ToSvg(new TopologyRenderOptions { SvgColorVariables = variables });
var topologyPng = topology.ToPng();
```

`AddThemeToken(...)` keeps surface, text and status bindings distinct even when their resolved colors are equal. Define these custom properties in the embedding host to restyle SVG output. Each reference retains the selected theme's concrete fallback; PNG uses those concrete colors. An explicit `Prepare(context)` uses the theme, mode and font from that context.

## Text measurement and fonts

Topology layout defaults to `TextMeasurementMode.PortableEstimate`, which preserves the portable width estimate and does not inspect installed fonts. This keeps geometry reproducible across hosts, but the estimate cannot guarantee that every custom font fits. Set `TopologyRenderOptions.TextMeasurementMode = TextMeasurementMode.InstalledFonts` (from `ChartForgeX.Typography`) to measure the host font resolved from `VisualTheme.Typography.Family`; this opt-in can change wrapping and geometry between machines. Node wrapping, edge-label backplates and routing clearance share that measurement. Subtitle chips and badges use the same geometry in SVG and PNG; long center-banner titles are shortened to the available width. Trimming respects text-element boundaries rather than cutting UTF-16 code units.

Use `chart.GetRasterFontInfo()` to inspect the PNG face and fallback; installed-font layout uses the same resolver. This diagnostic does not change the portable layout policy. Measurements are cached within each render with a bounded cache; changing a source theme takes effect on the next render.

In installed-font mode, for Arial and recognized DejaVu or Liberation bold companions, layout reserves the larger of native bold advances and the raster renderer's synthetic bold advances. Other faces retain the resolved regular-face measurement with synthetic bold spacing. SVG keeps the theme's font-family stack. A browser or document viewer may resolve it differently from the generating machine, so matching layout does not guarantee identical glyphs across hosts. Fonts are not embedded, and this measurement path does not add complex-script shaping or per-glyph fallback.

## Model

Regions use `TopologyGroup`: a stable ID, title (`Label`), subtitle, health and optional position. Use `AddAutoGroup` with `GroupGrid` or `DenseGrouped` to pack nodes automatically. Assign `X` and `Y` on individual nodes to keep authored positions. Node dimensions, subtitles, symbols, icons and `Badge` remain caller-owned facts.

In a `Layered` layout a group's width and height are its smallest size, and only its coordinates fix it in place. A group added at `0, 0` with a size is therefore placed automatically; set `X` and `Y` on the group to pin it there. Every group encloses its nodes and child groups, and sibling groups never overlap unless authored positions make them. Nodes without a position follow the direction of their edges, also when other nodes in the chart are positioned.

Set `node.ShowHealthRing = true` or call `chart.UpdateNode(id, n => n.ShowHealthRing())` for a semantic health ring inside the node bounds. The ring follows `Status` and the shared theme's health tokens independently of the node's accent, badge or icon colour. Circular shapes and icon nodes work particularly well. SVG and PNG use the same scene geometry; rings are opt-in and do not change existing diagrams. Set `AccessibleName` for a localized node name, or retain the default full label, subtitle, badge and health summary. Visual truncation does not truncate that name.

### Labelled trees

`AddHierarchy` creates a tree from neutral parent/child records. Each child's `ParentEdgeLabel` labels its incoming relationship, and `ParentEdgeStatus` overrides the shared edge health for that relationship. A root has no incoming edge. Node health, badge and optional health ring remain separate from relationship health.

```csharp
var hierarchy = TopologyChart.Create().Viewport(new TopologyViewport(800, 520))
    .Theme(VisualTheme.Graphite()).ThemeMode(ThemeMode.Light)
    .AddHierarchy(new[] {
        new TopologyHierarchyItem("reference", "Reference clock") {
            Status = TopologyHealthStatus.Healthy, Badge = "REF"
        },
        new TopologyHierarchyItem("relay", "Regional clock", "reference") {
            Subtitle = "Last synchronization 15 seconds ago",
            ParentEdgeLabel = "+0.2 ms",
            ParentEdgeStatus = TopologyHealthStatus.Healthy,
            Status = TopologyHealthStatus.Healthy
        }
    });
var svg = hierarchy.ToSvg(); // Script-free output for documents, email and print.
var png = hierarchy.ToPng();
```

`TopologyHierarchyExamples` in the examples project generates service regions and a timing tree at 1440 light and 390 dark, plus an illustrative directory-shaped mapping. Run the examples with `--topology-hierarchy-only --output <directory>` to generate these SVG, PNG and interactive HTML files.

### Browser events and linked views

`HtmlInteractiveTopologyRenderer` hydrates the native SVG through the adapter-owned JavaScript runtime. Each node is a tab stop (a linked node through its own link), Enter or Space selects, arrow keys follow related items, including the node's edges and group, and Escape clears selection. Groups and edges aren't tab stops, so Tab moves from node to node; a linked group or edge is reached with the arrow keys and Enter follows its link. A downloaded SVG, which has no runtime, keeps a tab stop on every link. `cfx-topology-select` and `cfx-topology-hover` bubble to the embedding host. Their node detail contains the stable `id`, `label`, `subtitle`, `status`, `badge`, `accessibleName`, `healthRing`, group ID and caller metadata. Hosts use these facts to update their own linked views; inspectors, data collection and domain calculations remain outside the chart.

```javascript
document.addEventListener('cfx-topology-select', event => {
  if (event.detail.kind === 'node') showServiceDetails(event.detail.id);
});
```

Static SVG does not require JavaScript. The browser adapter reuses that geometry rather than maintaining a second layout implementation.

- `TopologyChart` contains viewport, layout mode, layout direction, groups, nodes, edges, legend, and theme.
- `TopologyGroup` represents a cluster, region, tier, team, location, or any other logical grouping.
- `TopologyNode` represents a logical object such as a server, database, service, endpoint, person, team, queue, network segment, or application.
- `TopologyEdge` represents a link, connection, dependency, replication path, trust, mapping, data flow, membership, or certificate chain.

Group titles and subtitles retain authored line breaks when `AllowMultilineNodeLabels` is enabled. Their measured rows share the header reservation used by child placement and route avoidance. Ordinary one-line allocations stay unchanged. Narrow fixed groups can still shorten a row under the existing text policy; the complete label remains in semantics and interchange.

Default group caption ink accounts for the group fill composed over its ancestor fills. Explicit `LabelColor` always wins. The SVG keeps the fill's validated CSS-variable bindings; `SvgColorVariables.GetVariablesForSvg(svg)` evaluates the same preferred-ink/contrast choice for each supplied theme, including alpha. The existing derived-ink wire limits remain in force (1024 encoded source characters, 1400 variable-identity characters), with at most 32 surface layers and 16 nested operand levels; larger expressions keep the exact native ink as a literal fallback. Transparent standalone output uses the theme background as its contrast fallback; hosts placing it on a different surface should supply an appropriate theme or explicit ink. No CSS expression or remote asset is evaluated by the native renderer.

Groups, nodes, and edges can carry `Href`, `Tooltip`, `CssClass`, `Metrics`, and `Metadata`. Edges can also carry explicit `Waypoints` for deterministic manual route bends around dense content. Set `SourcePort` and `TargetPort`, for example with `.UpdateEdge(id, e => e.SourcePort(...).TargetPort(...))`, when a route should attach to a specific node side such as hub-to-hub site links, vertical replication paths, or selected-object connectivity spokes. Use `.UpdateEdge(id, e => e.RouteLane(offset))` to shift the generated orthogonal lane while keeping the endpoints anchored to their ports. Use `.UpdateEdge(id, e => e.LabelOffsetX(x).LabelOffsetY(y))` when a dense monitoring layout needs a latency or transport label nudged away from a nearby site title without changing the route itself. Set `TopologyEdgeRouting.ObstacleAvoidingOrthogonal` when a route should score deterministic Manhattan lanes and prefer paths that avoid nearby node cards, group headers, labels, and already-routed edges. Nodes have an optional `Symbol` for short visual glyphs such as `SQL`, `API`, `DC`, `GC`, initials, or role abbreviations without baking those product roles into ChartForgeX enums. A node can override the chart-wide display mode with `DisplayMode` and can expose a short `Badge`, which is useful for collapsed clusters, counts, roles, or small site markers. The SVG renderer escapes text safely, emits native SVG `<title>` tooltips, emits stable `data-*` attributes including source/target group ids on grouped edges, and wraps linked elements in SVG anchors. Unsafe `javascript:`, `data:`, and `vbscript:` hrefs are skipped.

For Visio-style diagram building, nodes and groups can also reference reusable icon ids through `IconId` or the `.AddIconNode(...)`, `.AddAutoIconNode(...)`, `.NodeIcon(...)`, `.NodesOfKindIcon(...)`, and `.GroupIcon(...)` helpers. `TopologyIconCatalog.Default()` includes product-neutral packs for common infrastructure, network devices, Microsoft Active Directory, cloud elements, and people/teams. Hosts can register vendor packs with `new TopologyIconPack("veeam", "Veeam").AddIcon(...)` or import a portable JSON manifest with `TopologyIconPackJson.FromJson(...)` / `TopologyIconCatalog.AddJsonPack(...)`, then pass the catalog through `TopologyRenderOptions.IconCatalog`. Vendor packs can add pre-built `TopologyIconDefinition` instances, and both packs and icons support `.Metadata(...)` for adapter data such as product family, documentation URL, SKU, or source pack metadata. They also support `.AddTags(...)`, and packs can use `.AddIconTags(...)`, so picker search can handle aliases such as `loadbalancer`, `repo`, `dc`, or vendor vocabulary without changing display labels. Icons map to a generic `TopologyNodeKind`, a renderer-owned `TopologyIconShape`, a fallback symbol, optional color, category, and optional display-mode default. SVG and PNG render explicit glyphs for core stencil shapes such as server, storage, database, application, service, endpoint, certificate, network, switch, router, firewall, load balancer, forest, domain, site, people, and team. SVG, HTML, and PNG can also use `TopologyIconArtwork` for safe inline SVG fragments; SVG and HTML can embed host-managed image hrefs directly, while PNG falls back to the shape/symbol language for image hrefs that do not have dependency-free raster support. One-off diagram artwork can live directly on a node through `TopologyNode.Artwork`, `.AddArtworkNode(...)`, `.AddAutoArtworkNode(...)`, or `.NodeArtwork(...)`, so a large cloud, vendor SVG, or custom symbol does not need a catalog pack when it is not reusable. Group headers that carry an `IconId` use the same glyph language, while explicit `region` / `globe` symbols keep the map-style header mark. `catalog.Search(new TopologyIconCatalogQuery { ... })` gives host pickers a product-neutral way to filter by search text, pack id, vendor, category, tags, and built-in/custom pack source. `catalog.GetPackIds(...)`, `catalog.GetVendors(...)`, `catalog.GetCategories(...)`, and `catalog.GetTags(...)` expose picker facets without forcing a UI into ChartForgeX. `catalog.ToPaletteChart(...)` uses the same filter model through `TopologyIconPaletteOptions`, so hosts can offer built-in and vendor packs from one reusable model. SVG and HTML selection payloads expose icon id, pack, label, shape, artwork type, artwork source, metadata, and tags so a dashboard palette or inspector can work from stable catalog metadata instead of parsing labels.

Use `AddAutoGroup(id, label, status, ...)` and `AddAutoNode(id, label, kind, status, groupId, ...)` when a host has structured topology facts but does not want to hand-place every item. Pair those helpers with `DenseGrouped`, `ForceDirected`, `GroupGrid`, `HubAndSpoke`, `Layered`, `Matrix`, or `Geographic` layout so examples and product adapters remain data-first instead of SVG- or pixel-first. Coordinate overloads remain available for intentional manual diagrams. For large user or device populations, prefer readable aggregate cards, sampled cohorts, health summaries, or drill-through links over thousands of static dots; SVG and PNG exports are meant to communicate topology, not replace an interactive object explorer.

Use `.AddHierarchy(...)` when the source data is naturally parent-child, such as forest -> domain -> group -> user, tenant -> subscription -> resource group -> service, team -> manager -> member, or network core -> distribution -> access. Each `TopologyHierarchyItem` can provide an explicit `Level`, or ChartForgeX can infer levels from `ParentId`. `TopologyHierarchyOptions.MinLevel` and `MaxLevel` let a host render levels `0`, `0..1`, `0..2`, `0..3`, or focused windows such as `2..3` from the same source data without rebuilding the model. When `IncludeAncestorContext` is enabled, ancestors below `MinLevel` remain visible as breadcrumb context; disable it for exact level-only slices. Generated nodes receive `Metadata["layer"]`, `Metadata["hierarchy.level"]`, `Metadata["hierarchy.context"]`, `Metadata["hierarchy.layoutPolicy"]`, and optional `Metadata["hierarchy.parentId"]`, then the chart defaults to layered layout. These builder-owned metadata keys remain authoritative when caller metadata is copied. The layered layout centers child buckets beneath their visible parents, routes the first sibling band through a shared bus, and uses one obstacle-checked exterior trunk for later compact or vertical bands so connectors do not cross earlier node cards.

Set `TopologyHierarchyItem.LayoutPolicy` or `TopologyTeamMember.LayoutPolicy` when one branch needs a different sibling arrangement. The policy inherits through that subtree until another item overrides it. `Auto` keeps direct children in one standard sibling band when it fits and resolves crowded branches to a balanced compact grid. `Standard` always keeps one sibling band perpendicular to the chart flow, `Compact` always uses balanced rows and columns, and `Vertical` stacks direct children in one page-relative column. Consequently, `Standard` and `Vertical` have the same direct-child geometry in a left-to-right or right-to-left chart. `TopologyHierarchyOptions.LayoutPolicy` and `TopologyTeamOptions.LayoutPolicy` set the default for the complete input hierarchy. Prepared nodes expose the resolved geometry through `Metadata["layout.hierarchyPolicy"]`, `layout.row`, and `layout.column`; SVG includes the configured metadata when `IncludeDataAttributes` is enabled.

Use `.AddTeam(...)` for people/team diagrams. It is a small convenience wrapper over `.AddHierarchy(...)`: it creates an optional team root, maps members to `TopologyNodeKind.Person`, preserves `ParentId` reporting lines, and keeps roles in node subtitles. Team diagrams default to self-contained cards instead of external tile labels, so ownership connectors attach outside the card and do not run through names or role text. This keeps team/org charts, ownership views, and "who owns this service" diagrams on the same topology model as network and directory views.

When `TopologyRenderOptions.IncludeDataAttributes` is enabled, which is the default, SVG output emits sanitized `data-cfx-meta-*` and `data-cfx-metric-*` attributes for groups, nodes, and edges. Caller-provided `CssClass` tokens are sanitized and appended to the matching SVG element so host wrappers can target product-specific states without ChartForgeX needing product-specific enums.

Edge labels are planned deterministically from the edge midpoint plus any caller-provided label offset, then nudged away from node boxes and previously placed labels where possible. Prefer relationship verbs or short readable states in the primary label, such as `routes mail`, `owned by`, `resolves to`, or `confirmed`; use secondary and tertiary labels for evidence source, protocol, confidence, or metric details. This keeps labels understandable when they float on a relationship path instead of sitting inside an inspector table. SVG edge wrappers expose `data-label-offset-x` and `data-label-offset-y`, and SVG edge labels expose `data-label-x` and `data-label-y` so host wrappers can inspect or target final label placement without running their own layout logic.

On dense maps where many lines cross half way, a label nudged off its line can't be told apart from its neighbours. Set `KeepEdgeLabelsOnRoute = true` and each automatic label looks for a clear spot further along its own route, nearest the midpoint first, before it is moved off the line. When every spot on the route is crossed by another line, the label stays on its own line and crosses the other one; it never covers a card or another label.

`TopologyEdge.LabelColor` controls relationship and endpoint text. `LabelBackgroundColor` independently controls their backplates; `IncludeEdgeLabelBackplates` still controls whether those surfaces are visible. A null fill uses the current native theme. Both paints survive portable version-2 restoration without recoloring the relationship line.

```csharp
chart.Edges[0].LabelColor = ChartColor.FromHex("#F3FAFF");
chart.Edges[0].LabelBackgroundColor = ChartColor.FromHex("#193857");
```

Use `TopologyView` to render a focused perspective from the same source model. A view can select groups, nodes, or edges, override title/subtitle text, and keep connected edges between visible nodes. This is intended for dashboard cards such as "selected region", "critical paths", or "affected links" without duplicating topology data.

Views can also be composed from generic selectors instead of hardcoded ids. Use `NodeKinds`, `EdgeKinds`, and `HealthStatuses` to render product-neutral perspectives such as dependencies, connectivity, warning paths, or critical links. Use `TopologyView.AroundNode("api", depth: 1)` or `FocusNodeIds` with `NeighborDepth` to render a selected-node connectivity view; `IncludeIncomingEdges` and `IncludeOutgoingEdges` control traversal direction. Matching filtered edges keep their endpoints visible even when endpoint nodes have a different health status, which keeps views such as "critical links" readable.

Use `TopologyScenario` when the full architecture should remain visible but a user needs to explore one route through it. Scenarios reference existing node and edge ids, so they reuse planned route geometry instead of drawing extra topology links. The topology validator reports missing scenario node or edge references before rendering. Static SVG carries a root scenario index through `data-cfx-scenario-ids` and `data-cfx-scenarios`, and element-level membership through `data-scenario-ids` and `data-scenario-step-indices`; edge steps also mark their source and target nodes so static consumers see the same route membership as interactive HTML. `ActiveScenarioId`, set with `.ActiveScenarioId(...)`, applies deterministic highlight/dim styling to SVG and PNG output, and interactive HTML uses the same id as its initial selected scenario. Interactive HTML can render scenario picker controls, activate one scenario at a time, dim unrelated nodes and edges, step through the ordered route, copy an opt-in deep link, and dispatch `cfx-topology-scenario` / `cfx-topology-scenario-clear` / `cfx-topology-scenario-step` events for host dashboards. Hosts can also dispatch `cfx-topology-set-scenario`, `cfx-topology-clear-scenario`, or `cfx-topology-set-scenario-step` on the wrapper. Scenario events include scenario `metadata`, ordered `steps`, step metadata, and resolved node and edge ids, so host dashboards can show route instructions without drawing another layer of lines.

```csharp
using ChartForgeX.Interactivity.Html;

chart.AddScenario("client-request-europe", "Europe request", scenario => scenario
    .Color(ChartColor.FromHex("#2563EB"))
    .Metadata("request.type", "client")
    .AddNodeStep("fra-dc1", "Origin")
    .AddEdgeStep("fra-lon", "Route", configure: step => step.Metadata("transport", "WAN"))
    .AddNodeStep("lon-dc2", "Policy")
    .AddEdgeStep("lon-nyc", "Directory")
    .AddNodeStep("nyc-dc1", "Lookup"));

var options = new TopologyRenderOptions()
    .ActiveScenarioId("client-request-europe")
    .Html(html => html.ScenarioControls())
    .Html(html => html.ScenarioUrlState());

var html = chart.ToInteractiveHtmlPage(options);
```

Add `ChartForgeX.Stories` and use `TopologyMotionOptions.RoutePulseForScenario(...)` when a scenario route should become a script-free animated asset. SVG output adds native `<animate>` route pulses without JavaScript, while GIF output samples deterministic PNG frames from the same topology model. The presentation reuses detached prepared geometry for route tours, map arcs, replication flow, failover paths, and README/documentation previews. Static topology render options remain in core.

For plain edge steps, adjacent node steps establish traversal direction when every available adjacent node matches the corresponding endpoint. Steps with an interaction use `Reverse` alone and ignore adjacent nodes. An explicit `Reverse` on a plain edge step always wins. A target-node → edge → source-node sequence traverses the resolved route in reverse; either adjacent node can establish that direction on its own. Edge-only scenarios, explicit edge lists, self-loops, and unrelated or contradictory adjacent nodes retain authored source-to-target order. Both animated SVG and sampled raster use the same resolved plan. Each edge keeps its port-to-port geometry, with separate tour subpaths between edges.

Edge steps can also describe a request flow: `AddMessageStep(edgeId, interaction, label, reverse)` (with `Request`, `Message`, `Response` or `Failure`) records what travels over the edge and in which direction, and `.Payload(text).PayloadFormat(format)` on the step attaches the request or response body. `chart.ResolveScenario(id)` resolves every step to its source, target, label and payload; `chart.ToSequenceArtifact(id)` projects the same scenario into a sequence diagram; `chart.PrepareScenarioStep(id, index)` renders one step highlighted on the unchanged layout; `HtmlScenarioSequence()` adds the payload panel's sequence diagram to interactive pages; and `TopologyCellLayout` draws the topology in terminal cells. [Architecture diagrams and use case playback](architecture-diagrams.md) covers these APIs and the `chartforgex architecture v1` markup that builds such charts from text.

```csharp
using ChartForgeX.Topology;
using System.IO;

var motion = TopologyMotionOptions.RoutePulseForScenario("client-request-europe")
    .DurationSeconds(4)
    .FramesPerSecond(10)
    .MaximumRasterFrames(80)
    .MarkerRadius(5).MarkerColor(null);

var staticOptions = new TopologyRenderOptions { IncludeLegend = false }
    .ActiveScenarioId("client-request-europe");
var presentation = chart.WithMotion(motion, staticOptions);

File.WriteAllText("route-tour.svg", presentation.ToSvg());
File.WriteAllBytes("route-tour.gif", presentation.ToGif());
File.WriteAllBytes("route-tour.apng", presentation.ToApng());
using var gifStream = File.Create("route-tour.gif");
chart.WriteGif(gifStream, staticOptions, motion);
using var apngStream = File.Create("route-tour.apng");
chart.WriteApng(apngStream, staticOptions, motion);
```

GIF export uses deterministic adaptive and exact local palettes, nearest-colour mapping without error diffusion, and cropped delta frames so brand colors, gradients, and soft route polish survive much better than a fixed web-safe palette without forcing every animation step to store the full canvas. GIF is still an 8-bit indexed format, so it remains a compatibility export for README, documentation, email, and chat surfaces. APNG preserves full RGBA color and crops unchanged frame regions for higher-fidelity animated raster output when the target surface supports it. Animated raster export refuses to sample more than `MaximumRasterFrames`. Sampled frames, render and encoder buffers, and returned encoded output share a 256 MiB ceiling. Both limits are checked against the prepared canvas before sampling frames or opening a destination file; lower the dimensions, output scale, supersampling, frame rate, or duration when an export exceeds them.

Motion can also target explicit edge ids, which keeps route animation reusable for geographic topology maps or generated route sets that do not need a named scenario:

```csharp
var mapMotion = TopologyMotionOptions.RoutePulseForEdges("emea-apac", "apac-amer");

chart.SaveGif("wan-routes.gif", motion: mapMotion);
chart.SaveApng("wan-routes.apng", motion: mapMotion);
```

`TopologyLegend.Default()` is intentionally product-neutral and only adds health-status entries. Add node-kind and edge-kind legend entries explicitly for the domain being rendered, for example service dependencies, transport links, replication paths, mappings, ownership, or team relationships. Legend entries can also use `symbol` overrides.

Set `TopologyRenderOptions.LegendMode` to `Auto`, `AutoWhenMissing`, `Enrich`, or `Merge` when the renderer should infer legend items from the statuses, node kinds, node symbols, and edge kinds that are actually present in the chart. `Enrich` preserves a focused caller-supplied legend while filling compatible missing colors, backgrounds, icon ids, and line styles from rendered topology data.

## Embedded team portraits

`TopologyHierarchyItem.Artwork` and `TopologyTeamMember.Artwork` use the same `TopologyIconArtwork` media as ordinary nodes. `TopologyIconArtwork.Portrait(rgbaImage, TopologyPortraitFit.Slice)` captures the supplied RGBA pixels as a deterministic embedded PNG. Later changes to the caller's pixel array or input artwork do not change the generated node. `Slice` fills the existing artwork slot with a centered crop; `Meet` retains the complete image within that slot. The existing shared image geometry and clip are used by native PNG and SVG, including artwork retained through prepared snapshots and interchange. This factory does not fetch URLs or read files.

```csharp
var portrait = TopologyIconArtwork.Portrait(image, TopologyPortraitFit.Slice);
var chart = TopologyChart.Create().AddTeam("team", "Example team", new[] {
    new TopologyTeamMember("person", "Avery Quinn", "Team lead") { Artwork = portrait }
});
chart.SaveSvg("example-team.svg");
chart.SavePng("example-team.png");
```

Portraits occupy the node's existing artwork slot; they do not replace its name, role, relationships or stable node ID. Ordinary `TopologyIconArtwork.Image(...)` keeps its existing default fit. Host-managed external references retain their existing native fallback behavior.

## Layout

V1 layouts are deterministic and report-friendly:

- `Manual` uses explicit coordinates.
- `GroupGrid` arranges groups in a grid and places unpositioned nodes inside their groups.
- `HubAndSpoke` places a hub and branch nodes inside each group.
- `Layered` uses node kind or `Metadata["layer"]` for top-to-bottom, bottom-to-top, left-to-right, or right-to-left layers. Hierarchy levels with visible parents are bucketed near those parents and honor inherited `Auto`, `Standard`, `Compact`, or `Vertical` subtree policies before falling back to the generic grid. Multi-child hierarchy fan-outs receive shared connector bus waypoints and expose `hierarchy.route = shared-bus` on generated edges. Wrapped fan-outs also expose `hierarchy.route.tier` plus `hierarchy.route.busY` or `hierarchy.route.busX`, so dashboards can inspect row/column bus lanes that avoid cutting through child cards. Prepared nodes expose `layout.layer`, `layout.layerIndex`, `layout.row`, `layout.column`, and `layout.hierarchyPolicy` metadata for host diagnostics.
- `Matrix` places nodes in a deterministic grid.
  A rank wider than the viewport wraps into further rows by default. Set `RankPlacement(TopologyRankPlacement.Aligned)` to keep each rank on one line, order it to reduce crossings, align parents with their children and give each edge its own track between ranks. The drawing is then as wide as its widest rank. Notes attached to a node or group stand beside it instead of in the side gutter. The narrow drawing of `Html.NarrowLayoutDirection` always wraps, and so does a chart rendered with `FitContentToViewport = true`, which packs ranks into the frame.
- `DenseGrouped` places groups in packed panels and lays out each group with a hub row plus deterministic branch rows for dense site-link, replication, and subnet maps. Use `.UpdateGroup("site-id", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.Grid))`, `PairRows`, `MiniMesh`, `VerticalStack`, or `CollapsedDots` when a panel should render a subnet grid, replication-pair rows, dense partner mesh, or many compact site dots. Collapsed dot panels size from a dashboard-wide balanced grid, so groups with hundreds or thousands of users/sites widen into readable rows instead of forming one long rail. SVG group wrappers expose both `data-group-layout-policy` and `data-group-applied-layout-policy`, so hosts can tell requested `Auto` policy apart from the resolved policy. Inter-group dense edges get outside-facing ports and deterministic lanes when the caller has not already set ports or `RouteLane`; SVG edge wrappers expose inferred values through `data-edge-layout-inference`.
- Set `TopologyRenderOptions.ReadableDenseLayout = true` for large replication-style `DenseGrouped` maps (off by default, so existing charts render unchanged). With it, left-to-right and right-to-left layouts keep the canvas within the viewport width, because a host that shows the SVG at that width would otherwise scale its text down. Up to six groups stay in one row when they fit; when they don't, panel grids first narrow from four to three columns, and if the row still does not fit, the panels wrap. Wrapped panels (and every layout with more than six groups) pack into equal columns across the viewport content width, or the widest panel when that is wider: each panel goes to the column, or run of columns for an unusually wide panel, whose top is highest, declared group order decides ties, panels are stretched to the column width, and 44 px gutters separate them (the viewport grows downward and the legend stays below the panels). Group subtitles, subtitle chips (tile and card) and fitted captions never go below the theme's `Typography.MinimumReadableTextSize` (11 px by default; set it with `VisualTheme.WithMinimumReadableTextSize`), capped at the data-label size that caption footprints are measured with; raise `DataLabelSize` to draw all captions larger. Card subtitle and detail rows keep their proportional sizes. Healthy links without an authored colour, palette slot or emphasis are drawn with `TopologyEdgeEmphasis.Subtle`, so delayed and failing links can be traced through the bundle. Site panels take the height of their content in every direction, also when the groups fit in one row or grid: the viewport height is not shared out between the rows of panels, panels in one row of the grid share the height of the tallest, and the canvas height is fitted to the content plus the legend, so it can be smaller than the requested viewport height (bottom-to-top layouts flip the panels within their content, so the first row sits under the title). Hosts can therefore pass a generous height; `FitContentToViewport` still scales the fitted canvas into the requested size. With the `Auto` policy, groups of 10–24 nodes use a card `Grid` and only groups above 24 nodes collapse to dots. A tile caption that does not fit on one line wraps (at spaces and after `-`, `_`, `.`, `/` first, inside a word as a last resort) up to `MaxNodeLabelLines`, and only the last line is shortened. `Grid` and `PairRows` spacing reserves room for tile captions plus a routing gutter, and the gap between card rows grows (by up to 30 px) with the number of routed edges that end in the group; column gutters also grow by up to 30 px when the viewport width budget permits it. Obstacle-avoiding edges without waypoints are routed together by one planner: each is searched on a grid built from the card, caption, and group-header edges (A* with a bend penalty), paying extra for corridors earlier routes use, for crossing them, for running along a group border, and for card sides that already carry route ends; a bounded second pass reconsiders up to 64 crowded routes against the complete plan, then routes that still share a corridor move onto parallel lanes 2.5–8 px apart. A residual overdraw repair can exchange a long shared corridor for at most four explicit crossings. Fixed, curved and waypoint routes contribute occupied corridors and keep their authored geometry. Routes are searched 10 px from cards, captions, and group headers and keep at least 5 px after lanes are separated; they leave a card straight out of the side they attach to and stay inside the content area. When bounded search falls back to corridor routing, route selection keeps both ends pointing at their nodes; automatic endpoints use a card side, and turns account for wide endpoint captions. Best-effort routes can still cross obstacles, as reported by `Analyze()`. The planner needs `ReadableDenseLayout` but not `DenseGrouped`: in layouts whose cards do not share rows and columns it merges nearby grid lines to keep the search bounded (400,000 grid points). Edge labels are centred on a run of their own route, clear of cards, captions, headers, and other labels; a label with an offset, anchor point, or anchor node keeps the classic placement. The dense fixtures (76–144 nodes, plus four generic ones) route with no card, caption, or header crossings, no overdrawn routes, attached ends, and every label on its route (see `ChartForgeX.Tests/TopologyRouteQualityTests.cs` and `TopologyReplicationBudgetTests.cs`). An edge the planner cannot connect inside the content area falls back to the corridor candidates used without the option, as does every edge that is not a facing neighbour when the grid stays too large after merging. The side a route uses can differ from an inferred port, and from a requested bottom port on a captioned tile; named ports and sides set by the caller are kept, and fixed and manual routes still honor their authored geometry. Hosts should still aggregate to site level above roughly 40 DCs. Without the option, `Auto` groups of ten or more nodes still collapse to dots, panels stay in one row or grid, and routes ignore captions as before. The generated gallery includes `visual-readable-dense-replication` as an SVG/PNG example.
  `VerticalStack` is a generic source-order card column. It sizes the panel for measured card footprints and complete authored header rows, preserves empty panels, and avoids automatic dot collapse. In a left-to-right dense layout, groups remain ordered columns; natural output can grow beyond a compact host. An explicitly positioned card keeps its authored position. The appended enum value travels through the existing clone and topology interchange owners; older readers reject the unknown policy.
- `ForceDirected` places connected nodes with a deterministic physics-style pass: node repulsion, edge attraction, weak center gravity, and group gravity. Use it for moderate relationship-heavy views, group membership overviews, service dependency clouds, routing/replication partner maps, and non-hierarchical diagrams where a rigid tree or grid would hide the actual topology. Grouped force layouts infer a local hub from node degree and kind, keep that hub near the group center, and emit `data-cfx-meta-layout-force-role="hub"` on the hub node. Group SVG wrappers expose anchor diagnostics such as `data-cfx-meta-layout-force-anchor-strategy`, `data-cfx-meta-layout-force-anchor-width`, and `data-cfx-meta-layout-force-anchor-node-count`, so host adapters can inspect whether a group was placed as a weighted row, grid cell, or explicit anchor. It defaults unconfigured relationships to straight links and emits `data-cfx-meta-layout-force="true"` diagnostics on force-routed edges. For static SVG/PNG output, keep force-directed diagrams intentionally bounded to readable object counts; large raw populations should be summarized or handled by a separate interactive renderer with zoom, filtering, clustering, and level-of-detail.
- `Geographic` projects typed node and group longitude/latitude coordinates into the topology viewport using `ChartMapViewport` and the same equirectangular coordinate model used by dotted maps. Use `.MapViewport(ChartMapViewport.World())`, `.UpdateNode("site-id", n => n.Longitude(longitude).Latitude(latitude))`, and `.UpdateGroup("region-id", g => g.Longitude(longitude).Latitude(latitude))` for map-like region/site topology. SVG and PNG include a geographic frame, graticule lines, generated land-dot background or soft land silhouettes, regional boundary/land-area shapes, optional status-colored region hulls, and curved map-arc links for `TopologyEdgeRouting.Curved`. Set `Geography.IncludeCallouts = true` to add opt-in region callout cards for coordinated groups; the renderer places them near the projected group anchor, avoids node visuals, route labels, and sampled WAN route corridors, draws leader lines, summarizes grouped node health counts, and emits `data-cfx-visual-role="topology-geographic-callout"` plus `data-callout-*` hooks. SVG also exposes `data-cfx-projection`, viewport bounds, `data-cfx-map-background-style`, `data-node-longitude`, `data-node-latitude`, `data-group-longitude`, `data-group-latitude`, `*-geo-visible` flags for clamped out-of-viewport coordinates, and `data-route-curve` / `data-route-control-*` diagnostics for geographic route arcs.

Set `TopologyChart.LayoutDirection` or use `.LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)` when a hierarchy should read horizontally, such as namespace -> service -> database, source -> processor -> sink, or selected object -> connected dependencies. Use `BottomToTop` or `RightToLeft` when a host needs mirrored hierarchy, ownership, dependency, or dashboard comparison panels from the same data-first builder.

After layout, ChartForgeX runs a deterministic normalization pass. It keeps nodes out of group headers, separates overlapping sibling nodes, expands groups around their members, shifts negative or title-overlapping manual coordinates and edge waypoints into the report-safe area, and expands the viewport when content, explicit edge routes, or the legend would otherwise be clipped. This is a safety net for reusable chart builders; callers should still provide intentional coordinates when using `Manual`.

The normalization pass also measures rendered tile labels, subtitle chips, badges, status markers, and edge label boxes before finalizing the viewport. Hidden legends do not reserve layout space. This matters for dashboard-like topology exports where compact site tiles, subnet chips, replication lag labels, and selected-object badges can extend beyond the raw node rectangle.

When a dashboard host needs stable panel dimensions, set `TopologyRenderOptions.FitContentToViewport = true` or call `.FitContentToViewport()`. In that mode ChartForgeX still measures the full rendered content, then fits the expanded SVG viewBox or sampled PNG raster output into the requested viewport. That keeps text, badges, strokes, and node proportions scaling together instead of shrinking only geometry. SVG output emits `data-fit-content-to-viewport` so host tests can verify fixed-panel behavior.

Group headers render their icon and title as one measured row, and node card titles fit to the available card width before SVG and PNG output. ChartForgeX first reduces dense card-title font size within a small readable range, then truncates only if the text still cannot fit. This avoids the common dashboard failure mode where a status icon, role glyph, or title is painted on top of adjacent text or outside its card.

For dense replication, subnet, and connectivity views, combine explicit ports with route lanes before reaching for manual waypoints:

```csharp
chart
    .AddEdge("emea-apac", "emea-hub", "apac-hub", "82 ms", TopologyEdgeKind.Link, TopologyHealthStatus.Warning, VisualLinkDirection.Bidirectional)
    .UpdateEdge("emea-apac", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
    .AddEdge("fra-sin", "fra-dc2", "sin-dc1", "238 ms", TopologyEdgeKind.Replication, TopologyHealthStatus.Critical, VisualLinkDirection.Forward, TopologyEdgeRouting.ObstacleAvoidingOrthogonal)
    .UpdateEdge("fra-sin", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
    .UpdateEdge("fra-sin", edge => edge.RouteLane(24));
```

Use `.EdgeRouteBundle(centerLane, spacing, "edge-a", "edge-b", ...)` when several reciprocal or related paths should share a planned corridor. The helper assigns centered `RouteLane` values in the order provided, so host code can express "these routes belong together" without hand-calculating every lane offset. Use `.ReciprocalEdgeRouteBundles(spacing)` when the model has simple reciprocal pairs and the renderer should infer centered lanes for edges that do not already have explicit route lanes.

When several routes share the same explicit source or target port, ChartForgeX spreads those endpoints along the selected node side in deterministic target order. That keeps hub-and-spoke replication fans from leaving a cloud, hub, or bridgehead at one identical midpoint. SVG output exposes `data-route-start-x`, `data-route-start-y`, `data-route-end-x`, and `data-route-end-y` so host dashboards and tests can inspect the final rendered attachment points without parsing path data.

Reciprocal straight or curved routes still get a small visual separation. Orthogonal routes keep their explicit port anchors and should use `RouteLane` for separation instead, so top/bottom or left/right replication lanes do not get pulled off-card by a whole-route offset.

Obstacle-aware routes are opt-in so existing reports stay stable. SVG output exposes `data-route-strategy`, `data-route-corridor`, `data-route-candidate-count`, `data-route-fallback-reason`, `data-route-segment-count`, `data-route-obstacle-count`, `data-route-obstacle-hits`, `data-route-label-obstacle-hits`, and `data-route-overlap-score` on edge wrappers so host dashboards and tests can inspect how a route was planned.

Use `ForceDirected` when the diagram should settle a readable relationship cloud without forcing a tree. The implementation is deterministic, so repeated exports of the same input produce stable report output. It is not intended as a full replacement for interactive graph engines when thousands of individual objects must be explored.

## Rendering

```csharp
using ChartForgeX.Topology;

var chart = TopologyChart.Create()
    .Id("service-map")
    .Title("Service Dependency Map")
    .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
    .Legend(TopologyLegend.Default()
        .AddNodeKind("Service", TopologyNodeKind.Service, symbol: "API")
        .AddNodeKind("Database", TopologyNodeKind.Database, symbol: "SQL")
        .AddEdgeKind("Dependency", TopologyEdgeKind.Dependency))
    .AddNode("api", "API", 0, 0, TopologyNodeKind.Service, TopologyHealthStatus.Healthy, symbol: "API")
    .AddNode("database", "Database", 0, 0, TopologyNodeKind.Database, TopologyHealthStatus.Warning, symbol: "SQL")
    .AddEdge("api-database", "api", "database", "32 ms", TopologyEdgeKind.Dependency, TopologyHealthStatus.Warning, VisualLinkDirection.Forward);

chart.Nodes[0].Metadata["layer"] = "1";
chart.Nodes[1].Metadata["layer"] = "2";

var svg = chart.ToSvg();
chart.SaveSvg("service-map.svg");
chart.SaveHtml("service-map.html");
chart.SavePng("service-map.png");

var emeaOnly = chart.ToSvg(new TopologyRenderOptions {
    View = new TopologyView {
        Id = "emea",
        Title = "EMEA Topology",
        GroupIds = { "EMEA" }
    }
});

var selectedService = chart.ToSvg(new TopologyRenderOptions {
    View = TopologyView.AroundNode("api", depth: 1)
});

var criticalDependencies = chart.ToSvg(new TopologyRenderOptions {
    View = new TopologyView {
        EdgeKinds = { TopologyEdgeKind.Dependency },
        HealthStatuses = { TopologyHealthStatus.Critical }
    }
});

var denseSvg = chart.ToSvg(TopologyRenderOptions.FromPreset(TopologyViewPreset.Compact));
var offenderSvg = chart.ToSvg(TopologyRenderOptions.FromPreset(TopologyViewPreset.Offenders));

var metricSvg = chart.ToSvg(new TopologyRenderOptions {
    Preset = TopologyViewPreset.MetricLabels,
    EdgeLabelMetricKey = "lag",
    EdgeSecondaryLabelMetricKey = "queue",
    LegendMode = TopologyLegendMode.Merge
});

// The same chart twice in one page: scope every SVG id (markers, filters, groups, nodes, edges, and the ids of
// icon artwork imported from SVG packs; ids in hand-written inline artwork are not rewritten).
var overviewPanel = chart.ToSvg("overview");
var detailPanel = chart.ToSvg("detail", new TopologyRenderOptions { View = TopologyView.AroundNode("api", depth: 1) });

var vendorCatalog = TopologyIconCatalog.Default()
    .AddPack(new TopologyIconPack("veeam", "Veeam", vendor: "Veeam")
        .Metadata("website", "https://www.veeam.com")
        .AddTags("backup", "vendor")
        .AddIcon("backup-server", "Backup Server", TopologyNodeKind.Server, TopologyIconShape.Server, "VBR", ChartColor.FromHex("#00B336"), "Backup")
        .AddIcon(new TopologyIconDefinition("veeam", "repository", "Repository", TopologyNodeKind.Storage, TopologyIconShape.Storage) {
            Symbol = "REPO",
            Color = ChartColor.FromHex("#007A5A"),
            Category = "Backup"
        }
        .Artwork(TopologyIconArtwork.InlineSvg("<rect x=\"8\" y=\"8\" width=\"28\" height=\"8\" rx=\"2\" fill=\"#007A5A\"/><rect x=\"8\" y=\"20\" width=\"28\" height=\"8\" rx=\"2\" fill=\"#00B336\"/><rect x=\"8\" y=\"32\" width=\"28\" height=\"8\" rx=\"2\" fill=\"#007A5A\"/>", "0 0 44 48"))
        .Metadata("product", "Backup and Replication")
        .AddTags("repo", "repository")));

var manifestJson = new TopologyIconPack("fortinet", "Fortinet", vendor: "Fortinet")
    .AddTags("network", "security", "vendor")
    .AddIcon("firewall", "FortiGate Firewall", TopologyNodeKind.Gateway, TopologyIconShape.Firewall, "FG", ChartColor.FromHex("#DA291C"), "Security")
    .AddIcon("switch", "FortiSwitch", TopologyNodeKind.Network, TopologyIconShape.NetworkSwitch, "FSW", ChartColor.FromHex("#DA291C"), "Network")
    .ToJsonManifest();

var manifestCatalog = TopologyIconCatalog.Default().AddJsonPack(manifestJson);
var importedPack = TopologyIconPackJson.FromJson(manifestJson);
var fileCatalog = TopologyIconCatalog.Default().AddJsonPackFile("docs/topology-icon-pack.fortinet.json");
var folderCatalog = TopologyIconCatalog.Default().AddJsonPacksFromDirectory("docs", "topology-icon-pack.*.json");

importedPack.SaveJsonManifest("artifacts/veeam-icon-pack.json");
var loadedPack = TopologyIconPackJson.LoadJsonManifest("artifacts/veeam-icon-pack.json");
var loadedPacks = TopologyIconPackJson.LoadJsonManifestsFromDirectory("docs", "topology-icon-pack.*.json");
var loadReport = TopologyIconPackJson.LoadJsonManifestResultsFromDirectory("docs", "topology-icon-pack.*.json");
var validPacks = loadReport.Where(result => result.Succeeded).Select(result => result.Pack);
var invalidPacks = loadReport.Where(result => !result.Succeeded).Select(result => new { result.FileName, result.ErrorMessage });
var catalogLoad = TopologyIconPackJson.LoadJsonCatalogFromDirectory("docs", "topology-icon-pack.*.json");
var loadedCatalog = catalogLoad.Catalog;
var catalogErrors = catalogLoad.FailedResults;
var layeredCatalog = TopologyIconPackJson.LoadJsonCatalogFromDirectory("docs", new TopologyIconCatalogLoadOptions {
    SearchPattern = "topology-icon-pack.*.json",
    IncludeBuiltInPacks = true,
    ConflictBehavior = TopologyIconPackConflictBehavior.Skip
});
var exportedPackFiles = vendorCatalog.SaveJsonManifestsToDirectory("artifacts/icon-packs");
var exportedAllPackFiles = vendorCatalog.SaveJsonManifestsToDirectory("artifacts/all-icon-packs", new TopologyIconCatalogExportOptions {
    IncludeBuiltInPacks = true
});
var packValidation = importedPack.Validate();
var catalogValidation = vendorCatalog.Validate();

var vendors = vendorCatalog.GetVendors();
var categories = vendorCatalog.GetCategories(new TopologyIconCatalogQuery { SearchText = "backup" });
var tags = vendorCatalog.GetTags();
var packFolders = vendorCatalog.GetPackSummaries();
var vendorFolders = vendorCatalog.GetVendorSummaries();

var network = TopologyChart.Create()
    .Title("Network Diagram")
    .AddIconNode("fw", "Firewall", "network:firewall", 80, 120, TopologyHealthStatus.Healthy, catalog: vendorCatalog)
    .AddIconNode("sw", "Core Switch", "network:switch", 260, 120, TopologyHealthStatus.Warning, catalog: vendorCatalog)
    .AddIconNode("repo", "Backup Repo", "veeam:repository", 440, 120, TopologyHealthStatus.Healthy, catalog: vendorCatalog)
    .AddEdge("fw-sw", "fw", "sw", "10 Gbps", TopologyEdgeKind.Connectivity, TopologyHealthStatus.Healthy)
    .AddEdge("sw-repo", "sw", "repo", "backup", TopologyEdgeKind.DataFlow, TopologyHealthStatus.Warning);

var networkSvg = network.ToSvg(new TopologyRenderOptions { IconCatalog = vendorCatalog });

var palette = vendorCatalog.ToPaletteChart(new TopologyIconPaletteOptions {
    Title = "Network Diagram Icons",
    Subtitle = "Choose reusable built-in and vendor icon models."
});

var vendorSecurity = new TopologyIconPaletteOptions {
    Title = "Vendor Security Icons",
    IncludeBuiltInPacks = false
};
vendorSecurity.Vendors.Add("Veeam");
vendorSecurity.Categories.Add("Backup");
var filteredPalette = vendorCatalog.ToPaletteChart(vendorSecurity);

var paletteHtml = palette.ToInteractiveHtmlPage(new TopologyRenderOptions {
    IconCatalog = vendorCatalog
});

var stencilBrowserHtml = vendorCatalog.ToStencilBrowserHtmlPage(new TopologyIconStencilBrowserOptions {
    Title = "Topology Stencil Browser",
    Subtitle = "Search and choose built-in and vendor icons from one reusable catalog.",
    PacksPerRow = 3,
    ColumnsPerPack = 4
});

var svgImport = TopologyIconSvgPackImporter.ImportSvgPackFromDirectory("external/Microsoft-Azure-Stencils-Pack", new TopologyIconSvgPackImportOptions {
    PackId = "microsoft-azure-stencils",
    PackLabel = "Microsoft Azure Stencils",
    Vendor = "Microsoft",
    SourceUrl = "https://github.com/sandroasp/Microsoft-Integration-and-Azure-Stencils-Pack-for-Visio",
    SourceRevision = "d332d1457fc8d43d972815eab59d0a2da3087c45",
    SourceLicense = "MIT",
    SourceLicenseUrl = "https://github.com/sandroasp/Microsoft-Integration-and-Azure-Stencils-Pack-for-Visio/blob/master/LICENSE",
    SourceLicensePath = "LICENSE"
});
svgImport.Pack.SaveJsonManifest("artifacts/icon-packs/topology-icon-pack.microsoft-azure-stencils.json");
```

Portable icon-pack manifests use the schema id `chartforgex.topology.iconPack`. The core library reads and writes this manifest without external JSON dependencies, so packs can be shipped by host applications, vendor adapters, or report templates while keeping ChartForgeX dependency-free. Host apps can load from strings, `TextReader`, individual files, or deterministic manifest directories, and can save packs back to strings, `TextWriter`, files, or whole manifest folders. `SaveJsonManifestsToDirectory(...)` exports custom/vendor packs by default, while `TopologyIconCatalogExportOptions` can include built-ins, control overwrite behavior, use a query filter, and customize exported file names. `Validate()` on a pack or catalog reports blocking authoring errors and picker-quality warnings, which gives vendor pack tooling a simple preflight before accepting custom packs, including unsafe SVG or image href checks for artwork-backed icons. The normal directory APIs are fail-fast, while `LoadJsonManifestResultsFromDirectory(...)` returns one `TopologyIconPackLoadResult` per file so a picker can load valid packs and still show invalid vendor manifests with clear file-specific errors. `LoadJsonCatalogFromDirectory(...)` goes one step further and returns a `TopologyIconCatalogLoadResult` containing the ready-to-use catalog, successfully loaded packs, skipped packs, failed files, and add-time errors such as duplicate pack ids. `TopologyIconCatalogLoadOptions` lets hosts choose whether built-in packs are included, whether child folders are scanned, and whether duplicate pack ids should report errors, be skipped, or replace the existing pack. Packs loaded from files receive `manifest.path`, `manifest.fileName`, and `manifest.directory` metadata, which lets a host inspector show where a vendor pack came from without maintaining a side table. Runtime `manifest.*` metadata is not written back into portable manifest output. Large generated packs should prefer the sidecar layout documented in `docs/topology-icon-packs.md`, where manifests reference pack-local `svg/*.svg` artwork and optional `previews/*.png` thumbnails instead of embedding large SVG strings in JSON. First-party curated sidecar packs now live under `assets/topology-icons/`, including AD/network, backup, network-security, cloud-productivity, network-infrastructure, geo/incidents, charts/analytics, topology/network, security/risk/certificates, data/ownership/intelligence, people/org/workflow, identity/directory, and Microsoft 365-style collaboration packs, with provenance and license notes beside each manifest. Imported vendor packs live beside them, including the MIT-licensed `assets/topology-icons/tabler-icons/tabler-icons-outline` pack imported from `@tabler/icons` 3.44.0. Small copyable vendor samples live in `docs/topology-icon-pack.veeam.json`, `docs/topology-icon-pack.fortinet.json`, and `docs/topology-icon-pack.azure-example.json`:

Artwork-backed icons add an optional `artwork` object to the icon manifest. Use `svg` for a trusted SVG fragment inside the supplied `svgViewBox`, or `imageHref` for a host-managed asset URL or data URI. The icon still needs `shape`, `symbol`, and `color` because those are the fallback language for unsupported artwork, text-only exports, and hosts that choose not to embed artwork. For diagram-specific artwork that should not become a reusable icon pack, add it directly with `.AddArtworkNode("edge-cloud", "Service Edge", TopologyIconArtwork.InlineSvg(...).PreserveAspectRatio("none"), x, y)` or `.AddArtworkNode("logo", "Logo", TopologyIconArtwork.Image(...), x, y)`, or apply the same `TopologyIconArtwork` instance to an existing node with `.NodeArtwork(...)`; all node-artwork helpers default the node to `TopologyNodeDisplayMode.Artwork` and scale safe SVG or image-href artwork to the full node bounds. PNG output rasterizes safe inline SVG artwork through ChartForgeX's dependency-free SVG raster layer, including common paths, arcs, rectangles, circles, ellipses, lines, polygons, polylines, `fill-rule`, `clip-rule`, `symbol` and `use` references, `clipPath`, `mask`, `pattern`, `linearGradient` and `radialGradient` fills from `defs`, referenced gradient and pattern definitions through `href`, `gradientTransform`, `patternTransform`, `spreadMethod`, nested SVG viewBoxes, presentation attributes, inline style declarations, embedded stylesheet rules for simple element/class/id selectors, same-element compound selectors, and descendant selectors, CSS custom properties with `var()` fallbacks, CSS `rgb()`/`rgba()` color functions, transforms, opacity, stroke caps, joins, dash arrays, `text`/`tspan` runs with basic anchor and baseline alignment, and text fill styling. `.WithoutNodeArtwork(...)` removes a direct override so a node can fall back to its catalog icon artwork and display defaults. If a node has both `IconId` and direct `Artwork`, safe direct artwork wins for SVG/HTML/PNG rendering while the icon id, pack, label, and shape metadata remain available for host inspectors and fallback language. Unsafe or non-embeddable direct artwork is not advertised in renderer metadata and can fall back to safe catalog artwork.

For large stencil sources, `TopologyIconSvgPackImporter.ImportSvgPackFromDirectory(...)` turns a folder tree of `.svg` files into the same portable manifest model without adding a renderer dependency. The importer uses the source folder path as the category, omits common `SVG` leaf folders, creates deterministic ids from file names, suffixes duplicate ids, strips non-artwork SVG metadata such as `title`, `desc`, and `metadata`, rejects DTD content, and can skip unsafe SVG fragments before they enter the catalog. It also records source provenance on the pack (`source.url`, `source.revision`, `source.license`, `source.licenseUrl`, `source.licensePath`) and per icon (`source.path`, `source.fileName`, `source.viewBox`). That gives a future asset-import PR a clear audit trail: one reviewed importer command, one pinned source revision, one license file, and generated manifests that explain where every icon came from.

SVG-to-PNG conversion stays dependency-free inside ChartForgeX for safe inline topology artwork. The core rasterizer parses trusted fragments into a small SVG document model, resolves presentation attributes, embedded stylesheet rules, and inline style declarations, flattens common vector geometry, and draws through the same RGBA canvas used by chart PNG output. Vendor asset workflows can still generate optional preview thumbnails beside manifests with external tools, but those previews are picker assets rather than runtime rendering requirements.

```json
{
  "schema": "chartforgex.topology.iconPack",
  "version": 1,
  "id": "veeam",
  "label": "Veeam",
  "vendor": "Veeam",
  "packVersion": "13",
  "builtIn": false,
  "tags": [ "backup", "vendor" ],
  "metadata": {
    "website": "https://www.veeam.com"
  },
  "icons": [
    {
      "id": "repository",
      "label": "Backup Repository",
      "nodeKind": "Storage",
      "shape": "Storage",
      "symbol": "REPO",
      "color": "#007A5A",
      "category": "Backup",
      "displayMode": "Tile",
      "artwork": {
        "svgViewBox": "0 0 44 48",
        "svg": "<rect x=\"8\" y=\"8\" width=\"28\" height=\"8\" rx=\"2\" fill=\"#007A5A\"/><rect x=\"8\" y=\"20\" width=\"28\" height=\"8\" rx=\"2\" fill=\"#00B336\"/><rect x=\"8\" y=\"32\" width=\"28\" height=\"8\" rx=\"2\" fill=\"#007A5A\"/>"
      },
      "tags": [ "repo", "repository" ],
      "metadata": {
        "product": "Backup and Replication"
      }
    }
  ]
}
```

For picker and stencil-browser shells, `GetPackSummaries(...)` and `GetVendorSummaries(...)` produce stable folder data from the same `TopologyIconCatalogQuery` filters used by search and palette charts. Pack summaries expose matching icon counts, categories, tags, built-in/custom source, version, vendor, and manifest source path. Vendor summaries group packs under labels such as `ChartForgeX`, `Microsoft`, `Veeam`, or `Fortinet`, with roll-up pack ids, categories, tags, and icon counts. `ToStencilBrowserHtmlPage(...)` composes those summaries with a palette chart into a ready-to-host browser page with search, vendor filters, pack filters, category filters, click selection, and a details panel. Selecting an icon dispatches `cfx-icon-browser-select` with stable fields such as icon id, pack id, label, shape, artwork type, category, vendor, pack label, and tags. The host still owns the production UI, but it does not need to parse icons manually to build folders, tabs, counters, source badges, or a first-pass stencil picker.

`TopologySvgRenderer` outputs a complete standalone SVG with `viewBox`, `defs`, scoped CSS, groups below edges, edge labels above edges, nodes above labels, status badges, optional legends, optional geographic callouts, and accessibility metadata. `TopologyPngRenderer` draws the same model through ChartForgeX's dependency-free raster canvas for report exports. Core `TopologyHtmlRenderer` wraps the generated SVG in a neutral `.cfx-topology-wrapper` and always stays static and script-free.

### Advanced edge contracts and diagnostics

Use `AddNodePort(...)` and `UpdateEdge(id, e => e.SourcePortId(...).TargetPortId(...))` when a route must attach to a stable named endpoint rather than an inferred side. `EdgeStroke(...)` controls per-edge width, opacity, and arbitrary even-length dash patterns. `UpdateEdge(id, e => e.SourceMarker(...).TargetMarker(...))` selects the source and target marker independently, while `e.SourceLabel(...).TargetLabel(...)` places short protocol or port labels beside the endpoints. `e.PreferredLength(...)`, `e.MinimumRankSpan(...)` and `e.RoutingPriority(...)` supply preferred force-layout length, minimum layered rank span, and routing priority; these are deterministic layout hints, not a promise that every constrained route has an exact physical length.

Card nodes can use `AddNodeDetail(...)` for typed label/value rows with optional icon, status, and color. `TopologyLayoutPreset.Dense`, `Compact`, `Balanced`, and `Presentation` apply reusable spacing profiles. For authoring tools and CI, `TopologyLayoutDiagnostics.Analyze(...)` returns prepared viewport, group, node, named-port, route, obstacle, and collision geometry. `IncludeLayoutDiagnosticOverlay` draws those bounds and route points in SVG/PNG for debugging and should remain disabled in normal report output.

The report also measures route quality on the geometry both renderers draw:

- `RouteCrossings` lists each edge that runs through a foreign node card (`Node`), a tile caption including its own endpoints' captions (`NodeCaption`), or the label block at the top of a group (`GroupHeader`). `TopologyLayoutNodeDiagnostic.CaptionBounds` and `TopologyLayoutGroupDiagnostic.HeaderBounds` give the measured rectangles.
- `RouteOverlaps` lists pairs of edges whose horizontal or vertical runs are drawn on top of each other (less than 2 px apart, at least 6 px in total) with the shared length. Diagonal and curved runs are not compared.
- `TopologyLayoutEdgeDiagnostic.SourceAttached` and `TargetAttached` are false when a horizontal or vertical route end stops beside its node and runs along the side instead of pointing at it. Diagonal and curved ends count as attached when they stop within 14 px of the node.
- `EdgeLabels` gives each placed edge label's bounds and its distance from the route it names.

Interactive topology HTML is owned by `ChartForgeX.Interactivity.Html`. Add that package and call `ToInteractiveHtmlFragment`, `ToInteractiveHtmlPage`, or `SaveInteractiveHtml`; `HtmlInteractiveTopologyRenderer.Script(...)` provides raw JavaScript for hosts that register assets once. Calling the core HTML API with `Html.Interactions = true` fails with a migration message instead of silently pulling browser behavior into the base package.

The adapter runtime marks clicked groups, nodes, or edges and dispatches `cfx-topology-select` / `cfx-topology-clear` events. Selection details include the selected id, kind, status, metadata, metrics, group/node/edge context, callout counts, route diagnostics, geographic route-arc diagnostics, and related node/edge/group ids so a host can populate inspector panels without reparsing SVG markup. Nodes are the keyboard tab stops and arrow keys reach their related edges and groups; Enter/Space activates selection, Enter on a linked element follows its link, Escape clears selection, pointer/focus hover highlights related elements and dispatches `cfx-topology-hover` / `cfx-topology-hover-clear`, and arrow keys cycle related topology elements. Set `TopologyRenderOptions.Html.ViewportControls = true` for zoom, pan, fit, and reset; `Html.ExportControls = true` for SVG/PNG export; or `Html.SynchronizedState = true` with `Html.SyncGroupName` to mirror selection and viewport state across same-page topology wrappers.

### Link evidence, stripes and value chips

These edge properties change how a link looks in SVG, PNG and the interactive runtime alike.

- **Evidence.** `UpdateEdge(edgeId, e => e.Evidence(TopologyEdgeEvidence.Assumed).EvidenceText("Inferred from KCC connection objects"))` marks a link as assumed or inferred; `Confirmed` marks an observed one. An assumed link is drawn with a short even dash (`4 4`), so it reads apart from the longer warning/critical dash (`8 5`). The dash wins over the status dash, but not over an explicit `LineStyle` or `DashPattern`, and a `Disabled` link keeps its dotted `3 6` pattern. Muted assumed links stay dashed. The evidence and its text are appended to the edge tooltip (`Assumed link: …`) and exposed as `data-edge-evidence` and `data-edge-evidence-text`; the selection panel lists them.
- **Stripes.** `AddEdgeStripe(edgeId, color, label)` adds one colour band. Two or more stripes replace the single edge colour with repeating 12 px bands, one dashed pass per colour, so a site link can show its transports or a trunk its VLANs. On a dashed (assumed or status) link each band is followed by a short gap. `data-edge-stripes` lists the colours.
- **Chips.** `AddEdgeChip(edgeId, "cost 100", Tone.Warning, iconId)` adds a small monospace value pill along the route: replication cost, lag, PoE watts. Chips of one edge form a row centred on the route near its middle; the row slides along the route, stacks into a column, or steps off the line to stay clear of nodes, edge labels, endpoint labels and other chips, and stays inside the frame. Layered layouts widen the rank gap for links that carry chips. When no such place exists, the edge's chips are not drawn and the prepared scene reports `topology.edge-chips-omitted`; the values stay in `data-edge-chips` and the selection panel. Each chip is a `topology-edge-chip` group with `data-chip-text` and `data-chip-tone`, and a semantic region with the same id.
- **Uplink marker.** `UpdateEdge(edgeId, e => e.UplinkEnd(TopologyEdgeEnd.Target))` prefixes the child end's endpoint label with `↑` (or shows `↑` alone), placed by the same collision-aware endpoint label layout.

Whenever a legend is shown, it gains an `Assumed link` entry (and `Confirmed link` when both kinds are present) and one entry for each labelled stripe colour, unless the caller already listed that evidence or colour. The chart's own `Legend` is not changed. `TopologyLegend.AddEvidence` and `AddEdgeColor` add the same entries by hand. Evidence, stripes, chips and the uplink end travel through the interchange envelope as bounded `chartforgex.edge.*` extensions and are restored by `ToTopologyChart()`.

### Sibling grouping

`SiblingGrouping(new TopologySiblingGrouping { MinimumCount = 3, StaggerCount = 9, MaximumRows = 8, CollapseCount = 12, TitleFormatter = titleFormatter })` turns on an opt-in layout policy (`TopologyChart.SiblingGrouping`). A leaf is a node whose edges all go to one other node; three or more leaves with the same parent, kind and group, and links of the same direction and kind, become one card node listing them as compact rows: icon, name, subtitle as secondary text, the member's `Badge` as a chip and its status dot. The card header shows the shared icon, the title (the formatter, else the shared symbol, else the kind name) and a count pill; the card takes the worst member status. Members beyond `MaximumRows` are summarised as `+N more`. A card with `CollapseCount` or more members starts collapsed: the layout reserves only its header with the count, its rows stay in the SVG unpainted, and the browser opens it on demand over its neighbours. Set `collapseCount: 0` to keep every card open. The card connects to the parent with one edge per link direction and kind, keeping the members' routing, the worst status, and every label, endpoint label, evidence, stripe set, chip set, uplink end, stroke, dash, marker, port side, link, CSS class, metadata and metric value that all of those links share. Differing labels and chips on the members' own edges are not drawn. When the active view filters by health, only leaves of the same status share a card. Rows of a card that starts collapsed carry no live link or tooltip in static output; the browser attaches them when the card opens. A saved grouped chart keeps each card's members, statuses and links as bounded `chartforgex.siblings.*` extensions, so it reopens with its rows. Nodes named by scenario steps, alignments, annotations, label anchors, the active view or explicit highlight and selection lists, both ends of edges any of those name, hidden nodes, nodes with table content, and edges with waypoints or authored paths are never grouped. A member's link and tooltip stay on its row.

In layered layouts, a parent with `StaggerCount` or more leaf children lays them out as two offset rows half a slot apart, and the far row joins the parent's bus above the near one, so no link runs through a sibling. Children keep the layered placement when another family shares the band. Set `staggerCount: 0` to turn this off.

Card SVG carries `data-sibling-count`, `data-sibling-member-ids`, `data-sibling-parent-id` and the expanded and collapsed heights; each row is a `topology-sibling-row` with the member's `data-node-id`. In interactive HTML the header is a button with a chevron: click, Enter or Space collapses the card to its header and expands it again, without selecting it, and dispatches `cfx-topology-sibling-toggle` with `{ id, expanded }`. A collapsed card shrinks only as far as its attached links allow, so a link into its side never ends in empty space, and an opened card is lifted when its rows would reach past the clipped diagram.

### Dense topologies in the browser

With viewport controls on, a topology whose node captions would render below 10 px at the page width opens magnified instead of shrinking: the viewport takes a bounded height, the zoom brings the smallest node caption to 10 px, and the view starts at the drawing's top and reading-start edge. Only the plot zooms: the drawing's title, subtitle and legend move into an HTML heading above it at their normal size and wrap with the page, while exports keep them in the SVG. Fit shows the whole drawing as an overview, and Reset returns to the readable opening view. Drawings that are already readable at the page width open unchanged. A host that renders its own `data-cfx-topology-zoom` keeps it, and the wrapper dispatches `cfx-topology-readable-start` when the magnified start applies. Set `TopologyRenderOptions.Html.OpeningView = TopologyHtmlOpeningView.Fit` (or `.Html(h => h.OpeningView(TopologyHtmlOpeningView.Fit))`) when a host panel should open on the whole drawing and leave closer inspection to the zoom controls. When the host supplies the colour roles (`SvgColorVariables`), the card around the plot leaves the surface to the host.

The viewport is a keyboard target: `+` and `-` zoom, `0` fits, and the arrow keys pan (Shift pans further). Arrow keys on a focused node still move between related elements.

`.Html(html => html.FindControls())` adds a find row inside the diagram card, above the plot, for layouts without force graph controls (which already carry their own search). It matches node labels, ids, kinds and group names as you type, narrows by group and by node kind (named as the legend's node-kind entries name them, otherwise by the kind value), highlights the matches with the edges between them while the rest dims, and moves the viewport to them without dropping below the readable zoom. Enter selects and focuses the first match; Escape clears the find. Hosts can drive it with `cfx-topology-set-find` (`query`, `group`, `kind`, optional `reveal: false`) and listen for `cfx-topology-find`. The gallery's `visual-dense-service-estate-navigator.html` shows twelve sites and 93 services this way.

```csharp
var options = new TopologyRenderOptions { ReadableDenseLayout = true, NodeDisplayMode = TopologyNodeDisplayMode.Tile }
    .Html(html => html.FindControls());
chart.SaveInteractiveHtml("estate.html", options);
```

Static SVG and PNG output is unchanged. For print or email, split a dense topology into readable pages with `PrepareReport` (see [Split dense topologies into report pages](#split-dense-topologies-into-report-pages)); collapsed and expanded hierarchy views use `TopologyHierarchyView` (see [Organization hierarchy views](#organization-hierarchy-views)).
A chart can carry the options it was designed for: `.DefaultRenderOptions(options)` stores a copy in `TopologyChart.DefaultRenderOptions` (setting the property directly stores the instance you pass). `ToSvg`, `ToPng`, the static and interactive HTML renderers, `Prepare`, `TopologyLayoutDiagnostics.Analyze`, animated exports, and visual-artifact rendering and interchange use them when the call passes no options. Options passed to a call replace the stored ones as a whole. A builder can therefore return one chart and every host draws the same layout. Helpers that take no chart (`TopologyHtmlRenderer.StyleSheet`, `HtmlInteractiveTopologyRenderer.Script`, `HtmlInteractiveAssetFiles.TopologyScript`) still need the options passed in, for example when a stored `CssClassPrefix` must match host-registered assets. Report pagination (`PrepareReport`) and the graph explorer (`ToGraphScene`) choose their own layout options and do not read the stored ones.

`TopologyRenderOptions` also supports reusable render presets and node display modes:

- `TopologyViewPreset.Grouped`, `Ungrouped`, `Connectivity`, `Dependency`, `Offenders`, `Compact`, and `MetricLabels` compose common static dashboard perspectives.
- `.MonitoringDashboardStyle()` applies a reusable premium monitoring treatment: softer group fills, thinner muted hierarchy edges, compact arrow markers, no edge-label plates, merged legends, and `TopologyMapBackgroundStyle.SoftSilhouette` for geographic topology. Use it when matching operational dashboards such as topology explorers, replication mesh views, subnet/site-link maps, and region maps without writing SVG markup in examples.
- `.GroupSurfaceStyle(TopologyGroupSurfaceStyle.Neutral)` composes with the monitoring style when site or replication panels should read as white dashboard cards with status-colored borders instead of tinted region containers.
- `IncludeGroupStatusDots` renders compact monitoring-style health dots in group headers. The monitoring dashboard style enables these by default so grouped site cards expose state without relying only on border color.
- `Geography.IncludeRegionHulls` renders soft status-colored region circles around coordinated geographic groups. The monitoring dashboard style enables these by default so map/topology mixes read like regional health clusters rather than loose map pins.
- `Geography.RegionHullPadding`, `Geography.RegionHullMinRadius`, and `Geography.RegionHullMaxRadius` tune cluster hull sizing without changing node coordinates; monitoring dashboard style uses tighter hull defaults so map clusters do not dominate WAN routes or callout cards.
- `Geography.PreferCalloutMapEdges` makes geographic callouts prefer dashboard-style map-edge placements before near-anchor placements. The monitoring dashboard style enables this so callout cards do not cover the main route arcs.
- Monitoring geographic routes render a clean underlay below WAN arcs, and callout leaders are routed as compact polylines with their own underlay so route labels, callouts, and map silhouettes remain visually separated in SVG and PNG exports.
- Monitoring non-map routes also render a slim route underlay for primary links, replication paths, mappings, and connectivity edges. Subtle or muted fabric stays quiet, while primary crossing paths keep the small visual separation expected in dense mesh diagrams.
- `TopologyMapBackgroundStyle.Auto`, `DottedLand`, and `SoftSilhouette` let hosts choose whether geographic topology uses point-sampled land or filled world/regional silhouettes. World topology now has boundary geometry, so monitoring-style world maps no longer have to fall back to the dotted land layer.
- `TopologyNodeDisplayMode.Card`, `CompactCard`, `Tile`, `Pill`, `Icon`, `Dot`, and `Hidden` let the same model render as full report cards, site tiles, dense dashboard summaries, or invisible route anchors for clean edge termination at group borders.
- `IncludeIconLabels` lets icon-mode nodes render short labels below the glyph, which is useful for replication partner diagrams where the marker should stay compact but domain controller names must remain visible.
- Individual nodes can set `DisplayMode` or use `.UpdateNode("node-id", n => n.DisplayMode(TopologyNodeDisplayMode.Dot).Badge("+12"))` so a single topology can mix full cards, compact markers, icons, and collapsed count badges.
- Node kinds can use `.UpdateNodes(TopologyNodeKind.Server, n => n.DisplayMode(TopologyNodeDisplayMode.Card))` so a host can keep branches as compact tiles while rendering servers, bridgeheads, databases, or selected assets as wider cards.
- `IncludeTileSubtitles` adds compact subtitle chips below tile labels for subnet CIDRs, roles, queue labels, or site metadata when a dense map needs those details visible.
- `AllowMultilineNodeLabels`, `WrapNodeLabels`, `MaxNodeLabelLines`, and `MaxNodeSubtitleLines` let entity cards render explicit line breaks or word-wrapped labels in SVG and PNG. This is useful for relationship overviews where a node needs a primary name plus issuer, owner, count, confidence, or evidence context without forcing the host to pre-render text.
- `CardSubtitleMode = TopologyCardSubtitleMode.Chip` renders card and compact-card subtitles as status-like chips inside node cards for bridgeheads, servers, selected assets, or health labels.
- `CanvasSurfaceStyle = TopologyCanvasSurfaceStyle.Panel` or `PanelGrid` adds the framed dashboard surface behind non-geographic topology content, so standalone SVG/PNG exports can match card-based relationship maps without requiring a host page background.
- `TopologyViewPreset.RelationshipOverview` and `.RelationshipOverviewStyle()` compose the monitoring visual treatment, framed grid surface, tinted accent-band card nodes, centered legend/node glyphs, wrapped labels, lightweight relationship-label plates, rounded orthogonal relationship routes, chevron direction markers, status badges, selected-state hooks, and focused legends for entity relationship maps, dependency overviews, and evidence correlation diagrams.
- `TopologyRenderOptions.IncludeEdgeLabelBackplates` can be disabled for route-label styling closer to network maps where latency labels sit directly on the route.
- When monitoring-style edge label backplates are enabled, they render as lightweight visible plates in SVG and PNG. Multi-line monitoring labels reserve extra no-plate clearance from their own route and draw a subtle route mask behind stacked text. Masks are surface-aware, so a label inside a tinted group panel uses that group fill instead of painting a white patch over the panel. Label placement is priority-aware so selected/critical labels reserve readable lanes before subtle context labels.
- Monitoring edge labels use wider fallback candidates and a larger reserved gap around labels already placed. This keeps dense replication metrics from stacking into unreadable clusters when several routes share the same natural midpoint.
- Groups can carry a short `Symbol`; the built-in `region` / `globe` symbol renders a small geographic mark in the group header.
- Groups can set `.UpdateGroup("group-id", g => g.Color(ChartColor.FromHex("#8B5CF6")))` to keep region or product identity color independent from health status; the health remains in `data-cfx-status`.
- Nodes can set `.UpdateNode("node-id", n => n.Color(ChartColor.FromHex("#2563EB")))` for the same identity/status split on hubs, selected sites, collapsed clusters, or service nodes.
- Render options can set `.SelectedGroupId("region-id")`, `.SelectedNodeId("node-id")`, and `.SelectedEdgeId("edge-id")` when a static export should show the currently selected site, region, or path without filtering or dimming other elements. SVG emits `data-cfx-selected` and selected classes; PNG renders matching selected outlines.
- `NodeSurfaceStyle` can render neutral cards, subtle tinted cards, or accent-band cards. Nodes can also set `BackgroundColor`, for example with `.UpdateNode(id, n => n.BackgroundColor(...))`, when a host needs a particular relationship card fill while keeping icons, labels, and exports deterministic.
- Node kinds can be styled in one reusable pass with `.UpdateNodes(TopologyNodeKind.Certificate, n => n.Color(ChartColor.FromHex("#2563EB")).BackgroundColor(ChartColor.FromHex("#EFF6FF")))`. Use `.NodesOfKindStyle(..., color: ChartColor.FromHex("#2563EB"), backgroundColor: ChartColor.FromHex("#EFF6FF"), iconId: "common:certificate")` when a host wants accent, fill, and icon assignment to be applied together without caring about helper call order. This is useful for relationship cards where certificates, owners, endpoints, services, organizations, or other host-mapped concepts need stable visual identity across several topology diagrams.
- Edges can set `.UpdateEdge("edge-id", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))` or `Dotted` when relationship type should control line style separately from health status. Use `.UpdateEdge(id, e => e.Color(...))` or the `color` argument on `AddEdge(...)` when relationship type should control route color independently from health status.
- Legend node entries can use `AddNodeKind(..., symbol: "TLS", backgroundColor: ChartColor.FromHex("#EFF6FF"), iconId: "common:certificate")`, and legend edge entries can use `AddEdgeKind(..., lineStyle: TopologyEdgeLineStyle.Dotted)`, so "verified", "observed", and "inferred" legend keys match the actual markers and route styles instead of always showing generic symbols. An edge entry without a line style follows the edges of its kind: dashed or dotted when every edge of that kind is drawn that way, solid otherwise (including when the edges differ, for example by status).
- Auto, enriched, and merged legends infer shared node-kind accent/background colors, icon ids, edge-kind colors, and edge-kind line styles when every item in that inferred legend bucket uses the same explicit styling. Enrich mode preserves explicit legend labels/order and fills missing marker details from inferred data without adding unrelated inferred rows; merge mode also appends missing inferred rows. Reusable calls such as `.UpdateNodes(kind, ...)`, `.NodesOfKindIcon(...)`, `.NodesOfKindStyle(...)`, and `.UpdateEdges(kind, ...)` keep the legend aligned without hand-building per-chart legend entries.
- `ArrowMarkerStyle` supports triangle, chevron, diamond, and circular endpoint markers for static SVG/PNG relationship maps where different arrow treatments better match a compact dashboard or evidence-flow view.
- `EdgeCornerStyle = TopologyEdgeCornerStyle.Rounded` renders orthogonal routes with rounded bends in SVG and PNG while keeping the same deterministic edge points, route diagnostics, labels, and hit metadata.
- Edges can set `.UpdateEdge("edge-id", e => e.Emphasis(TopologyEdgeEmphasis.Subtle))` when they should preserve health color but recede behind primary paths in SVG and PNG output, such as replication fan fabric or backup route context. Use `.UpdateEdge("edge-id", e => e.Muted())` for quiet internal structure that should become neutral/gray, such as hub-to-branch hierarchy lines.
- Edge kinds can be styled in one reusable pass with `.UpdateEdges(TopologyEdgeKind.Dependency, e => e.LineStyle(TopologyEdgeLineStyle.Dashed).Emphasis(TopologyEdgeEmphasis.Subtle).Color(ChartColor.FromHex("#64748B")))`, which is useful for map spokes, dependency fabric, ownership routes, risk links, or any relationship class that should stay visually consistent across projects.
- Edges can set `.UpdateEdge("edge-id", e => e.LabelOffsetX(x).LabelOffsetY(y))` to tune label placement in dense panel-like diagrams while preserving route geometry and SVG/PNG parity.
- SVG and PNG render routes by visual priority instead of declaration order: subtle dependency fabric draws first, critical/strong routes draw later, and selected routes draw last. SVG emits `data-edge-render-order` so hosts can validate layering deterministically.
- `EdgeLabelMetricKey`, `EdgeSecondaryLabelMetricKey`, and `EdgeTertiaryLabelMetricKey` allow hosts to switch route labels from default edge text to metrics such as `transport`, `cost`, `lag`, `queue`, `owner`, or `lastSuccess`; `.IncludeEdgeLabels().EdgeLabelMetricKey("lag").EdgeSecondaryLabelMetricKey("queue").EdgeTertiaryLabelMetricKey("transport")` sets the stacked metric label keys.

## Words the renderers write

The SVG title and description of a diagram come from `chart.Accessibility(...)` when set, otherwise from `TopologyChart.Labels`: `UntitledTopology` names a diagram without a title and `AccessibleTextFormatter` writes the description from `ChartDescriptionFacts` of kind `Topology` (node, group, and edge counts), the same facts charts pass to `ChartLabels.AccessibleTextFormatter`. `UntitledReport` titles a report split from an untitled diagram. Labels are copied to prepared charts and report pages. The optional HTML adapter localizes browser controls separately from these native descriptions. Configure a renderer when it is reused across pages or fragments:

```csharp
var renderer = new HtmlInteractiveTopologyRenderer();
renderer.Localization.Language = "pl-PL";
renderer.Localization[HtmlChartText.TopologyFindPlaceholder] = "Szukaj węzła, relacji lub grupy";
renderer.Localization[HtmlChartText.TopologyVisibleSummary] = "Widoczne węzły: {nodes}; relacje: {edges}";
var html = renderer.RenderPage(topology);
```

The normal extensions also accept a localization callback. Pass `options` explicitly so existing presentation-callback overloads retain their meaning:

```csharp
var html = topology.ToInteractiveHtmlPage(options: null, configureLocalization: text => {
    text.Language = "ar";
    text.Direction = HtmlChartTextDirection.RightToLeft;
    text[HtmlChartText.TopologyControls] = "أدوات المخطط";
});

var report = topology.PrepareReport();
var reportHtml = report.ToInteractiveHtmlPage(text => {
    text.Language = "pl-PL";
    text[HtmlChartText.ReportFindPlaceholder] = "Nazwa lub identyfikator";
});
```

Unspecified messages use English. Localized controls, inspector field names, scenario summaries, and report navigation keep authored node/group/edge labels, IDs, status values, metadata, and source-language search intact. Message values are inserted once as text, so braces in an authored label are not treated as placeholders. Number/date formatting and native diagram descriptions keep their existing owners.

`RenderFragmentWithoutAssets` uses the same renderer configuration. The host must register the native topology stylesheet and `HtmlInteractiveAssetFiles.TopologyScript(options)` for the same options, including any custom CSS prefix. Complete pages can instead pass `HtmlAssetReferences` to `RenderPage` and write that public asset through `HtmlInteractiveAssetFiles.WriteTo`; the runtime includes its shared localization resolver.

## Host Boundaries

HtmlForgeX can later provide cards, toolbars, sidebars, filters, tabs, inspectors, and event panels around the SVG. TestimoX or another product can later collect and calculate product-specific health, then convert that data into `TopologyChart`. ChartForgeX should not connect to Active Directory, hardcode TestimoX data, or implement dashboard page layout.

The example console app writes sample diagrams to the `topology-demo/` subdirectory of its output folder and copies the focused previews to that output root. Use `--output <directory>` to select a review location. The diagrams use sample data and demonstrate how a host can map its own product concepts onto the generic topology model:

- `site-topology.svg`
- `replication-mesh.svg`
- `subnets-site-links.svg`
- `geographic-topology.svg`
- `dc-connectivity.svg`
- `service-dependency.svg`
- `icon-palette.svg`
- `visual-entity-relationship-overview.svg`
- `visual-mini-correlation-map.svg`
- `visual-evidence-timeline-relationship.svg`
- `visual-impact-dependency-overview.svg`
- `visual-ownership-evidence-bundle.svg`
- `visual-geographic-topology-map.svg`
- `service-dependency-api-neighbors-view.svg`
- `service-dependency-critical-dependencies-view.svg`
- matching `.png` and `.html` files
- focused view examples for EMEA, selected-node neighbors, DC-level replication, offender highlighting, compact service dependencies, critical dependencies, and critical replication paths
- `index.html`

## Prepare once for multiple outputs

`ShareIncomingTrunks = true` is an opt-in companion to `ReadableDenseLayout`. Planned solid relationships of the same kind into one target can join a common tail when their status, stroke, target port, marker, selection and highlight state match. Named target ports keep their authored attachment. Dashed, fixed and waypoint relationships retain separate routes. SVG and PNG paint a shared tail and target marker once; SVG keeps a full hit route for each relationship. `Analyze().RouteOverlaps` identifies these tails with `IsIntentional`, so hosts can distinguish a requested bus from accidental overdraw.

```csharp
var options = new TopologyRenderOptions {
    ReadableDenseLayout = true,
    ShareIncomingTrunks = true
};
topology.SaveSvg("shared-inputs.svg", options);
topology.SavePng("shared-inputs.png", options);
```

The generated gallery includes `visual-topology-shared-trunks` and `visual-topology-mixed-routing` as SVG, PNG and static HTML examples. In interactive HTML, the single tail follows the visible active relationship through focus and filters. Live force views keep independent movable routes. Routing is a bounded readability heuristic: it cannot guarantee a crossing-free drawing, and preserving fixed geometry or a named attachment can leave unavoidable overlap.

`Prepare()` validates and detaches a topology layout so SVG, PNG, diagnostics, and semantic interchange use the same node and group positions. Later edits to the source chart or render options do not change the snapshot. External artwork files and system fonts remain host resources.

```csharp
var prepared = topology.Prepare();
File.WriteAllText("topology.svg", prepared.ToSvg());
File.WriteAllBytes("topology.png", prepared.ToPng());
var envelope = prepared.ToInterchangeEnvelope();
var readability = prepared.AssessReadability(1200, 800);
```

`AssessReadability` reports node collisions, out-of-bounds nodes, and the scale needed to fit a target display. `NeedsDetailViews` indicates a geometric readability concern. It cannot certify label legibility, contrast, or whether the relationships communicate the intended meaning. Interchange preserves authored waypoints; it does not capture every renderer-computed route or curve.

`topology.ToVisualArtifact().NaturalSize` reports the prepared geometry, including content expansion and dense-layout height fitting. Setting `PreserveNaturalSize = true` renders that geometry at its discovered size without running layout in a different viewport. Replacing `NaturalSize` explicitly retains the caller's viewport-sizing contract.

## Split dense topologies into report pages

`PrepareReport()` creates a page summary, detail pages, and indexes without dropping source objects or relationships. The defaults use at most 12 cards and 24 internal relationships per page, with cards at least 240 pixels wide and additional limits from the page dimensions. `MaximumEdgesPerPage` bounds relationship density; self relationships attached to one indivisible node can exceed that budget. Ungrouped nodes come first, followed by groups in their declared order; nodes within each group retain source order. Detail pages reflow cards and retain their internal edges; cross-page edges appear in `CrossPageLinks`, with one-based source and target page numbers. `NodePages` maps every source node id to its detail page.

```csharp
var report = topology.PrepareReport(new TopologyReportOptions {
    PageWidth = 1200,
    PageHeight = 800,
    MaximumNodesPerPage = 12
});
File.WriteAllText("overview.svg", report.Overview.ToSvg());
for (int i = 0; i < report.Pages.Count; i++) {
    File.WriteAllText($"page-{i + 1}.svg", report.Pages[i].ToSvg());
}
```

`Overview` contains a summary node for each page and counts relationships between pages. `Source` retains the complete prepared topology and its semantics. Set `TopologyReportOptions.IconCatalog` for custom artwork and `RequireResolvedIcons = true` to reject missing icon identifiers. Preparation snapshots the catalog for source and detail exports. Each detail page is also a `PreparedTopology`, so callers can export it or pass its envelope to native-document adapters without laying it out again.

Report pages remove visual group containers while retaining each node's original group id in `Metadata["report.sourceGroupId"]`. A card larger than the requested page expands that page; use `AssessReadability(PageWidth, PageHeight)` to detect the resulting fitting cost. Pagination bounds node density, but dense internal connections and long labels still need inspection. Cross-page links are explicit index entries, not automatically rendered continuation connectors.

The HTML adapter renders a complete navigator with `report.ToInteractiveHtmlPage()` from `ChartForgeX.Interactivity.Html`. It mounts one SVG at a time, searches node names and stable ids with at most 20 visible results, and links cross-page relationships to their destination pages. Relationship navigation displays 20 entries per batch with previous/next controls; undisplayed entries remain data rather than hidden buttons. Natural-size scrolling is the default; readers can choose Fit page when an overview matters more than label size. Export SVG or PNG separately for readers without JavaScript.

### Node accent sources

`TopologyRenderOptions.AccentSource` defaults to `TopologyAccentSource.Auto` (explicit node color, then icon color, palette, status). `Status` uses the node health status at render time, even after assigning an icon or explicit color. It preserves the Status paint role and `SvgColorVariables` bindings through late `Theme` and `ThemeMode` changes. `Icon` uses the icon color or status; `Explicit` uses the authored node color or palette, then status, ignoring icon color. Icon assignment no longer copies a catalog color into `node.Color`; the renderer resolves it from the catalog.

The graph explorer uses the same rule through `chart.ToGraphScene(o => o.AccentSource = TopologyAccentSource.Status)`. In Status mode the projection retains the node status and leaves accent colors implicit, so the explorer's light/dark toggle repaints them. Explicit backgrounds remain authored.


## Organization hierarchy views

`TopologyHierarchyView` captures exact collapsed node IDs, sibling tie order and an optional existing layered direction.
Use `TopologyRenderOptions.HierarchyView` with the ordinary `Prepare()`/SVG/PNG path, or `PrepareHierarchy(context, view)`
when a host supplies the common native frame. Null or an empty request restores the complete captured hierarchy.
The source graph is detached before projection: descendants are hidden without deleting source nodes or inventing aggregate nodes.
A visible collapsed card adds a localized `Hidden` detail count; its authored badge and detail rows stay intact.
`TopologyLabels.HiddenDescendants` supplies that caption. Other display modes retain the count as semantic facts.

```csharp
var view = new TopologyHierarchyView(
    collapsedNodeIds: new[] { "engineering" },
    nodeOrder: new[] { "operations", "engineering" },
    layoutDirection: TopologyLayoutDirection.LeftToRight);
var prepared = organization.Prepare(new TopologyRenderOptions { HierarchyView = view });
File.WriteAllText("organization.svg", prepared.ToSvg());
File.WriteAllBytes("organization.png", prepared.ToPng());
```

Parent order remains authoritative; the supplied order only resolves sibling ties. Unlisted siblings retain the ordinary identifier tie order.
Collapsed IDs under an already collapsed ancestor are retained so expanding that ancestor restores the inner request. Unknown and duplicate IDs reject
before changing the source. A hierarchy previously filtered by `AddHierarchy` begins at that existing source boundary; excluded inputs are not recovered.

The visible portable envelope keeps its prepared bounds. Its optional `Topology.Hierarchy` block separately retains a typed raw authored source,
including all captured nodes, relationships, details, embedded artwork, scenarios and annotations. `ToTopologyHierarchySource()` restores that raw graph
with its authored layout mode, positions and automatic-size/position flags. `ToTopologyChart()` continues to restore only the visible Manual projection.
The raw source cannot recursively contain another hierarchy source. Parent and source share the existing portable JSON value, size and depth budgets.
Native theme callbacks and host rendering options are not portable, and a round trip does not promise identical paint without the original host context.

## Orthogonal crossing paint

`TopologyChart.CrossingPaint` adds paint at proper crossings of final native straight segments. Null preserves ordinary SVG, PNG and portable output. `new TopologyCrossingPaint()` requests Arc presentation with a maximum radius of six logical units; Gap leaves a break in the later painted route. Routing priority, presentation priority and declaration order select the actual overpass through the existing edge paint order.

```csharp
chart.CrossingPaint = new TopologyCrossingPaint(TopologyCrossingPaintStyle.Arc, radius: 6);
var saved = chart.Prepare().ToInterchangeEnvelope();
var editable = VisualArtifactInterchangeEnvelope.FromJson(saved.ToJson()).ToTopologyChart();
editable.CrossingPaint = new TopologyCrossingPaint(TopologyCrossingPaintStyle.Gap, radius: 8);
```

Crossings retain two logical units from bends and the greater existing endpoint-marker clearance. Neighboring crossings may reduce the radius; a hop below 60% of the requested radius is omitted. T junctions, shared endpoints and collinear overlaps receive no hop. Diagonal segments remain ordinary native paint. Unsupported curves reject by default; `TopologyCrossingCurveHandling.SkipUnsupported` keeps their actual ink unchanged and excludes them from crossing detection. Live browser force rewrites cannot use this static policy. Rounded and stepped interpolation composition requires the same resolved native path eligibility owner; a raw curve control polyline is never treated as a straight crossing route.

Markers, labels, shared-trunk relationships and semantic hit routes retain their true logical routes. The ordinary line layers apply the same stroke, alpha and dashes to the replacement native path. Natural bounds include the bridge. Common version-2 topology JSON retains the immutable policy and a fitted internal unit factor when necessary, so radius and bend clearance scale together once. A new public policy starts in fresh logical units. The factor must remain positive and at most 4096, with finite derived coordinates; requested paths also retain the existing 1024-path, 4096-command-per-path and 65536-total-command limits plus 100000 segment-pair visits. Exceeding these bounded work limits rejects the request before paint.

The `--topology-crossings-only` example mode writes native Arc/Gap/ordinary diagrams, source-backed Swimlane examples and complete ordinary-package C# programs in compact/wide light/dark forms. Source-backed examples use the Mermaid package; native recipes compile with Core alone.

### External captions and glyph slots

`TopologyNode.CaptionPlacement`, `CaptionSurface`, `CaptionGap` and `CaptionTextStyle` control an enabled external caption for Icon and Tile nodes. An Artwork node admits its caption when `CaptionPlacement` is explicit. A hidden or empty label stays hidden; a surface or text style alone does not reveal an Artwork caption. `CaptionTextStyle.FontSize` is a literal logical size. The same measured caption bounds reserve layout, routing and fitting space and drive native SVG/PNG paint.

Null preserves the display mode's existing output. Explicit Top placement and caption gaps currently require Manual or Layered layout. Actor shapes, enclosed node modes and embedded tables reject incompatible external caption policies before preparation.

`GlyphScale` scales the existing external Icon/Tile glyph, symbol fallback or captured artwork uniformly in its native coordinate system before viewport scale. The standard Icon glyph cell is 26 logical units; other incumbent glyph cells retain their native size. Preparation measures the actual surface, marks and stroke overflow and rejects a glyph that exceeds its preserved body slot. Increase the body dimensions or choose a smaller scale. Actor shapes and embedded tables do not admit this policy.

`CornerRadius` applies to Rectangle/Rounded and unshaped card/artwork surfaces. It uses logical units and clamps to half the body. The contour, caption allocation and named/automatic attachment owners use the same radius. Null preserves existing geometry, primitive order and output.

`BorderColor` independently selects a node's own contour strokes, including numeric shape parts. Null retains existing `Color` behavior. It leaves glyphs, accent fills, captions, badges and selection ink under their existing paint owners; `none` and transparent colors use the safe native color resolver.

Captured Artwork keeps its existing frame behavior by default. A nonempty `BackgroundColor`, nonnull `BorderColor`, `StrokeWidth`, `SurfaceOpacity` or `CornerRadius`, or a nonempty dash pattern explicitly admits a contour frame behind successfully captured artwork. Whole-object opacity alone does not admit a frame. Image crop, selection and pixel colors keep their existing owners.

Readable dense obstacle routing rejects a named Top/Bottom port that passes through its node’s enabled external caption. Newly opted-in external captions also reject an explicit occupied side before preparation; automatic or inferred sides keep the existing routing choice. Admitted named side ports retain their identity and authored offset. Authored paths and waypoints retain their own route ownership.
