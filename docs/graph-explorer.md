---
description: "Build host-neutral graph scenes with hierarchy, patches and performance budgets, then explore them through the optional native HTML adapter."
---

# Graph Explorer

ChartForgeX separates graph data from browser behavior:

- `ChartForgeX.Interactivity` owns the dependency-free, host-neutral `GraphScene` document: nodes, edges, clusters, hierarchy, level of detail, performance budgets, and atomic patches.
- `ChartForgeX.Interactivity.Html` turns that document into a self-contained explorer with SVG, Canvas, and WebGL rendering. The generated page has no CDN, JavaScript framework, or runtime package dependency.
- `TopologyChart` remains the deterministic topology owner for static SVG, PNG, HTML, reports, maps, and scenarios. `ToGraphScene(...)` is the optional bridge when a topology needs large interactive exploration.

This keeps report and email output deterministic while letting browser, desktop, or native adapters reuse the same graph contract.

## Build a hierarchy

```csharp
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;

var graph = GraphScene.Create("service-estate", "Service estate")
    .AddNode("estate", "Global estate", node => {
        node.Kind = "platform";
        node.BadgeText = "42";
        node.SecondaryLabel = "9 sites";
        node.Shape = GraphNodeShape.Image;
        node.ImageUrl = "data:image/svg+xml,...";
    })
    .AddNode("europe", "Europe", node => {
        node.ParentId = "estate";
        node.Kind = "region";
        node.Status = "warning";
        node.BadgeText = "18";
        node.SecondaryLabel = "4 sites · 18 workloads";
    })
    .AddNode("identity", "Identity plane", node => {
        node.ParentId = "europe";
        node.Kind = "identity";
        node.Status = "healthy";
    })
    .AddEdge("estate-europe", "estate", "europe", configure: edge => {
        edge.Kind = "hierarchy";
        edge.Directed = true;
        edge.LayoutDirected = true;
    })
    .AddEdge("europe-identity", "europe", "identity", configure: edge => {
        edge.Kind = "hierarchy";
        edge.Directed = true;
        edge.LayoutDirected = true;
    });

graph.Options.SuperTopologyDefaults();
graph.Options.Layout.Mode = GraphLayoutMode.Hierarchical;
graph.Options.Layout.Direction = GraphLayoutDirection.LeftToRight;
graph.Options.Hierarchy.InitialRootNodeId = "estate";
graph.Options.Hierarchy.InitialDepth = 1;

var html = graph.ToGraphExplorerHtmlPage(options => {
    options.PageTitle = "Service Estate";
    options.RenderBackend = HtmlGraphRenderBackend.Svg;
});
File.WriteAllText("service-estate.html", html);
```

Image nodes stretch the complete source image to their image rectangle; circular nodes then clip it to a circle. SVG and PNG use the same scaling. Supply an image with a matching aspect ratio when its original proportions must be preserved.

Double-clicking a node with children enters that node. Double-clicking empty graph space returns one level; `Escape`, `Backspace`, and Left Arrow do the same from the graph. Every breadcrumb segment is clickable, while `Overview` and `Up` remain explicit accessible controls. Search Enter selects and centers the first match. Semantic zoom reduces labels in overview mode and reveals secondary labels and badges in detail mode.

`ParentId` is a real validated contract: missing parents, self-parenting, and cycles fail before rendering. `ParentClusterId` provides the same structural relationship for nested cluster descriptions.

## Card nodes

`GraphNodeShape.Card` draws a rounded card with a fixed, accessible layout: the image (or icon text) on the left, `Label` as the title, `SecondaryLabel` as the subtitle, `BadgeText` in the top corner and the status dot in the bottom corner. It covers what HTML node templates are usually used for (a person or device card with an avatar, a name, a role and a count) without injecting host HTML, so cards render the same in SVG, Canvas, WebGL and exported SVG/PNG.

```csharp
var graph = GraphScene.Create("directory", "Directory estate")
    .AddNode("dc01", "DC01", node => {
        node.Shape = GraphNodeShape.Card;
        node.ImageUrl = "data:image/svg+xml,...";   // keeps its aspect ratio inside a 32 px slot
        node.ImageAlt = "Domain controller";
        node.SecondaryLabel = "Warsaw · 4 roles";
        node.BadgeText = "3";
        node.Status = "warning";
    })
    .AddNode("warsaw", "Warsaw", node => {
        node.Shape = GraphNodeShape.Card;
        node.IconText = "S";                         // shown when there is no image
        node.SecondaryLabel = "Site";
    })
    .AddEdge("dc01-warsaw", "dc01", "warsaw");
```

`Size` sets the card width (2.9 × `Size`); sizes below 62 use 62, which is a 180 px card. Without an image or icon, the text starts at the left edge and uses the whole card. Titles and subtitles that still don't fit end with an ellipsis; the tooltip, search and screen readers keep the full text. Patches can add cards with `shape: 'box'` and `card: true`.

Coming from vis-network HTML nodes (`VisNetworkHtmlNode` in HtmlForgeX): the card's header text becomes `Label`, the body or caption becomes `SecondaryLabel`, an image becomes `ImageUrl`, a badge becomes `BadgeText`, and a status colour becomes `Status`. Lists, tables and progress bars inside a node belong in the tooltip or a side panel instead.

## Layout progress

Large graphs that run physics on load show a progress bar while the first layout settles, like vis-network's loading bar. It reports how far the layout has come through its iteration budget, hides when the layout stabilizes or the reader pauses it, and never comes back for later reheats after a drag or a patch. The bar is a `role="progressbar"` element with a localizable label (`HtmlChartText.GraphLayoutProgress`); it doesn't block the stage.

```csharp
var html = graph.ToGraphExplorerHtmlPage(options => {
    options.IncludeLayoutProgress = true;        // default
    options.LayoutProgressMinimumNodes = 150;    // default; smaller graphs settle too quickly to need it
});
```

The runtime also raises `cfxgraphlayoutprogress` with `graphId`, `progress` (0 to 1) and `done`, so a host can drive its own loading indicator:

```js
document.addEventListener('cfxgraphlayoutprogress', event => {
  status.textContent = event.detail.done ? 'Ready' : Math.round(event.detail.progress * 100) + '%';
});
```

The bar appears only when the scene enables `RuntimePhysics` and `Stabilization` and the solver isn't `StaticPrepared` or `None`; prepared layouts are already in place when the page opens.

## Premium themes and accessibility

The HTML adapter owns one responsive explorer shell rather than leaving each generated page to invent its own fields, graph controls, physics panel, breadcrumbs, focus treatment, and minimap. Search, filters, and appearance live in the discovery header. Hierarchy and graph commands float inside the stage, where icon-only actions have accessible names and custom tooltips; export formats open as a labeled popover instead of three unexplained glyphs. The shell and all three rendering backends consume the same theme tokens.

`System` is the default. It follows `prefers-color-scheme` until the reader chooses Light or Dark, and the choice is reused on the same origin by default:

```csharp
var html = graph.ToGraphExplorerHtmlPage(options => {
    options.ThemeMode = ThemeMode.Auto;
    options.IncludeThemeToggle = true;
    options.PersistThemePreference = true;
});
```

Use `Light` or `Dark` for a fixed initial mode. Set `IncludeThemeToggle = false` when a host owns appearance, and set `PersistThemePreference = false` for isolated report pages that should not reuse a browser choice. Hosts can change or inspect the current mode without rebuilding the page:

```javascript
ChartForgeXGraphExplorer.theme("service-estate", "dark");
const appearance = ChartForgeXGraphExplorer.theme("service-estate");
// { mode: "dark", active: "dark" }
```

Every change raises `cfxgraphthemechange` with `mode` and resolved `active` colors. Scoped CSS custom properties such as `--cfx-color-accent`, `--cfx-color-surface-raised`, `--cfx-color-paper`, and `--cfx-color-focus` are the supported host override seam. Canvas, WebGL, the minimap, SVG, and exported SVG all resolve through the same palette. Authored node fills remain unchanged across themes; cards without an authored fill use the active card surface. Label colors adapt for contrast against their actual card, label plate or graph background.

Accessibility behavior is part of the adapter contract:

- Controls have explicit names, logical groups, visible text where it helps orientation, and a high-visibility focus ring.
- SVG uses one roving tab stop. Arrow keys move spatially between visible graph items; Home and End jump to the bounds; Enter or Space select. This keeps large graphs out of the normal page tab sequence.
- Canvas and WebGL expose one labeled keyboard surface. Arrow keys move the current node selection and announce it.
- Search results, selection, hierarchy, physics, and appearance state use polite live regions without replacing visible status.
- `prefers-reduced-motion: reduce` suppresses intermediate stabilization frames, connected-node bounce during dragging, and release momentum while retaining deliberate drag and final layout results.
- `forced-colors: active` and `prefers-contrast: more` replace decorative surfaces with system colors and strengthen structural borders. Status and selection remain distinguishable by stroke, text, or state—not color alone.
- At narrow widths, search and named filters remain in the header while the graph command rail becomes a horizontally scrollable bottom dock. The breadcrumb stays inside the stage and the theme action keeps its accessible name.

These defaults target [WCAG 2.2 contrast](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html), [focus visibility](https://www.w3.org/WAI/WCAG22/Understanding/focus-appearance.html), and [target size](https://www.w3.org/WAI/WCAG22/Understanding/target-size-minimum.html). Accessibility still depends on callers supplying useful node labels, image alternative text, and status wording.

## Control language

Configure `Localization` on the HTML options to translate explorer controls, search counts, announcements, editing feedback, and appearance descriptions. Messages with named placeholders preserve the supplied values as text.

```csharp
var html = graph.ToGraphExplorerHtmlPage(options => {
    options.Localization.Language = "pl-PL";
    options.Localization[HtmlChartText.GraphSearchPlaceholder] = "Szukaj węzłów i relacji";
    options.Localization[HtmlChartText.GraphMatches] = "Wyniki: {count}";
    options.Localization[HtmlChartText.GraphItemsSelected] = "Wybrane elementy: {count}";
});
```

Unspecified messages use English. Set `Localization.Direction` to `HtmlChartTextDirection.RightToLeft` for right-to-left controls; `Automatic` inherits the embedding document. Graph labels, IDs, kinds, status values, metadata, and numeric facts remain authored. Localization does not change native SVG/PNG labels or the stable values used in host commands. Shared external assets carry the same message resolver as self-contained pages; each explorer keeps its own resolved bundle.

## Hover text and edge styles

Set `Tooltip` on a node or edge to show plain text when the pointer rests on it. Line breaks start new lines, and the text is never read as markup. SVG, Canvas and WebGL all show it beside the pointer. A node's text stays clear of the whole mark, and the text stays inside the window. Keyboard focus on an SVG item shows the same text and links it with `aria-describedby`. On Canvas and WebGL, the selection readout adds it for the item selected with the arrow keys. `HtmlGraphExplorerOptions.TooltipDelayMilliseconds` makes the pointer rest before the text appears. As for charts, the default is no delay and keyboard focus is always immediate.

```csharp
graph.AddNode("api", "API", node => node.Tooltip = "API gateway\nOwner: platform team");
graph.AddEdge("api-db", "api", "db", configure: edge => {
    edge.Tooltip = "Reads and writes\n42 calls per second";
    edge.SourceArrow = true;
    edge.MiddleArrow = true;
    edge.TargetArrow = true;
    edge.Style.SourceArrowShape = GraphEdgeArrowShape.Bar;
    edge.Style.MiddleArrowShape = GraphEdgeArrowShape.Vee;
    edge.Style.TargetArrowShape = GraphEdgeArrowShape.Diamond;
    edge.Style.ArrowScale = 1.5;
    edge.Dashed = true;
    edge.Style.DashPattern = "10 4 2 4";
    edge.Style.Value = 42;          // Mapped onto graph.Options.EdgeWidthScale.
    edge.Style.HoverWidth = 6;
    edge.Style.SelectionWidth = 8;
});
graph.Options.EdgeWidthScale.MinimumWidth = 1;
graph.Options.EdgeWidthScale.MaximumWidth = 8;
```

- Arrows can sit at the source, halfway along the edge (pointing toward the target), and at the target. `Directed` still adds the target arrow.
- `GraphEdgeArrowShape` offers `Arrow` (the default), `Vee`, `Triangle` (open), `Bar`, `Circle` and `Diamond`. `ArrowScale` multiplies every mark on the edge.
- `Style.Value` maps the scene's smallest value to `MinimumWidth` and its largest to `MaximumWidth`. When every value is equal, the edge takes the midpoint. An explicit `Style.Width` wins. Hierarchy stages and neighborhoods keep the widths of the complete scene.
- `HoverWidth` replaces the width while the pointer rests on the edge. `SelectionWidth` replaces it while the edge is selected or highlighted.

Every arrow, including the default arrowhead, is the same polygon in every backend and in `ToGraphSvg`/`ToGraphPng`, filled with the edge's own color. Its size is `ArrowScale × (6 + 1.7 × width)`, where width is the authored or value-mapped width (1.5 when unset), so heavier edges get gently larger arrows and selection or hover never resizes them. Static output has no pointer or selection, so it shows the resting width. Runtime host patches keep the arrow and tooltip settings of an existing edge. The `graph-edge-styles-svg.html`, `-canvas.html` and `-webgl.html` examples, with `graph-edge-styles.svg` and `.png`, show every shape, position, dash pattern and value width.

## Large topology pipeline

Small scenes remain SVG-first because SVG provides rich shapes, images, labels, keyboard targets, and inspectable metadata. As scenes cross their configured thresholds, the same document moves through Canvas and WebGL without changing the C# model.

The large-scene path has four layers:

1. C# computes deterministic initial positions and serializes a compact graph document.
2. The browser creates lightweight runtime items rather than thousands of hidden SVG marks.
3. WebGL2 draws styled routes and compact circular marks in batched buffers. Canvas draws cluster surfaces beneath those marks and rich shapes, images and readable details above them; Canvas also renders the full scene when WebGL2 is unavailable.
4. SVG export materializes complete node and edge artwork on demand, so fast startup does not remove vector export.

The compact document is activated only after a level-of-detail threshold is crossed. Normal SVG scenes retain their complete markup. Large pages therefore avoid the hidden-SVG DOM cost while keeping search, filters, selection, neighborhood focus, cluster state, hit testing, JSON export, and incremental updates.

`SuperTopologyDefaults()` enables a practical starting policy. Every threshold remains configurable:

```csharp
graph.Options.SuperTopologyDefaults();
graph.Options.LevelOfDetail.CanvasPreferredNodeThreshold = 500;
graph.Options.LevelOfDetail.WebGlPreferredNodeThreshold = 2500;
graph.Options.LevelOfDetail.OverviewScaleThreshold = 0.62;
graph.Options.LevelOfDetail.DetailScaleThreshold = 1.12;
graph.Options.Performance.MaxInteractiveWebGlNodes = 30000;
graph.Options.Performance.MaxInteractiveWebGlEdges = 80000;
```

WebGL supports node and edge labels, secondary labels, badges, status indicators, cards, all modeled node shapes, images, and per-edge widths. Curves, prepared polylines, self loops, dashes and directional arrows follow the same geometry and styling rules as Canvas. Compact and moving views reduce labels according to the configured level-of-detail policy; selected and focused items retain their detail. Curved and turning routes, overlapping round dash caps, extremely fine dash patterns and marks beyond the GPU driver's point-size range use the shared Canvas layer. Overlapping mixed marks share that layer to preserve body and status order. Routes that overlap a native fallback route also share an ordered paint pass; separate compact circles and forward straight routes retain GPU batching. Round-capped dash cycles smaller than half a physical pixel render as a continuous stroke when their caps cover the gaps; zooming in restores the visible pattern.

The explorer opens fitted, so every node starts in view. On a narrow page a wide scene fits with small captions; reading it is the job of semantic zoom, search (Enter selects and centers the first match), the status and kind filters, neighborhood focus and hierarchy drill-down, not of a larger opening zoom. `TopologyChart` pages take the other approach: with viewport controls, a topology whose captions would fall below 10 px opens magnified with Fit as the overview (see "Dense topologies in the browser" in `docs/topology.md`).

During dense motion, strokes below one physical pixel use opacity proportional to their width. Zooming into the scene or settling physics restores full stroke geometry.

Panning and zooming reuse retained GPU geometry. Position changes, selection, filters, patches, theme changes and surface resizing invalidate the affected rendering state. If a WebGL context is lost, the explorer switches to Canvas and retains its viewport, selection and graph document; restoration rebuilds the GPU resources. PNG export uses the complete shared Canvas renderer, then restores the current interactive graph, including updates received while images load.

The adapter shares decoded node images between active scenes. Replacing or removing image URLs releases entries after their last scene consumer leaves; disposal releases that scene's entries. An asynchronous PNG export retains its captured images until it finishes or is disposed, so a concurrent host patch cannot evict them. This bounds adapter cache retention by active scenes and exports; it does not impose an image-size limit or control the browser's own image cache.

The generated `graph-rich-rendering-svg.html`, `graph-rich-rendering-canvas.html` and `graph-rich-rendering-webgl.html` examples show the same scene in all three backends, including route updates and WebGL context loss/restoration.

## Runtime physics and dragging

Runtime physics is adapter behavior over the same host-neutral graph document. The HTML adapter implements four distinct solver families:

- `BarnesHut` uses quadtree-accelerated inverse-square repulsion for large general graphs;
- `ForceAtlas2` uses degree-weighted, inverse-linear repulsion for relationship and community graphs;
- `Repulsion` uses direct distance-limited repulsion for smaller scenes;
- `HierarchicalRepulsion` adds level-aware separation for directed layered graphs.

Each solver owns its meaningful settings instead of sharing ambiguous flat knobs. Common velocity, timestep, and stabilization settings remain on `GraphPhysicsOptions`:

```csharp
graph.Options.Physics.Solver = GraphPhysicsSolver.ForceAtlas2;
graph.Options.Physics.MinVelocity = 0.1;
graph.Options.Physics.MaxVelocity = 50;
graph.Options.Physics.Timestep = 0.5;
graph.Options.Physics.AdaptiveTimestep = true;
graph.Options.Physics.Stabilization.Enabled = true;
graph.Options.Physics.Stabilization.Iterations = 700;

graph.Options.Physics.ForceAtlas2.Theta = 0.5;
graph.Options.Physics.ForceAtlas2.GravitationalConstant = -72;
graph.Options.Physics.ForceAtlas2.CentralGravity = 0.01;
graph.Options.Physics.ForceAtlas2.SpringLength = 92;
graph.Options.Physics.ForceAtlas2.SpringConstant = 0.08;
graph.Options.Physics.ForceAtlas2.Damping = 0.4;
graph.Options.Physics.ForceAtlas2.AvoidOverlap = 0.82;
```

Scenes with at least 160 active nodes move physics to a browser worker automatically when the platform supports it. SVG, Canvas, and WebGL consume the same live coordinates, so changing rendering backends does not change drag semantics. Hierarchy navigation, cluster changes, and runtime graph patches rebuild and reheat the active simulation by default.

The worker transfers reusable position buffers and can run up to four batches ahead of the page's acknowledgements. The page keeps the latest batch and paints at most once per animation frame. In a hidden tab the solver can reach convergence or its iteration limit in the background. The page presents the final positions and reports stabilization when animation frames resume. If a drag is still active at the iteration limit, the worker idles until the next drag update or release. Newer drag edits retain their coordinates while neighboring nodes receive physics updates. Removing the graph stops its simulation at the next callback. WebGL retains upload storage and grows it only when a larger visible scene requires more capacity.

Smaller scenes, `HtmlGraphPhysicsThread.Main`, and pages that cannot start the worker run physics on the main thread. Each animation frame runs at least one solver tick and uses half of `FrameBudgetMilliseconds` (at least 1 ms) to decide whether to start another. The runtime paints at most once per frame, rewriting only the nodes that moved and their edges in SVG. If the next frame after a paint arrives more than 50 ms later, the solver keeps running while the runtime waits that long again before painting. Pointer picking stays on the displayed positions until the next paint. The ticks run in the same order whatever the frame rate, so the same start and settings [produce the same layout](#repeatable-layouts). In a hidden tab the main-thread solver waits for animation frames to resume.

A host patch between animation frames starts from the displayed node positions. A patch made from a solver progress handler starts from the positions that `positions()` returns inside that handler.

`ReleaseAndReheat` is the default drag policy. The held node is fixed only while the pointer is down, connected movable nodes keep responding, recent pointer momentum is transferred on release, and the node's original fixed state is restored. Use `PinOnDrop` when the dropped position should become a new fixed anchor:

```csharp
graph.Options.Interaction.NodeDragBehavior = GraphNodeDragBehavior.ReleaseAndReheat;
graph.Options.Interaction.SimulateConnectedNodesWhileDragging = true;
graph.Options.Interaction.DragMomentum = 0.18;
graph.Options.Interaction.ReheatAfterDrag = true;
graph.Options.Interaction.ReheatAfterClusterChange = true;
graph.Options.Interaction.ReheatAfterHierarchyChange = true;
graph.Options.Interaction.ReheatAfterGraphChange = true;
```

The premium configurator is intentionally opt-in. It is useful while tuning an example or host preset, but normal generated reports do not need the extra controls:

```csharp
var html = graph.ToGraphExplorerHtmlPage(options => {
    options.IncludePhysicsConfigurator = true;
});
```

It switches solvers, enables only the applicable fields, updates the document attributes, and reheats the scene. Hosts can perform the same operation without the UI:

```javascript
ChartForgeXGraphExplorer.physics("service-estate", {
  solver: "BarnesHut",
  springLength: 86,
  gravitationalConstant: -2400,
  avoidOverlap: 0.75
});
```

Both `physics` and the configurator check the whole change before applying it. An unknown solver or setting, or a value outside its range, throws an error that names the setting and changes nothing; the configurator puts the previous value back and shows the reason. `physics` skips a known setting that the active solver doesn't have.

Static `ToGraphSvg`, `ToGraphPng`, and stage-image exports never execute browser physics. They remain deterministic, script-free renders of the prepared document or requested hierarchy stage.

### Repeatable layouts

The prepared layout is repeatable without any setup: the same data always starts in the same place. Set a seed to start from a different arrangement that is just as repeatable, for example when the standard one puts two groups on the wrong sides:

```csharp
graph.Options.Layout.Seed = 7;
```

The seed moves only nodes that ChartForgeX places. Nodes with explicit positions stay where they are, including those from a prepared topology layout, and hierarchical layouts don't use the seed. SVG and PNG exports from .NET follow it for graphs with fewer than 40 nodes; larger ones are drawn as hierarchy rings, which have no seed. `ChartForgeXGraphExplorer.getSeed(id)` returns the page's seed, or `null` for the standard layout. The seed is chosen when the page or image is generated.

Physics then runs the same steps from that start on the main thread and in the worker. The start depends on the data, layout options and seed. The settled layout also depends on the physics settings, on the size of the stage, because the layout fills it, and on the browser's own arithmetic. Dragging a node or changing the view during the run changes the result too.

Save physics settings in the browser, for example after tuning them in the configurator, and restore them on another page or in .NET:

```javascript
const settings = JSON.stringify(ChartForgeXGraphExplorer.capturePhysics("service-estate"));
ChartForgeXGraphExplorer.applyPhysics("service-estate", JSON.parse(settings));
```

```csharp
graph.Options.Physics.ApplyJson(settings);
var saved = graph.Options.Physics.ToJson();
```

The document holds the solver, the shared and stabilization settings, and the settings of all four solvers. A setting that is left out keeps its current value. A malformed document, another `version`, an unknown setting or an invalid value is refused as a whole: `ApplyJson` throws `FormatException`, and the browser calls throw an `Error`. `capturePhysics` returns `null` when the scene doesn't enable `RuntimePhysics`.

What each action returns to:

| Action | Positions and pins | Physics settings |
| --- | --- | --- |
| Reload without a saved view | The starting layout | The page's settings |
| `resetPhysics(id)`, or **Reset** in the configurator | Kept; physics runs again from them | The page's settings |
| `resetLayout(id)` | The starting layout; physics then runs as it does on load. With `History` on, undo returns to the earlier positions. | Kept |
| `applyState(id, state)`, or a persisted view | The saved positions; physics stops | The saved settings. A state without them, such as one saved by an earlier version, keeps the current ones. |
| Undo and redo | The positions of that step | Kept |

The page's settings are the ones it was generated with, not the library defaults or the last saved ones. Call `resetPhysics` and then `resetLayout` to repeat the first run.

A data change keeps current positions and, by default, reheats physics from them; it doesn't lay the graph out again. It affects a later `resetLayout` like this:

- a new node starts where the patch put it;
- coordinates in a host `update` become the node's new start, as does its `fixed` state;
- a reader's edit through `change` or a drag moves the node but not its start;
- a removed node is gone, and undoing the removal brings back its start, even if another node used its id in between.

`resetLayout` raises `cfxgraphlayoutreset`, and any change of settings raises `cfxgraphphysicschange`.

### Migrating flat physics settings

The solver-specific model intentionally replaces the former flat API; no compatibility layer keeps ambiguous settings alive:

| Former setting | Current setting |
| --- | --- |
| `StabilizationIterations` | `Stabilization.Iterations` |
| `LinkDistance` | The active solver's `SpringLength` |
| `Damping` | The active solver's `Damping` |
| `CenterGravity` | The active solver's `CentralGravity` |
| `Repulsion` | `BarnesHut.GravitationalConstant`, `ForceAtlas2.GravitationalConstant`, or `Repulsion.Strength`, depending on the solver |
| `GraphPhysicsSolver.ForceDirected` | `GraphPhysicsSolver.Repulsion` or one of the accelerated named solvers |

`VisNetworkPhysicsOptions` remains the typed migration envelope for vis-network-style input. Its flat values are mapped into the selected ChartForgeX solver profile during conversion.

## Save overview-to-detail images

Interactive HTML is optional. The same hierarchy can be planned once and saved as deterministic, script-free SVG and PNG stages from C#:

```csharp
var files = graph.SaveGraphStageImages("report-assets", "estate", options => {
    // Save1 = overview, then levels 1, 2, 3, and 5/full.
    options.Stages.Depths.AddRange(new[] { 0, 1, 2, 3, 5 });
    options.Formats = GraphSceneStaticImageFormat.Both;
    options.Render.Width = 1600;
    options.Render.Height = 900;
    options.Render.MaximumNodeLabels = 160;
});
```

Files use stable names such as `estate-01-overview.png`, `estate-02-depth-1.png`, and `estate-05-full.png`. A frontier node receives a `+N` badge and `N hidden` secondary label, so a static overview still communicates what was collapsed. The deepest requested level is clamped to the scene depth and the complete view is included by default.

For one image, use `graph.ToGraphSvg(stage)` or `graph.ToGraphPng(stage)`. These paths do not open a browser and do not add scripts. PNG export preserves self-contained PNG, JPEG, or SVG data-URI node images. Static output limits labels deterministically at large scale—frontier summaries, roots, and high-degree nodes win—because rendering 2,000 labels into one non-interactive frame would not be readable. Set `MaximumNodeLabels` explicitly for the target medium. Static output is light by default; set `Theme` to `ThemeMode.Dark` for a dark SVG and PNG, or to `System` so SVG follows the viewer's color preference (PNG has no viewer and renders light).

For a high-degree node, `CreateNeighborhood` bounds the selected objects and relationships before rendering:

```csharp
var view = graph.CreateNeighborhood("gateway", options => {
    options.MaximumNodes = 13; // Includes the gateway on every page.
    options.MaximumEdges = 24;
    options.Hops = 1;
    options.NeighborOffset = 0; // Use 12 for the next page.
});
File.WriteAllText("gateway.svg", graph.ToGraphSvg(view));
File.WriteAllBytes("gateway.png", graph.ToGraphPng(view));
```

`ScopeNodeCount` reports the neighborhood size before paging. `HiddenNodeCount` and `HiddenEdgeCount` count all source objects omitted from the view; `BoundaryEdgeCount` counts relationships with exactly one visible endpoint. Static stage images show these counts below the drawing. Pages retain the root and order other nodes by relationship distance, then ordinal id. Discovery follows relationships in both directions, while output preserves their original arrows. Edge budgets prefer relationships nearest the root. A page can contain disconnected nodes when their intermediate neighbors are on another page.

The planner leaves the source scene unchanged and examines the full source graph. Replan after changing its membership or relationships. Static neighborhoods with no authored coordinates or routes receive a deterministic radial layout; authored geometry is preserved. Interactive Focus uses the same default budgets: 13 visible nodes and 24 relationships. Configure them through `graph.Options.Neighborhood`. The browser respects active filters and collapsed or hierarchical views when choosing eligible objects; hidden objects can still connect the discovery path.

Select a node and choose **Focus**. **Previous neighbors** and **Next neighbors** page through the neighborhood; selecting a visible node drills into its neighborhood. **Back** restores the previous page and viewport, and **Overview** restores the entry viewport and selection. Focus pauses physics, preserves node coordinates and pins, and leaves physics paused until explicitly restarted. Authored dense positions remain dense; focusing does not rearrange them. A filter that removes every neighbor from the current page resets paging to the first eligible page.

Hosts can call `ChartForgeXGraphExplorer.focus(target, nodeId, { hops: 2, maximumNodes: 13, maximumEdges: 24 })`, `focusPage(target, 1)`, `focusBack(target)`, or `focus(target, null)` to return to the overview. Missing or unavailable roots return `false`; invalid numeric budgets throw `RangeError`. State snapshots include the focus budgets, page offset, and bounded navigation history. `cfxgraphfocus` reports visible, omitted, scope, and boundary counts.


## Clustering

`GraphClusterMode` supports:

- `Explicit` for caller-authored clusters;
- `ByGroup` for deterministic group-derived summaries;
- `Adaptive` for deterministic, bounded structural communities;
- `Hybrid` for declared clusters first and structural summaries when needed.

Adaptive cluster ids and membership are stable for the same graph document. Clusters can collapse globally from the toolbar or individually by double-clicking a summary. Their current state is included in JSON export and host events.

`GraphClusterOptions.Rules` adds hub, outlier, connection and host-predicate clusters in any mode:

```csharp
scene.Options.Cluster.Rules.Add(GraphClusterRule.Where("controllers", "Domain controllers", node => node.Kind == "domain-controller"));
scene.Options.Cluster.Rules.Add(GraphClusterRule.Hubs(minimumConnections: 20));
scene.Options.Cluster.Rules.Add(GraphClusterRule.Outliers());
```

Rules run in order after declared clusters and before group and adaptive clusters, and each takes only nodes that no
earlier cluster holds. Predicates run in .NET while the page is built, so membership is part of the document. The same
graph always gives the same ids: the predicate rule's id, `hub-<node id>` (hubs from the most connected down, ties by
id), `outliers-<neighbour id>` (leaf nodes with their single neighbour) and `connection-<node id>`. Rule clusters are
ordinary clusters for rendering, SVG/PNG export, state snapshots and host events; `Collapsed` sets their initial state.

Hosts open and close a cluster with `ChartForgeXGraphExplorer.cluster(target, clusterId, collapsed)`, which returns
`{ id, collapsed }`, or `false` for a missing root or cluster. Leave `collapsed` out to toggle. Node positions stay where
they are. When a cluster closes over selected nodes the cluster takes the selection, and the nodes are selected again
when it opens, unless the cluster was deselected in between.

vis-network documents, including their clustering calls, translate with `VisNetworkMigration`; see
[Migrating from vis-network](vis-network-migration.md).

## Incremental updates

The C# document supports validated atomic patches:

```csharp
var patch = new GraphScenePatch();
patch.RemoveNodeIds.Add("old-api");
patch.UpsertNodes.Add(new GraphSceneNode {
    Id = "queue",
    Label = "Queue",
    ParentId = "platform",
    Status = "warning"
});
patch.UpsertEdges.Add(new GraphSceneEdge {
    Id = "platform-queue",
    SourceNodeId = "platform",
    TargetNodeId = "queue",
    Directed = true
});

var result = graph.ApplyPatch(patch);
```

Invalid references roll the complete patch back. Node removal cleans incident edges and cluster membership by default.

Generated pages expose the same operation through a small host API when `IncrementalUpdates` is enabled:

```javascript
const graph = window.ChartForgeXGraphExplorer;

graph.update("service-estate", {
  upsertNodes: [
    { id: "queue", label: "Queue", parentId: "platform", status: "warning", x: 420, y: 180 }
  ],
  upsertEdges: [
    { id: "platform-queue", sourceNodeId: "platform", targetNodeId: "queue", directed: true }
  ],
  fit: true
});

graph.navigate("service-estate", "platform", 2);
graph.focus("service-estate", "queue");
graph.physics("service-estate", { solver: "ForceAtlas2", damping: 0.42 });
graph.theme("service-estate", "dark");
graph.fit("service-estate");
const snapshot = graph.get("service-estate");
```

`update` is the trusted host-level atomic patch operation. An editable user surface uses the narrower capability-checked operation:

Both C# and browser patches reject node-parent and cluster-parent cycles before changing the document. An omitted or `null` edge style width inherits the renderer default; an explicit width must be a finite positive number. Export and state replay preserve inherited widths.

A successful host `update` that changes nodes, edges, or clusters clears undo and redo history before applying the patch or notifying observers, and emits `cfxgraphhistory` with `action: "host-update"`. This prevents an older user snapshot from removing newer host data, including when an event handler calls `undo`. Rejected updates and viewport-only updates retain history. Use `change` for user edits that should remain undoable.

```javascript
graph.change("service-estate", {
  upsertNodes: [{ id: "queue", label: "Priority queue", x: 460, y: 190 }]
}, "inspector", "Rename queue");

const reviewState = graph.captureState("service-estate", "review-bookmark");
graph.applyState("service-estate", reviewState);
graph.undo("service-estate");
graph.redo("service-estate");
const positions = graph.positions("service-estate");
```

Enable editing with `SuperTopologyDefaults(enableManipulation: true)` or by enabling `Manipulation`, `IncrementalUpdates`, and `History`, then grant only the required `GraphManipulationOptions` capabilities. `change` validates references and permissions before dispatching the cancelable `cfxgraphbeforechange` event. Accepted changes dispatch `cfxgraphchange`; rejected or canceled changes do not enter history. Cluster structure remains a trusted-host `update` concern.

Set `HtmlGraphExplorerOptions.PersistInteractionState = true` to restore positions, viewport, selection, focus, hierarchy, cluster state, and changed physics settings from a scene-scoped browser key. The view is also saved when a layout settles after a change made in the page, such as a drag, an edit, a settings change or a layout reset. What the page does by itself, such as fitting the graph or finishing the first layout, saves nothing, and neither does a host `update` or the layout it starts; those `cfxgraphviewport` events have `automatic: true`. A view saved while the layout is still running doesn't freeze it: the next load repeats the first layout from the start, or finishes a later run from the saved positions. Only the physics settings that differ from the page's are stored, so a page generated with new settings uses them for everything the reader didn't change. If a page can't use the stored settings, it restores the rest of the view and keeps them stored until its own settings change or are reset. Set `InteractionStateStorageKey` when a host needs its own namespace. Persistence is off by default. It never changes the host model or static SVG/PNG output.

`captureState()` includes the physics settings, and `applyState()` refuses a state whose settings are invalid, or that has settings for a scene without `RuntimePhysics`, before it changes anything. `applyState()` stops a running layout when it restores positions for existing nodes. Resuming physics starts from the restored positions.

Captured selection uses `{ role, id }` entries, so a node and edge may share an id without changing each other's selection on replay. Older plain-id entries restore only when the id identifies one graph item; ambiguous entries are skipped. The generated `graph-state-replay-svg.html`, `graph-state-replay-canvas.html`, and `graph-state-replay-webgl.html` examples expose capture and restore controls over the same scene.

The API also exposes `export(target, "svg" | "png" | "json")`. Export remains interceptable through the cancelable `cfxgraphexport` event.

SVG and PNG exports use the same node paint rules as the interactive graph, including authored colors, selection and highlighting. Browser printing materializes the complete visible scene from the committed graph into a separate SVG, with its camera reset and bounds expanded to include nodes, labels, badges and edge captions outside the original viewport. The heading remains with the scene; controls, inspectors and navigation chrome stay out of the printed graph. Printing leaves the live camera, positions and selection intact, and its temporary surface is removed after printing or disposal. The same print policy applies to SVG, Canvas and WebGL backends.

## Interaction and host events

The explorer includes search, status/kind filters, selection, Ctrl/Meta/Shift multi-selection, cross-renderer box selection, keyboard selection, neighborhood focus, live force-aware node dragging, capability-gated collapsed-group dragging, pan, wheel and command-rail zoom, fit, cluster controls, direct hierarchy navigation, semantic zoom, minimap navigation, runtime physics, and labeled SVG/PNG/JSON export choices. Editing, history, position publishing, and browser persistence remain opt in.

Stable events include `cfxgraphready`, `cfxgraphselect`, `cfxgraphselection`, `cfxgraphboxselect`, `cfxgraphfilter`, `cfxgraphfocus`, `cfxgraphnavigate`, `cfxgraphcluster`, `cfxgraphpatch`, `cfxgraphbeforechange`, `cfxgraphchange`, `cfxgraphhistory`, `cfxgraphstate`, `cfxgraphstateapplied`, `cfxgraphpositions`, `cfxgraphdragstart`, `cfxgraphdrag`, `cfxgraphdragend`, `cfxgraphgroupdrag`, `cfxgraphphysicschange`, `cfxgraphlayoutreset`, `cfxgraphthemechange`, `cfxgraphviewport`, `cfxgraphexport`, `cfxgraphstabilized`, `cfxgraphlod`, and `cfxgraphperformance`.

Performance telemetry deliberately separates renderer work from browser cadence. `performance.budgetMisses`, `budgetMissRate`, and `maxRenderMs` measure ChartForgeX render work against the configured frame budget. `cadenceBudgetMisses`, `cadenceBudgetMissRate`, and `maxFrameMs` report delayed animation-frame delivery, which can also include browser scheduling, background throttling, capture tooling, or unrelated page work. `workerTransferBytes` reports position bytes received from the worker; `staleWorkerUpdates` counts batches older than the latest drag or reheat command. Such batches can still update unaffected nodes, but cannot finish a newer simulation or overwrite later node edits. Restarting physics starts a fresh cadence window, so idle time between runs is not counted as a slow frame. Use the first group as the ChartForgeX release gate; use cadence as a diagnostic signal instead of attributing every late browser callback to the renderer.

The same values are available through `ChartForgeXGraph.get(id).performance` and root attributes such as `data-cfx-graph-performance-budget-misses` and `data-cfx-graph-performance-cadence-budget-misses`.

Pointer picking uses the node grid without full-scene or DOM fallbacks on empty cells. Edge picking caches rendered route bounds in a spatial tree, refits it after layout changes, and rebuilds its membership after filtering or graph updates. Exact checks still use the route geometry and picking tolerance. The first edge query after a change pays the index update cost; dense crossings can still produce many candidates. `performance.nodeHitCandidates`, `edgeHitCandidates`, `edgeHitIndexBuilds`, `edgeHitIndexRefits`, and `edgeHitIndexLastMs` expose that work for host diagnostics.

Exactly one rendering surface is exposed to assistive technology. SVG uses a single roving graph-item tab stop; the labeled Canvas or WebGL surface becomes the keyboard target in accelerated modes.

## Scale review fixtures

Generate the normal premium examples:

```powershell
dotnet run --project .\ChartForgeX.Examples\ChartForgeX.Examples.csproj -c Release -- --graph-explorer-only
```

Generate the explicit browser scale fixtures without burdening every normal gallery build:

```powershell
dotnet run --project .\ChartForgeX.Examples\ChartForgeX.Examples.csproj -c Release -- --graph-scale-only
```

The latter writes `graph-scale-1000.html`, `graph-scale-5000.html`, and `graph-scale-10000.html`, each with two edges per node and fixed positions for repeatable startup and interaction review.

Here is what those pages measured in desktop Chrome on my development machine. Your numbers will depend on the browser and hardware:

| Fixture | Live DOM elements | Full load | Fit call | Active renderer |
| --- | ---: | ---: | ---: | --- |
| 1,000 nodes / 2,000 edges | 82 | 0.17 s | — | WebGL2 |
| 5,000 nodes / 10,000 edges | 202 | 0.64 s | 75 ms | WebGL2 |
| 10,000 nodes / 20,000 edges | 352 | 1.26 s | 143 ms | WebGL2 |

The 10k browser run also applied a node-and-edge patch, searched the result to one match, and selected the new item without console errors. The 1k compact page synthesized a complete 1,000-node/2,000-edge SVG export in about 49 ms.

## Generated review pages

- `global-estate-premium-topology.html` demonstrates image nodes, badges, secondary labels, status overlays, nested clusters, and three-level drill navigation.
- `graph-2000-interactive.html` and `graph-2000-stage-01-overview.*` through `graph-2000-stage-05-full.*` demonstrate one 2,001-object document as a WebGL/Barnes-Hut explorer and five script-free report stages.
- `identity-risk-graph-explorer.html` demonstrates a product-shaped relationship graph with images, filters, selection, focus, clusters, live ForceAtlas2 dragging, and the opt-in physics configurator.
- `enterprise-access-graph-benchmark.html` demonstrates accelerated compact-document rendering with 360 nodes and 720 directed edges.
- `vis-network-parity-hierarchy.html` demonstrates the typed vis-style compatibility surface with opt-in editing, undo/redo, position publishing, box selection, and persisted interaction state.

### Layout assessment coverage

Layout overlap diagnostics consider the full active node set using a spatial sweep along the wider coordinate axis. The check caches geometry once and stops after 250,000 candidate comparisons in a dense case. `data-cfx-graph-layout-overlap-coverage` is `complete` or `budget-limited`; a budget-limited overlap count is a lower bound. Incomplete coverage or any remaining estimated overlap produces `needs-review`, even when the graph is centered. Node count and comparison count are exposed alongside the result. Density expansion requires an observed overlap count above its threshold; incomplete low counts are marked as an unresolved density decision and do not move the layout.

`data-cfx-graph-layout-overlap-geometry` identifies `estimated-label-radius` for fewer than 500 nodes or `node-radius` for larger scenes. These are conservative circular layout estimates, not measurements of rendered glyphs, connector crossings, contrast, or overall readability. Check the coverage and geometry fields before using the numeric quality score.
