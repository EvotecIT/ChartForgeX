# ChartForgeX roadmap

This is the active product roadmap, refreshed on 27 December 2026. The [README](README.md) introduces the library, the [architecture](docs/v2/architecture.md) defines ownership, the [chart capability ledger](docs/v2/chart-capabilities.csv) records what each family supports today, and the [Mermaid matrix](docs/mermaid-support-matrix.md) records language limits. Completed work leaves this file; durable facts move to those references.

## Where we stand

The chart catalogue is at parity with AG Charts or ahead of it: 54 native series kinds, plus Gantt, Timeline, Lollipop, Dumbbell, Slope, WordCloud, TileMap, CalendarHeatmap and topology, which AG Charts doesn't have. Every Mermaid 11/12 family parses and renders natively. Rendering is dependency-free and produces the same scene in SVG and native PNG.

What holds us back is depth, not breadth: charts are less configurable than AG Charts, diagrams still look like engineering output, the three Evotec libraries have drifted apart visually, and the website undersells all of it. The five workstreams below close those gaps. Each item states the outcome and when it counts as done.

## Delivery order

1. Chart configurability and standalone interactivity: these decide whether ChartForgeX competes with AG Charts.
2. Diagram appearance and one shared token contract: these decide whether the output looks professional next to HtmlForgeX and CanopyX.
3. Website showcase: it should follow the first two, so it shows the improved product rather than today's.
4. Mermaid fidelity and later extensions, driven by real consumers.

Workstreams can run in parallel where they don't share owners. One coherent PR per outcome. The ledger's `PriorityLane` column still uses the earlier five lanes: 1 quality gates, 2 public contracts, 3 existing-family depth, 4 interaction and accessibility, 5 specialized extensions.

## 1. Chart configurability

AG Charts lets a caller style any datum, format any label and theme every series type. I want the same reach through our typed API.

Per-segment stroke styles for forecasts, theme defaults per series kind, legend control (custom entries, key shape and size, value formatting) and stacked value axes have landed; see [chart styling](docs/chart-styling.md), [legends](docs/legends.md) and [axes](docs/axes.md).

## 2. Standalone browser interactivity

Static HTML from reports and email has to feel interactive without a .NET host. Feature bundles (context menu, data export, hierarchy drill, isolate, motion), re-projected standalone zoom with fresh ticks for every Cartesian family a saved page can redraw faithfully (zoned and culture calendars, symmetric-log axes and horizontal secondary axes included; the remaining declines are documented in docs/interactivity.md), brush zoom, legend rescale, entry and update motion, tooltip templates and renderers, CSV/JSON/clipboard export, custom context-menu items, pinch zoom, double-tap isolate, use case playback with direction-aware arrows and localized interaction labels, and dense topology navigation (a readable opening view, keyboard pan and zoom, and a find bar; see docs/topology.md) have landed.

## 3. Diagram appearance

Charts already look professional; topology-laid-out diagrams don't yet. The defects below were seen on the published atlas renders.

- Done when the atlas renders for every family pass a side-by-side review against Mermaid and the visual baselines are refreshed deliberately.
- [x] **Readable minimum for card rows.** Readable dense layouts keep tile captions, subtitle chips and group headers at the readable floor (`Typography.MinimumReadableTextSize`, capped at `DataLabelSize`), but card subtitle and detail rows still derive from the caption size (`* .85`, `* .8`) and can fall below it. Floor them at the same capped value in `VisualTopologyCompiler.ShapeContent` and grow the card height allocation to match. Done when a readable dense chart of cards has no text below that floor and no card overflows.

## 4. One look across HtmlForgeX, ChartForgeX and CanopyX

HtmlForgeX's `evotec.tokens.json` is the source of truth. `Build/Test-DesignTokenDrift.ps1` compares the embedded chart export with HtmlForgeX's generated one in `Build.ps1` and in the Quality workflow's `Design token drift` job, which reads the private HtmlForgeX repository through the `READ_ALL` organization secret and fails without it outside fork and Dependabot runs.

Token contract v2 has landed: ChartForgeX reads its font stack, typography roles, radius, elevation and interactive chrome from the shared export, and interactive CSS resolves `--hfx-*` roles before its literal fallbacks.

- [x] **Host CSS check in HtmlForgeX.** Interactive CSS now reads `--hfx-*` first and no longer carries Tailwind slate fallbacks. Checked in an HtmlForgeX console page in light and dark: the surface and tooltip follow the page, and Auto charts now write their text in `var(--hfx-font-sans, <own family>)`, so axis text uses the page font too.
- [ ] Coordinate with HtmlForgeX to theme its legacy ApexCharts/Chart.js output from the same tokens. (CanopyX colours already read the merged `--hfx-*` roles; its own `--cx-*` tokens cover only sizes and structure.)

## 5. Website showcase

Gallery cards open their live page (chart grids as an interactive dashboard, topology as a pan-and-zoom page, flow and sequence diagrams with keyboard exploration and message playback), every chart family has its own page with variants, options and chart-first code, and the primary Line page carries the range navigator and chart menu.


## Mermaid

Grammar coverage is broad; the remaining work is fidelity and honest results. The reference is Mermaid.js 12.4.1, with 10.9.8 and 11.17.2 kept as compatibility lanes.

- [ ] **Feature coverage per family.** The conformance corpus grows from representative examples to per-feature fixtures, with malformed-source cases for every family. Done when each matrix row lists its positive and negative fixtures.
- [ ] **Remaining approximations.** Retained-only or approximate features (styles and edge IDs beyond Flowchart/Class/ER/Requirement, safe rich text in the other families, sequence spacing and participant presentation, dense State/ER routing) either render natively or stay listed as limits in the matrix.
- [ ] **Reference comparisons.** Extend the browser comparison against upstream Mermaid from Flowchart to every family, recording intentional differences rather than chasing pixel equality. Each completed contract reaches `MermaidRenderer`, the typed APIs, `ChartForgeX.Markup.Mermaid`, examples and host paths.

## Diagram interchange

- [ ] **Follow up with editable Visio export.** Once the import profile is qualified, project it through the existing [OfficeIMO.ChartForgeX bridge](https://github.com/EvotecIT/OfficeIMO/tree/master/OfficeIMO.ChartForgeX). Verify that Visio reopens the result with editable shapes, groups, and connected edges.

## Visual effects

The [visual effects reference](docs/visual-effects.md) describes the effects available today and what comes next.

- [ ] Measure blur cost at 2560×1440 on net472 and net10, and SVG parity for blur, shadow and blend in browsers, Office, Safari and resvg; settle the design's open decisions and per-render budgets.
- [ ] Ship reusable effect presets through `VisualThemeEffects`, then the remaining backdrop effects (frosted glass, tapered strokes, grain, vignette and the rest of the proposal).
- [ ] Adopt effects in charts, diagrams, canvas and stories, then move PowerBGInfo and ImagePlayground onto them. Done when the HUD-wallpaper example renders in SVG and PNG within budget and existing defaults are unchanged.

## Later, driven by real consumers

Financial indicators (moving averages, Bollinger, MACD, RSI); map label placement, clustering and callouts; org chart collapse/expand; topology ports, self/parallel edges and obstacle-aware labels; font fallback and colour fonts with reference fonts; animated WebP/MP4 behind optional adapters. I'll pick these up when a consumer needs them.

- [ ] **Compact responsive SVG at the source.** `HtmlCompactSvg` still parses and writes every responsive drawing as XML to relink heatmap cells and drop clips that pattern tiles replace, about a fifth of a large report's fragment time. Emit that form from `VisualSceneSvgRenderer` under a responsive SVG option instead. Done when the Charts suite's `Responsive` operation stays byte-identical without the XML pass.

### From the comparison with other chart libraries

- [ ] **Inverted and broken axes.** Transpose supported Cartesian families on purpose and show numeric or time breaks. Done when ticks, inverse mapping, clipping and hover are right in SVG, PNG and the browser.
- [ ] **Repeatable graph physics.** Choose an initial layout seed and save physics settings. Done when the same seed and settings give the same starting layout, with a documented policy for resetting it.
- [ ] **Accelerated dense charts.** Browser-drawn lines, areas and scatters take 250,000 points a series and 1,000,000 in all. Go further only when a real report needs it. Done when supported traces keep picking, selection, keyboard access and export, with SVG as the fallback.
- [ ] **Faster long lines in PNG.** A 100,000-point line takes about 1.4 times as long as ScottPlot, most of it stroking. Decide between narrower stroke bands, which change some edge pixels, and drawing bands on several threads. Done when it matches ScottPlot in `Benchmarks/Comparison`.
- [ ] **Live scatters.** Browser scatters change with `update` and `replaceSeries`. Add `append` with a sliding window when a consumer streams points.
- [ ] **Smaller offline pages.** Let a host that already serves the same fonts opt out of embedding them, load feature scripts per chart, and start the Office export code on demand.
- [ ] **Sonification.** Map a chart's values to sound for readers who prefer listening.

## Quality gates

- **Browser lanes.** The required Windows Chromium lane and the macOS Firefox/WebKit lane run for every candidate; required runs reject skipped prerequisites. Settle readouts and transitions before screenshots, and treat intermittent capture differences as their own bug.
- **Packed consumers.** The 16 packed-candidate programs run at the release gate; extend them when a new recipe or package changes. Public feeds and installed hosts are checked separately after publication.
- **Visual acceptance packets.** A visible change ships only after compact and wide, light and dark SVG/PNG output has been looked at. Numerical baselines catch regressions; they don't prove appearance.
- **Recently landed source contracts** that have not yet passed one integrated native/browser/packed run: StackedArea Gap/Zero alignment, DifferenceArea independent sources and nonlinear axes, Waterfall interchange, multi-ring Pie/Donut callouts, Funnel/Pyramid captions, polar forms and partial sweeps, quadrant axis crossings, Git graph directions, Wardley overlays. Run them through `./Build.ps1 -Configuration Release` and inspect the gallery before calling them done.
- **Local glyph-ink browser runs.** On this Windows workstation, RadialLabelTarget, RadialLabelEligibility, RoundedRadial, WaterfallCheckpoint, StaticExportNativeFont owned delivery, WordCloud loaded glyphs and RangeBar endpoint captions fail on `main` itself, while the hosted Windows Chromium lane passes them. The tests wait for SVG `text` that the locally installed fonts turn into hidden owned-font text under glyph ink. Make them read the caption helper (accessible text plus painted ink bounds) so the result no longer depends on the machine.
- **Accessibility and localization.** Test with a real screen reader on supported platforms, and extend locale/RTL coverage beyond the current Arabic fixtures. Accessible names and keyboard contracts are the foundation, not the proof.
- **Performance.** Keep timing out of correctness tests; measure preparation, update latency, allocation, output size and browser response for small, ordinary and dense charts through the PowerForge benchmark lane.

## Consumer and release qualification

The 3.0.0 authoring migration still has to reach its consumers. Candidate-package results don't prove public delivery.

- [ ] PowerBGInfo: chart, topology and factual-canvas workflows on public packages and in the released module.
- [ ] ImagePlayground: moved authoring types, typed series, grids and story exports through the packaged module.
- [ ] OfficeIMO: paired themes and Mermaid on public packages, including Visio and PowerPoint export.
- [ ] Private HTML bridge: host-versus-authored theme ownership and localization on public dependencies.
- [ ] Downstream package probe: add HtmlForgeX's ChartForgeX bridge back once a release built against `ThemeMode`, `Tone` and `Icon` is public; 3.0.0 still references `VisualThemeMode`.
- [ ] Publish the owner release and affected host releases only with release authority, and read the public packages back before announcing them.
