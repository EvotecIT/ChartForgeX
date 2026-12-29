---
description: "Check which Mermaid diagram types ChartForgeX renders, what syntax each one supports, and where the output differs from Mermaid.js."
---

# Mermaid Support Matrix

Use this page to check whether ChartForgeX can render your Mermaid diagram. Each family lists the syntax ChartForgeX draws, what it keeps without drawing, and what is not supported yet. ChartForgeX renders Mermaid natively, without a browser, so layouts differ from Mermaid.js even when the content matches.

I test against **Mermaid.js 12.4.1** and also check the same examples against Mermaid 10.9.8 and 11.17.2, so older spellings such as `graph`, `stateDiagram-v2` and `xychart-beta` keep working. That covers the tested examples, not every syntax form in those releases. Mermaid 12.2.0's mindmap branch and depth colours are supported; its other new syntax and layout changes are not covered yet.

## What support means

- **Renders:** the source is parsed into a typed model and drawn as SVG, PNG or HTML.
- **Kept but not drawn:** the source is read and stays available on the parsed document, but it doesn't change the picture yet. You get a `CFXM007` warning.
- **Approximation:** the diagram is drawn with a ChartForgeX chart or topology model and some details differ. C4 layouts and three-circle Venn diagrams whose areas can't be matched exactly report `CFXM009` and still render.
- **Recognised only:** the header is known, but nothing is drawn yet.
- **Unknown:** the header isn't recognised and parsing returns an error.

Diagnostics carry stable codes and point at the exact source location. Invalid notation reports `CFXM008`. Unsupported HTML, math, CSS, remote images and scripts are never executed; they stay literal text or are ignored with a warning.

## Families that render

| Family | Header | What renders | Drawn as | Not supported yet |
| --- | --- | --- | --- | --- |
| Flowchart | `flowchart`, `graph`, `flowchart-elk` | Node IDs with internal dots and hyphens, invisible layout links (`~~~`), edges with circle, cross and two-way endpoints, inline and pipe labels, nested subgraphs with their own direction, multiline and **bold**/*italic* captions, classes, direct styles, `linkStyle`, clicks and link lengths. The `@{ shape: ... }` catalog, caller-supplied icons and images, and edge IDs are drawn. Long edges route around the nodes they skip. `flowchart-elk` uses the standard layout and warns. | `TopologyChart` | `<b>`, `<strong>`, `<i>`, `<em>` and `<br/>` draw as text styling; other HTML and math stay literal. Font Awesome tokens such as `fa:fa-car` are dropped with a warning. Some compound ports and very dense nested layouts. Unknown shapes or assets warn; source text never downloads artwork. |
| Sequence | `sequenceDiagram` | Participants and all eight participant kinds, boxes, creation and destruction, every arrow type including Mermaid 12 half-arrows, notes, activations, nested blocks and branches including `par_over`, each frame reaching only the participants it holds, autonumber, links, open participant menus, background rectangles, spacing, wrapping, participant typography and preset appearance. | `SequenceArtifact` | Physical multiline participant configuration. Captions show Markdown and HTML tags as typed, as Mermaid does; `<br/>` breaks the line. A static picture can't open a closed menu, so participant menus appear in it only with `forceMenus: true`. Very dense nested blocks may differ from Mermaid's spacing. |
| Class | `classDiagram` | Classes with generics and members, abstract and static typography, nested namespaces, notes, relationships with multiplicities, lollipop interfaces, links, and `fill`/`stroke`/`color` styles. Comma-separated generics are a ChartForgeX extension and warn. | `TopologyChart` | Callbacks, HTML, math and unsupported CSS. Edge IDs are an error, as in Mermaid. |
| State | `stateDiagram`, `stateDiagram-v2` | States, nested composites with local directions, concurrent regions with dashed separators, attached and floating notes, choices, forks and joins, classes and direct styles. | `TopologyChart` | HTML other than emphasis and line breaks, unsupported note forms and styles. A transition that leaves a composite with its own direction can start on top of another line. |
| Entity relationship | `erDiagram` | Entities with aliases, attribute tables with types, keys and comments on one line or several, identifying relationships, cardinalities, nested groups with their own direction, rich captions, classes and direct styles. | `TopologyChart` | Entity names with spaces must be quoted: Mermaid reads the first word as a separate entity, while ChartForgeX reports an error. Edge IDs are an error, as in Mermaid. Unsupported CSS. A relationship that leaves a group with its own direction can start on top of another line. |
| Requirement | `requirementDiagram` | Requirements of every kind, elements, relationships, rich names and text, risk and verification values, direction, classes, direct styles and literal theme colours. | `TopologyChart` | Code, links, images, HTML, math and unmapped theme variables. Edge IDs are an error, as in Mermaid. |
| Architecture | `architecture-beta` | Groups, services and junctions with optional **bold**/*italic* and multiline captions, captioned edges, endpoint sides, row and column alignment, nested parents, ports and the cloud, database, disk, internet and server icons. | `TopologyChart` | External artwork and quoted icon text. HTML tags other than `<br/>` stay literal, as in Mermaid. Mixed manual and automatic positioning. |
| C4 | `C4Context`, `C4Container`, `C4Component`, `C4Dynamic`, `C4Deployment` | Elements and nested boundaries with their type and technology lines, deployment nodes, dynamic order, style updates, label offsets, shapes, row limits, legend labels, `<br/>` line breaks and source typography, palette and spacing. | `TopologyChart` (approximation) | Mermaid's specialised C4 layout and wrapping. External sprites and unsupported tags. |
| Git graph | `gitGraph` | Branches, commits, merges, tags and cherry-picks, highlighted and reverted commits, main branch name and order, lane and caption visibility, caption rotation and `LR`/`TB`/`BT` directions. Commits, tags and captions stay inside the frame at any width. | `GitGraphBlock` | Appearance settings beyond the six documented Git graph options. Commits without an id are numbered, because Mermaid gives them a random one. |
| Block | `block`, `block-beta` | Items and edges, nested blocks with captions, fixed and automatic columns, spaces and spans, every block shape and arrow, `<b>`, `<i>` and `<br/>` in captions, classes, direct styles and caption styles. | `BlockLayoutBlock` | Mermaid has no edge IDs, `linkStyle` or Markdown captions here. Other HTML, unsupported CSS and obstacle-avoiding connectors. |
| Packet | `packet`, `packet-beta` | Bit fields with explicit and relative ranges, title, `bitsPerRow`, `showBits`, `bitOrder`, `bitWidth`, `rowHeight` and padding. | `PacketLayoutBlock` | Very dense rows can crowd their labels. |
| Venn | `venn`, `venn-beta` | One to three sets with overlaps, text, colours, opacity and outline width. Circle areas follow the values. | `VennDiagramBlock` | Three sets can't always be matched exactly with circles; the result warns when the error exceeds 0.5%. |
| Ishikawa | `ishikawa`, `ishikawa-beta` | The effect and its cause tree, `<br/>` line breaks, padding, sizing and theme colours. Large trees grow the canvas instead of shrinking text. | `FishboneDiagramBlock` | Node classes and styles, CSS and HTML. |
| Wardley | `wardley-beta` | Stages and boundaries, anchors, components, pipelines, links, evolve trends, notes, numbered annotations, label offsets, sourcing and inertia marks. | `WardleyMapBlock` | Raw CSS, assets and custom decorators. |
| Mindmap | `mindmap` | The hierarchy with **bold**/*italic* and multiline captions, every node shape, classes, built-in icons and branch and depth colours. | `TopologyChart` | Code, links, images, HTML, math, external CSS and external icon packs. |
| Tree view | `treeView-beta`, `treeView` | Indented and box-drawing trees, labels, descriptions, directory markers, classes, icons and `showIcons`. | `TreeViewBlock` | External classes, icon packs and file-extension icon maps. |
| Event modeling | `eventmodeling` | Frames and resets, sources, namespaces, JSON and schema facts and data references, laid out in swimlanes. `ToDataTable` gives a table view. | `TopologyChart` | Additional entity, note and given-when-then forms. |
| Kanban | `kanban` | Columns and tasks with **bold**/*italic* and multiline captions, assignee, ticket, priority, label, ticket links, padding and section width. | `TopologyChart` | Arbitrary CSS and external icons. A column can grow wider than requested to fit its cards. |
| Pie | `pie` | Title, `showData`, slices in source order and slice, title, legend and outline [theme colours](#variables-by-family). | `Chart` pie | `pieOuterStrokeColor`, `pieSectionTextColor` and the other pie style variables, and label placement options such as `textPosition`. |
| Journey | `journey` | Sections, tasks, one-to-five scores and actors. | `JourneyDiagramBlock` | Very dense journeys can crowd the fixed frame. |
| Timeline | `timeline` | Sections, periods, multiline events and direction. Date-like labels stay text. | `TimelineDiagramBlock` | Long captions are shortened, with the full text kept in the SVG title. |
| Quadrant | `quadrantChart` | Title, axis labels, quadrant labels, points, point and class styles, dimensions and theme colours. Render options add borders, caption anchors and full axes. | `Chart` scatter with quadrants | Some compact layouts and remaining settings. |
| Gantt | `gantt` | Title, sections, date formats, tasks, tags, `after` and `until` references, milestones, durations, excludes, includes and weekends, shaded excluded days, compact rows (`displayMode: compact`), dependency connectors, critical tasks, axis formats, tick intervals, vertical markers and today marker. | `Chart` Gantt | `click` links and callbacks are kept but not drawn. A complete date in the input format, such as `15/02/2028` or `2028-02-15T12:00`, always removes its day, while Mermaid ignores most dates that aren't written as `YYYY-MM-DD`. A written end date is kept, while Mermaid also moves one that has a time past excluded days. Unsupported CSS. |
| XY chart | `xychart`, `xychart-beta` | Axes, category and numeric ranges, bar and line series, data labels, orientation and source configuration. | `Chart` | Per-axis typography and tick styling; HTML and math. |
| Sankey | `sankey`, `sankey-beta` | CSV links, title, value labels, source, target, gradient and literal link colours, node colours and label styles. | `Chart` Sankey | Some CSV edge cases. |
| Radar | `radar-beta` | Axes, curves, values, scale bounds and ticks, circle and polygon grids, curve tension, dimensions, margins and source colours and sizes. | `Chart` radar | Some remaining source settings. |
| Treemap | `treemap`, `treemap-beta` | Hierarchy, values, classes, value visibility and number formats. | `Chart` treemap | Arbitrary D3 formats and unsupported CSS. |
| Swimlane | `swimlane-beta` | Lanes with **bold**/*italic* headings, nested responsibilities, edge IDs, spacing, padding and fit, lane ordering and line hops at crossings. | `TopologyChart` | Some styles and very dense routes. |
| Use case | `usecase-beta` | Actors, use cases, boundaries, include, extend and generalisation, notes, stereotypes, rich captions, actor styles, tables, and edge IDs with their classes and styles. | `TopologyChart` | Nested system boundaries. |
| Cynefin | `cynefin-beta` | Domains, items, title, transitions, the fold and cliff shapes and confusion region, fonts and text colours. | `TopologyChart` | Mermaid's badge and arrow layout. |
| Agentflow | `agentflow`, `agentflow-beta` | Nodes, nested flows, collapsed containers, sequence, reference and failure edges and the task, tool, input, decision, document and action shapes, rich captions, and edge IDs with their classes and styles. Metadata stays data; nothing in it runs. | `TopologyChart` | Unsupported shapes, layouts and animation. `style` on an edge ID is drawn, where Mermaid ignores it. |
| ZenUML | `zenuml` | Participants, aliases and groups, calls, assignments, async and reply messages, returns, creation, control fragments, references, dividers, comments, stereotypes and colours. | `SequenceArtifact` | Unknown symbol shortcodes. Expressions are drawn, never evaluated. |
| Railroad | `railroad-beta`, `railroad-ebnf-beta`, `railroad-abnf-beta`, `railroad-peg-beta` | Rules for IR, EBNF, ABNF and PEG grammars: references, choices, sequences, optional and repeated paths, predicates, exceptions and character ranges. | `RailroadDiagramBlock` | Documented subsets of each grammar, not complete standards. |

Agentflow instructions, models and connector data never run. ZenUML has its own grammar and draws through the native sequence renderer; no Mermaid JavaScript plugin is shipped.

## Fixtures by family

Each name is a source file in the [conformance corpus](https://github.com/EvotecIT/ChartForgeX/tree/main/tests/mermaid-conformance). Mermaid 12.4.1 accepts every file in the second column and ChartForgeX renders it. Mermaid 12.4.1 rejects every file in the third column and ChartForgeX reports an error with its location. A test compares these lists with the folders, so a fixture can't be added or removed without this page.

| Family | Renders (`fixtures/`) | Rejected (`invalid/`) |
| --- | --- | --- |
| Flowchart | `flowchart-advanced`, `flowchart-apostrophe-labels`, `flowchart-basic`, `flowchart-caption-boundaries`, `flowchart-chained-ampersand`, `flowchart-class-styles`, `flowchart-click-interactions`, `flowchart-closing-endpoints`, `flowchart-comments-entities`, `flowchart-compact`, `flowchart-compound-long-edge`, `flowchart-default-class`, `flowchart-edge-animation`, `flowchart-elk`, `flowchart-endpoints`, `flowchart-icons-html`, `flowchart-inline-endpoints`, `flowchart-link-lengths`, `flowchart-link-style-replacement`, `flowchart-links-text`, `flowchart-metadata-scalars`, `flowchart-minimum-lengths`, `flowchart-mixed-chains`, `flowchart-modern`, `flowchart-multiline-markdown`, `flowchart-native-shape-aliases`, `flowchart-native-shape-catalog-a`, `flowchart-native-shape-catalog-b`, `flowchart-native-shape-catalog-c`, `flowchart-native-shape-catalog-d`, `flowchart-native-surface-paints`, `flowchart-nested-directions`, `flowchart-quoted-shapes`, `flowchart-self-loop-parallel`, `flowchart-semicolons-direction`, `flowchart-shape-text-variants`, `flowchart-style-settings`, `flowchart-subgraph-edges` | `flowchart-empty-class`, `flowchart-forward-link-style`, `flowchart-missing-target`, `flowchart-repeated-class`, `flowchart-unclosed-node`, `flowchart-unclosed-subgraph` |
| Sequence | `sequence-activations`, `sequence-alias-breaks`, `sequence-arrows`, `sequence-autonumber-steps`, `sequence-basic`, `sequence-boxes-colors`, `sequence-control-blocks`, `sequence-create-destroy`, `sequence-fragment-spans`, `sequence-half-arrows`, `sequence-legacy`, `sequence-lifetimes-boxes`, `sequence-links-menus`, `sequence-native-depth`, `sequence-notes`, `sequence-open-menus`, `sequence-participant-kinds`, `sequence-presentation`, `sequence-rect-entities`, `sequence-rich`, `sequence-self-nested`, `sequence-wrap` | `sequence-missing-receiver`, `sequence-orphan-branch`, `sequence-unclosed-loop` |
| Class | `class-annotations-labels`, `class-basic`, `class-cardinality`, `class-generic-return`, `class-links-styles`, `class-lollipop-callbacks`, `class-lollipop-retained`, `class-members-visibility`, `class-namespaces-notes`, `class-native-lollipops`, `class-native-members-namespaces`, `class-native-notes-generics`, `class-native-styles`, `class-notation`, `class-relationships-all`, `class-retained-interactions`, `class-two-way-markers`, `class-two-way` | `class-edge-id`, `class-missing-target`, `class-unclosed-body` |
| State | `state-basic`, `state-basics`, `state-classes-dense`, `state-comments-spaces`, `state-composite-choice-fork`, `state-concurrent-regions`, `state-controls-notes`, `state-dense-order`, `state-descriptions`, `state-direction-br`, `state-floating-note`, `state-native-safe-styles`, `state-nested-deep`, `state-nested-directions`, `state-notes-concurrency`, `state-old-header`, `state-retained-note` | `state-missing-target`, `state-unclosed-composite` |
| Entity relationship | `er-alias-attributes`, `er-attributes-keys`, `er-basic`, `er-cardinalities`, `er-class-styles`, `er-comment-lines`, `er-dense`, `er-dense-shop`, `er-inline-attributes`, `er-lowercase-direction`, `er-names-direction`, `er-native-groups`, `er-native-styles`, `er-no-attributes-only`, `er-notation`, `er-retained-styles`, `er-retained-subgraph`, `er-word-cardinalities` | `er-edge-id`, `er-missing-label-target`, `er-unclosed-attributes`, `er-unclosed-comment` |
| Requirement | `requirement-basic`, `requirement-direction-styles`, `requirement-legacy`, `requirement-rich`, `requirement-simple`, `requirement-types-relations` | `requirement-edge-id`, `requirement-unclosed-body`, `requirement-unknown-relation`, `requirement-unknown-risk` |
| Architecture | `architecture-basic`, `architecture-captioned-edges`, `architecture-edges`, `architecture-group-edges`, `architecture-junctions`, `architecture-nested`, `architecture-simple` | `architecture-missing-side`, `architecture-unclosed-edge-caption`, `architecture-unclosed-title`, `architecture-unknown-parent` |
| C4 | `c4-basic`, `c4-component-dynamic`, `c4-config-typography-native`, `c4-container`, `c4-context-boundaries`, `c4-deployment-nodes`, `c4-layout-config-native`, `c4-line-breaks`, `c4-nested-native`, `c4-style-shapes-native` | `c4-unclosed-boundary`, `c4-unclosed-element`, `c4-unknown-statement` |
| Git graph | `gitgraph-basic`, `gitgraph-branches-merge`, `gitgraph-cherry-pick-parent`, `gitgraph-hidden-labels`, `gitgraph-order-options`, `gitgraph-parallel`, `gitgraph-top-down` | `gitgraph-duplicate-branch`, `gitgraph-empty-merge-destination`, `gitgraph-invalid-merge-parent`, `gitgraph-invalid-order`, `gitgraph-missing-merge-parent`, `gitgraph-same-head-merge`, `gitgraph-unknown-attribute`, `gitgraph-unknown-checkout` |
| Block | `block-basic`, `block-columns-spans`, `block-composite-captions`, `block-edge-kinds`, `block-links-styles`, `block-native-depth`, `block-native-shapes`, `block-rich-captions`, `block-shapes-arrows`, `block-simple-row` | `block-link-style`, `block-missing-target`, `block-unclosed-composite` |
| Packet | `packet-basic`, `packet-bit-counts`, `packet-descending`, `packet-geometry`, `packet-ranges`, `packet-single-bits`, `packet-source-options` | `packet-noncontiguous`, `packet-reversed-range` |
| Venn | `venn-basic`, `venn-proportional-overlap`, `venn-styles`, `venn-three`, `venn-two-set-text` | `venn-missing-set`, `venn-unknown-union` |
| Ishikawa | `ishikawa-basic`, `ishikawa-causes`, `ishikawa-line-breaks`, `ishikawa-native-depth`, `ishikawa-short` | None: Mermaid accepts any text after the header |
| Wardley | `wardley-basic`, `wardley-native-overlays`, `wardley-tea-shop` | `wardley-bad-coordinates`, `wardley-unclosed-coordinates` |
| Mindmap | `mindmap-basic`, `mindmap-branch-uneven`, `mindmap-deep-text`, `mindmap-depth-uneven`, `mindmap-markdown-icons`, `mindmap-shapes`, `mindmap-simple` | `mindmap-two-roots`, `mindmap-unclosed-shape` |
| Tree view | `treeview-basic-tree`, `treeview-basic`, `treeview-icons` | `treeview-unclosed-label` |
| Event modeling | `eventmodeling-basic`, `eventmodeling-frames`, `eventmodeling-gwt` | `eventmodeling-missing-frame`, `eventmodeling-unknown-type` |
| Kanban | `kanban-basic`, `kanban-metadata`, `kanban-rich-captions`, `kanban-simple`, `kanban-source-geometry` | `kanban-unclosed-column`, `kanban-unclosed-metadata` |
| Pie | `pie-basic`, `pie-show-data`, `pie-text-position`, `pie-title-inline` | `pie-missing-value`, `pie-negative-value`, `pie-unquoted-label` |
| Journey | `journey-actors-sections`, `journey-basic`, `journey-no-sections`, `journey-sections-actors` | `journey-missing-score`, `journey-unknown-statement` |
| Timeline | `timeline-basic`, `timeline-multiple-events`, `timeline-period-sections`, `timeline-plain`, `timeline-sections-breaks`, `timeline-top-down` | `timeline-event-in-section`, `timeline-orphan-event` |
| Quadrant | `quadrant-basic`, `quadrant-minimal`, `quadrant-no-points`, `quadrant-points-styles` | `quadrant-axis-without-text`, `quadrant-out-of-range`, `quadrant-unclosed-point` |
| Gantt | `gantt-axis-format`, `gantt-basic`, `gantt-calendar`, `gantt-click-links`, `gantt-clock-precision`, `gantt-compact-exclusions`, `gantt-compact-sections`, `gantt-date-anchor`, `gantt-duration-calendar`, `gantt-duration-units`, `gantt-forward-after`, `gantt-input-dates`, `gantt-milestone-dependencies`, `gantt-offset-fallback`, `gantt-render-calendar`, `gantt-repeated-calendar`, `gantt-status`, `gantt-tasks-tags`, `gantt-tick-interval`, `gantt-timed-exclusions`, `gantt-today-style`, `gantt-unix-seconds`, `gantt-until`, `gantt-vertical-marker`, `gantt-weekday-ticks` | `gantt-empty-metadata`, `gantt-task-without-metadata` |
| XY chart | `xychart-basic`, `xychart-horizontal`, `xychart-line-only`, `xychart-mixed`, `xychart-numeric-negative`, `xychart-stable` | `xychart-text-value`, `xychart-unclosed-series` |
| Sankey | `sankey-basic-flow`, `sankey-basic`, `sankey-csv-quotes`, `sankey-source-options` | `sankey-extra-column`, `sankey-missing-value` |
| Radar | `radar-basic`, `radar-capped-circle`, `radar-capped-polygon`, `radar-circle`, `radar-curve-tension`, `radar-fractional-guides`, `radar-layout`, `radar-minimal`, `radar-multi-curves`, `radar-options`, `radar-polygon`, `radar-theme`, `radar-zero-guides` | `radar-missing-axis-value`, `radar-unclosed-curve` |
| Treemap | `treemap-basic`, `treemap-classes-format`, `treemap-flat`, `treemap-grouped-values`, `treemap-hierarchy`, `treemap-visibility` | `treemap-text-value`, `treemap-unquoted-name` |
| Swimlane | `swimlane-basic`, `swimlane-labels`, `swimlane-process`, `swimlane-rich-lanes` | `swimlane-missing-target`, `swimlane-unclosed-lane` |
| Use case | `usecase-basic`, `usecase-core`, `usecase-named-edges` | `usecase-missing-target`, `usecase-unclosed-boundary` |
| Cynefin | `cynefin-basic`, `cynefin-items`, `cynefin-source-semantics` | `cynefin-unknown-domain`, `cynefin-unquoted-item` |
| Agentflow | `agentflow-family-shapes`, `agentflow-native-surface-paints`, `agentflow-native-workflow`, `agentflow-rich-captions`, `agentflow-style-settings` | `agentflow-missing-target`, `agentflow-unclosed-flow` |
| Railroad | `railroad-abnf-native`, `railroad-ebnf-native`, `railroad-ir-native`, `railroad-peg-native` | `railroad-abnf-missing-expression`, `railroad-ebnf-missing-expression`, `railroad-ebnf-unclosed-group`, `railroad-ir-missing-expression`, `railroad-peg-unclosed-group` |
| Every family | `accessibility-dark`, `accessibility-statements`, `configuration-precedence`, `shared-native-colors`, `theme-variable-font-layers`, `theme-variable-font-size`, `theme-variable-font` | None: configuration problems warn |

ZenUML is a separate Mermaid plugin with its own [corpus](https://github.com/EvotecIT/ChartForgeX/tree/main/tests/mermaid-conformance/external-plugins/zenuml).

## Across every family

| Area | What works | Not supported yet |
| --- | --- | --- |
| Titles | An explicit title wins, then the diagram's `title` statement, then the front-matter title. Subtitles are opt-in. | Some additional title syntax. |
| Versions | Examples are checked against Mermaid 10.9.8, 11.17.2 and 12.4.1, including older Gantt calendars and Mermaid 10's ER directions. | Complete compatibility with every release. |
| Configuration and themes | Front matter and `%%{init}%%` directives, with directives winning. `default` and `dark` select the native light and dark themes; every other Mermaid preset recolours every family. Font stacks, `themeVariables.fontFamily` and `fontSize` apply to charts, topology, sequence and blocks. See [theme mapping](#theme-mapping) for the presets and colour variables. | Broader YAML and more family options. |
| Mermaid 12 appearance | ChartForgeX draws its own layout. It doesn't run ELK or copy Mermaid's default browser look. [`look`, `layout` and `defaultRenderer`](#look-layout-and-defaultrenderer) are accepted where the native render matches them. | ELK and other layout engines, and the `handDrawn` look; both report a warning. |
| Labels and styles | Flowchart, Class, State, ER and Requirement share `fill`, `stroke` and `color` styles and classes, and draw **bold**, *italic*, `<b>`, `<i>` and line breaks. The other families draw what Mermaid 12.4.1 draws for them: Kanban, Mindmap and Architecture captions, Swimlane headings and Use case boundary titles read Markdown everywhere, Swimlane and Agentflow captions read tags and backtick-wrapped Markdown, Use case reads backtick-wrapped Markdown and shows tags as typed, Block reads tags, and C4, Ishikawa, Sequence and Timeline only break lines at `<br/>`. Edge IDs (`A e1@--> B`) work in Flowchart, Swimlane, Use case and Agentflow, the four families where Mermaid has them. Repeated `linkStyle` replaces the earlier one, as in Mermaid. | HTML and Markdown data inside Event modeling frames. Other HTML, math and unsupported CSS stay literal or are ignored with a warning. |
| Layout | Shared topology layout draws markers, groups and routing for the graph families. | Some ports, loops, parallel edges and dense label routing. |
| Safety | Static output contains no script. `MermaidRenderOptions` sets presentation defaults, warning handling, size and depth limits, and cancellation for direct and Markdown-fence rendering. | Cancellation can't stop a layout that is already running. |
| Outputs | Every rendering family produces SVG, PNG, Markdown fences and portable JSON, and works with Native AOT on every supported framework. | |

## Theme mapping

A Mermaid `theme`, its `themeVariables` and its palettes go through one mapping that every family shares, so the same source gives the same colours in SVG and PNG. Preset colours are derived the way Mermaid 12.4.1 derives them. A variable a family doesn't use is reported as `CFXM005` instead of being dropped.

### What wins

From strongest to weakest:

1. Styles on one element: `style`, `classDef`, `linkStyle` and similar.
2. Variables the source names for one mark, such as `pie1`, `git0` or a node's `mainBkg`.
3. `Presentation.Theme`, `ThemeMode` and `FontFamily` set by the host.
4. The source's shared colours (`primaryColor`, `lineColor`, `background` and the rest), its colour arrays and its preset.
5. The native Graphite theme.

A host theme therefore replaces the whole preset and everything derived from it, while colours authored for one mark stay. Ishikawa is the exception: its `mainBkg` fills every box, so the host theme replaces it. Sequence keeps colour arrays the source writes, as participant colours. When a fill from `themeVariables` stays but its text colour doesn't, the text switches to black or white if the host's own text would be hard to read. Requirement relationship labels are the exception and always keep the host's text colour. Per-element `style` and `classDef` colours are drawn as written, so set `color` together with `fill`. A diagram without a theme keeps the native look.

### Presets

| Source | How it maps |
| --- | --- |
| `default`, `dark` | The native Graphite theme in light or dark mode. |
| `base`, `forest`, `neutral`, `neo`, `neo-dark`, `redux`, `redux-dark`, `redux-color`, `redux-dark-color` | The preset's canvas, surfaces, borders, lines and text in every family, plus its palette wherever Mermaid has one: pie slices, git branches, mindmap branches, timeline and Kanban sections, journey, radar, treemap, Venn, XY chart and Gantt task states. |
| Any other name | The native theme, with a warning. |

Packet and Sankey have no preset palette in Mermaid, so a preset changes only their canvas, text and lines. Derived palette colours that would disappear into the canvas are moved just far enough to stay visible; authored colours are used as written.

### Variables by family

`background`, `primaryColor`, `primaryTextColor`, `primaryBorderColor`, `secondaryColor`, `tertiaryColor`, `lineColor` and `textColor` are accepted everywhere. `darkMode` applies to Sequence, Flowchart, Swimlane and Agentflow, and to every family once a preset is named; otherwise it is reported. A family draws only the ones it has marks for. These are the additional names:

| Family | Variables |
| --- | --- |
| Flowchart, Swimlane, Agentflow, ER | `mainBkg`, `nodeBorder`, `nodeTextColor`, `clusterBkg`, `clusterBorder`, `titleColor`, `edgeLabelBackground` |
| Class | The Flowchart names, with `classText` in place of `nodeTextColor` |
| State | `mainBkg`, `nodeBorder`, `stateBkg`, `stateBorder`, `stateLabelColor`, `compositeBackground`, `altBackground`, `transitionColor`, `transitionLabelColor`, `specialStateColor`, `edgeLabelBackground` |
| Use case | `mainBkg`, `nodeBorder`, `clusterBkg`, `clusterBorder`, `titleColor`, `edgeLabelBackground`, and the `actor*` and `usecase*` fills, borders and relationship lines |
| Sequence | Actor, signal, note, activation, label-box and sequence-number colours |
| Requirement | `requirementBackground`, `requirementBorderColor`, `requirementTextColor`, `relationColor`, `relationLabelColor`, `relationLabelBackground` |
| C4 | `personBkg`, `personBorder` |
| Architecture | `archEdgeColor`, `archGroupBorderColor` |
| Event modeling | The `em*` fills and strokes |
| Mindmap | `git0` (root), `nodeBorder`, `cScale1`..`cScale11` |
| Kanban | `nodeBorder`, `cScale2`..`cScale11`. As in Mermaid, the first column uses `cScale2`. |
| Timeline | `nodeBorder`, `cScale0`..`cScale11` |
| Treemap, Radar | `titleColor`, `cScale0`..`cScale11`, and Radar's own `radar.*` settings |
| Journey | `fillType0`..`fillType7` |
| Git graph | `nodeBorder`, `git0`..`git7` |
| Pie | `pie1`..`pie12`, `pieTitleTextColor`, `pieLegendTextColor`, `pieStrokeColor` |
| Venn | `venn1`..`venn3`, `vennTitleTextColor`, `vennSetTextColor` |
| Gantt | `taskBkgColor`, `activeTaskBkgColor`, `doneTaskBkgColor`, `critBkgColor`, `todayLineColor`, `vertLineColor`, `gridColor`, `excludeBkgColor`, `titleColor` |
| Block | `mainBkg`, `nodeBorder`, `nodeTextColor` |
| Packet | `packet.blockStrokeColor`, `packet.labelColor` |
| Tree view | `treeView.labelColor`, `treeView.lineColor`, `treeView.descriptionColor`, `treeView.highlightStroke` |
| Railroad, Ishikawa | `mainBkg` |
| Quadrant, XY chart, Cynefin, Wardley | Their own nested colour settings, listed in the [Mermaid guide](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/mermaid.md) |

The `redux-color` and `redux-dark-color` presets also read two arrays. `borderColorArray` applies to Sequence, Class, ER, Requirement, State, Use case, Git graph, Timeline and Venn; `bkgColorArray` to Sequence, Class, ER, Requirement, Use case and Journey.

### Look, layout and defaultRenderer

| Setting | Accepted | Reported |
| --- | --- | --- |
| `look` | `classic` and `neo`. Sequence draws neo's elevation; the other families share one flat look. | `handDrawn` and unknown looks (`CFXM005`). |
| `layout` | `dagre`, `dagre-d3`, `dagre-wrapper` and `layered`, `swimlane` for Swimlane and `tidy-tree` for Mindmap, which the native layouts already match. | `elk` and every other engine (`CFXM003`). |
| `defaultRenderer` | The same values as `layout`; they have no native difference. | `elk` and other values (`CFXM003`). |

### Not mapped

These warn and keep the native look:

- Gantt task borders and section band colours, and Journey's face and actor colours.
- `fontWeight`, gradients, and shadows other than Sequence's.

## Shared Owners

Native hierarchy options, authored identities, chart orientation and relationship styling use the shared chart model. Series replace complete hierarchy or flow data through `ReplaceHierarchyItems` and `ReplaceFlowData`; the [API conventions](v2/api-conventions.md) document configuration and identity rules.

## Upstream References

Use the [Mermaid syntax catalog](https://mermaid.js.org/intro/) and [versioned documentation source](https://github.com/mermaid-js/mermaid/tree/mermaid%4012.1.0/packages/mermaid/src/docs/syntax) together; the navigation list alone omits some registered families.

- [Mermaid 12.0.0 changes](https://github.com/mermaid-js/mermaid/releases/tag/mermaid%4012.0.0) and [12.1.0 changes](https://github.com/mermaid-js/mermaid/releases/tag/mermaid%4012.1.0): compatibility changes, new families and regressions.
- [Flowchart grammar and shapes](https://mermaid.js.org/syntax/flowchart.html), [sequence](https://mermaid.js.org/syntax/sequenceDiagram.html), [class](https://mermaid.js.org/syntax/classDiagram.html), [state](https://mermaid.js.org/syntax/stateDiagram.html), [ER](https://mermaid.js.org/syntax/entityRelationshipDiagram.html).
- [Gantt](https://mermaid.js.org/syntax/gantt.html), [radar](https://mermaid.js.org/syntax/radar.html), [treemap](https://mermaid.js.org/syntax/treemap.html), [packet](https://mermaid.js.org/syntax/packet.html).
- [Configuration](https://mermaid.js.org/config/configuration.html), [themes](https://mermaid.js.org/config/theming.html), [directives](https://mermaid.js.org/config/directives.html), [math](https://mermaid.js.org/config/math.html).
