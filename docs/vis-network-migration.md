# Migrating from vis-network

`VisNetworkMigration.Translate` turns a vis-network document into a `GraphScene` for Graph Explorer. It reads the same
JSON that vis-network receives (`new vis.Network(container, { nodes, edges }, options)`), which is what HtmlForgeX 2.x
and other vis-network hosts emit, plus the clustering calls the page made.

```csharp
var input = new VisNetworkMigrationInput {
    NodesJson = nodesJson,
    EdgesJson = edgesJson,
    OptionsJson = optionsJson
};
input.Clustering.Add(new VisNetworkClusterCommand { Method = VisNetworkClusterMethod.ClusterByHubsize, HubSize = 3 });
input.Clustering.Add(new VisNetworkClusterCommand {
    Method = VisNetworkClusterMethod.Cluster,
    JoinCondition = "function (node) { return node.group === 'servers'; }",
    Predicate = node => node.Metadata.TryGetValue("vis.group", out var group) && group == "servers",
    ClusterNodePropertiesJson = """{ "id": "servers", "label": "Servers" }"""
});

var result = VisNetworkMigration.Translate("network", "Network", input);
foreach (var diagnostic in result.Unsupported) Console.WriteLine(diagnostic);
var html = result.Scene.ToGraphExplorerHtmlPage();
```

The translator groups diagnostics by option path, outcome and message. Item paths such as
`nodes[].color.highlight` include a use count. The outcome is one of:

| Outcome | Meaning |
| --- | --- |
| `Mapped` | Direct Graph Explorer equivalent. |
| `Approximated` | Closest Graph Explorer behaviour; the message says how it differs. |
| `NotNeeded` | Graph Explorer already behaves this way, or the host page handles it. |
| `Unsupported` | Dropped; the message says why and what to use instead. Unknown options land here too. |

The JSON must be plain JSON. JavaScript functions (`joinCondition`, `processProperties`, `ctxRenderer`, manipulation
callbacks) can't run under a strict content security policy, so a document that contains one throws `FormatException`.
Pass cluster callbacks as text on `VisNetworkClusterCommand` to get them reported, and set `Predicate` to the .NET
equivalent of a join condition.

Node ids that aren't ChartForgeX tokens (letters, digits, `.`, `_`, `-`) are rewritten, and the original is kept in the
node's `vis.id` metadata; the vis group is in `vis.group`.

## Option mapping

vis-network merges `options.nodes` and `options.edges`, then the group, then the item. The translator applies them in
the same order. A node option replaces the whole corresponding group option. Label font fields can inherit individually.

| vis-network | Graph Explorer | Outcome |
| --- | --- | --- |
| `physics` not set | vis-network default: live `BarnesHut` (or `HierarchicalRepulsion` with a hierarchical layout) with stabilization | Mapped |
| `physics: false`, `physics.enabled: false` | `GraphPhysicsSolver.StaticPrepared` | Mapped |
| `physics.solver` | `GraphPhysicsSolver`. Hierarchical layouts always use `HierarchicalRepulsion`. | Mapped, or not needed when hierarchy overrides the solver |
| `physics.<solver>.*` (`gravitationalConstant`, `centralGravity`, `springLength`, `springConstant`, `damping`, `avoidOverlap`, `theta`, `nodeDistance`) | Solver option of the same name; out-of-range values are reported | Mapped |
| `physics.maxVelocity`, `minVelocity`, `timestep`, `adaptiveTimestep` | `GraphPhysicsOptions` | Mapped |
| `physics.stabilization` (`enabled`, `iterations`, `updateInterval`, `fit`) | `GraphPhysicsOptions.Stabilization` | Mapped |
| `physics.stabilization.onlyDynamicEdges`, `physics.wind` | | Unsupported |
| `layout.hierarchical` (`enabled`, `direction`, `levelSeparation`, `nodeSpacing`) | `GraphLayoutMode.Hierarchical` and `GraphLayoutOptions` | Mapped |
| `layout.hierarchical.treeSpacing`, `sortMethod` | `ComponentSpacing`, `InferLevelsFromEdges` | Approximated |
| `layout.hierarchical.blockShifting`, `edgeMinimization`, `parentCentralization` | The layered layout's own passes | Approximated |
| `layout.hierarchical.shakeTowards` | | Unsupported |
| `layout.randomSeed` | `GraphLayoutOptions.Seed`; text and fractions map to a stable whole number. See [layout seeds](#layout-seeds). | Approximated |
| `layout.improvedLayout`, `layout.clusterThreshold` | The prepared layout always runs first | NotNeeded |
| `interaction.dragNodes`, `selectable`, `multiselect` | `DragNodes`, `Selection`, `MultiSelection` and `BoxSelection` features | Mapped |
| `interaction.dragView`, `zoomView` | `Viewport` feature, off only when both are off | Approximated |
| `interaction.hover`, `navigationButtons`, `keyboard` | Always on in the explorer | Approximated |
| `interaction.hideEdgesOnDrag`, `hideEdgesOnZoom`, `hideNodesOnDrag` | Level of detail and the Canvas/WebGL renderers | NotNeeded |
| `interaction.hoverConnectedEdges`, `selectConnectedEdges`, `tooltipDelay`, `zoomSpeed` | | Unsupported |
| `manipulation` (`enabled`, `addNode`, `addEdge`, `editEdge`, `deleteNode`, `deleteEdge`) | `Manipulation`, `IncrementalUpdates` and `History` features with `GraphManipulationOptions` | Mapped |
| `manipulation.editNode` and editing callbacks | | Unsupported |
| `manipulation.initiallyActive` | Edit tools are on the toolbar | NotNeeded |
| `configure` | `vis.configure` scene metadata; set `HtmlGraphExplorerOptions.IncludePhysicsConfigurator` | Approximated |
| `autoResize`, `width`, `height` | The explorer sizes to its container | NotNeeded |
| `clickToUse`, `locale`, `locales` | | Unsupported |
| `groups.<name>` | Node options for members; nodes keep the group as `GroupId` and don't collapse | Mapped |
| nodes `id`, `label`, `title` (text), `group`, `x`, `y`, `level`, `hidden`, `size`, `image`, `shadow` | `GraphSceneNode` | Mapped |
| nodes `shape` | `GraphNodeShape` | Mapped for supported shapes. `hexagon` and other unknown shapes approximate a circle. `custom` is unsupported. |
| nodes `fixed: { x, y }` | Fixing one axis pins both | Approximated |
| nodes `color` (string, `background`, `border`) and `font.color`, `font.background` | `GraphNodeStyle` | Named colours, hex, and plain RGB, HSL and HWB colours map. |
| nodes and edges `color.highlight`, `color.hover`, `chosen`, `borderWidthSelected`, `labelHighlightBold` | Theme state colours | Unsupported |
| nodes `font.size`, `font.face` and other font options | Theme typography | Unsupported |
| nodes `icon.code` | `IconText` | Mapped |
| nodes `value`, `scaling`, `mass`, `opacity`, `physics`, `margin`, `widthConstraint`, `shapeProperties`, `ctxRenderer` | | Unsupported |
| edges `id`, `from`, `to`, `label`, `title` (text), `value`, `length`, `width`, `hidden`, `physics` | `GraphSceneEdge` and `GraphEdgeStyle` | Mapped |
| edges `hoverWidth`, `selectionWidth` | Numeric adjustments added to the base stroke width | Approximated before value-based scaling |
| edges `arrows` (string or `to`/`from`/`middle` objects), `arrows.*.type` (`arrow`, `vee`, `triangle`, `bar`, `circle`, `diamond`) | Arrow flags and `GraphEdgeArrowShape` | Mapped for listed types. Other types approximate a standard arrow. |
| edges `arrows.*.scaleFactor` | One `ArrowScale` per edge | Approximated |
| edges `dashes` (boolean or array) | `Dashed` and `DashPattern` | Mapped |
| edges `color` (string or `color`) | `GraphEdgeStyle.Color` | Mapped |
| edges `color.inherit` | Edges keep their own colour | Not needed for `false`. Other values are unsupported. |
| edges `smooth` (boolean, `dynamic`, `continuous`) | `DynamicCurve`, `ContinuousCurve` or `Line` | Mapped |
| edges `smooth.type` (`cubicBezier`, `curvedCW` and others) | A fixed `Curve` | Approximated |
| edges `smooth.roundness`, `forceDirection`, `shadow`, `scaling`, `endPointOffset`, `arrowStrikethrough` | | Unsupported |

## Layout seeds

vis-network picks a random seed on every load unless `layout.randomSeed` is set, and pages often read `getSeed()` once
and store it to keep a layout they like. Graph Explorer doesn't need that step: without a seed the prepared layout is
already the same on every load, so leave `Seed` unset unless you want another arrangement.

| vis-network | Graph Explorer |
| --- | --- |
| No `layout.randomSeed`: a different layout on each load | The same standard layout on each load |
| `layout.randomSeed: value` | `scene.Options.Layout.Seed`, or `VisNetworkLayoutOptions.RandomSeed` in the typed model |
| `network.getSeed()` | `ChartForgeXGraphExplorer.getSeed(id)`, which is `null` without a seed |
| `layout.improvedLayout: true` (Kamada-Kawai before physics), `layout.clusterThreshold` | Always on: the prepared layout places nodes before physics, at any size |
| `layout.improvedLayout: false` (nodes start on a random circle) | No equivalent |

A migrated seed repeats the same Graph Explorer layout every time, but it isn't the picture vis-network draws for that
seed. To keep that exact picture, pass the coordinates from `network.getPositions()` as node `x` and `y`, and also set
`physics: false` or make those nodes `fixed`; otherwise physics moves them from there. See
[repeatable layouts](graph-explorer.md#repeatable-layouts) for saving physics settings and resetting a layout.

## Clustering calls

vis-network clusters while the page runs. The translator turns each call into a `GraphClusterRule` that runs while the
scene is built, in the same order, so cluster ids, members and exports are fixed in the document. Migrated clusters
start collapsed, as they do in vis-network.

| Call | Rule | Cluster id |
| --- | --- | --- |
| `clusterByHubsize(n)` | `GraphClusterRule.Hubs(n)` | `hub-<node id>` |
| `clusterOutliers()` | `GraphClusterRule.Outliers()` | `outliers-<neighbour id>` |
| `clusterByConnection(id)` | `GraphClusterRule.Connections(id)` | `clusterNodeProperties.id`, otherwise `connection-<node id>` |
| `cluster({ joinCondition })` | `GraphClusterRule.Where` with `Predicate`; skipped without one | `clusterNodeProperties.id`, otherwise `cluster-<call number>` |
| `ClusterByGroup` (a `cluster` call matching one group) | `GraphClusterRule.Where` over `vis.group` | `clusterNodeProperties.id`, otherwise `group-<group>` |
| `openCluster(id)` | The matching single-cluster rule starts expanded. Use the original ID or the allocated ID, including a collision suffix. Its members remain assigned to it and are unavailable to later rules. | |

`clusterNodeProperties.id` sets the ID for single-cluster calls. Hubs and outliers use generated IDs and count distinct
neighbours, so parallel edges count once. `clusterNodeProperties.label` sets the label. Other node properties,
`clusterEdgeProperties` and `processProperties` are reported as unsupported. A `joinCondition` on a hub, outlier or connection call is reported, and
`Predicate` on those calls filters which neighbours join.
