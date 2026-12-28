# Performance runners and guards

ChartForgeX keeps two kinds of performance evidence. The runners under
`Benchmarks/` measure timings on demand through PowerForge
(`PSPublishModule`) and never gate CI. The test suite holds a few deterministic
guards that fail when a size budget is exceeded or cost stops growing linearly.
The [benchmark guide](../../Benchmarks/README.md) describes each runner's
fixtures, validation and paired-comparison rules.

## Running the runners

Build the solution in Release first. The rendering wrappers read
`ChartForgeX/bin/Release/net10.0`; the browser runners read the test output,
which carries HtmlTinkerX and Playwright. Point `-OutputRoot` at a scratch
directory outside the repository and delete it when you have kept what you need.

```powershell
dotnet build .\ChartForgeX.sln -c Release
$out = 'D:\Scratch\cfx-bench'          # any task-owned scratch directory
$bin = '.\ChartForgeX.Tests\bin\Release\net10.0'

./Benchmarks/Invoke-RenderingBenchmark.ps1 -Suite Rendering  -SkipBuild -OutputRoot "$out\rendering"
./Benchmarks/Invoke-RenderingBenchmark.ps1 -Suite Decimation -SkipBuild -OutputRoot "$out\decimation"
./Benchmarks/Invoke-RenderingBenchmark.ps1 -Suite Charts     -SkipBuild -OutputRoot "$out\charts"
./Benchmarks/Invoke-RenderingBenchmark.ps1 -Suite Scenes -SceneGroup All -SkipBuild -OutputRoot "$out\scenes"
./Benchmarks/Invoke-RenderingBenchmark.ps1 -Suite Topology   -SkipBuild -OutputRoot "$out\topology"
./Benchmarks/Invoke-RenderingBenchmark.ps1 -Suite XZoom      -SkipBuild -OutputRoot "$out\xzoom"
./Benchmarks/Invoke-InteractivityBenchmark.ps1      -ProductBinaryRoot $bin -OutputRoot "$out\interactivity"
./Benchmarks/Invoke-SectionPreparationBenchmark.ps1 -ProductBinaryRoot $bin -OutputRoot "$out\section" -Matrix Cartesian
./Benchmarks/Invoke-SustainedUpdateBenchmark.ps1    -ProductBinaryRoot $bin -OutputRoot "$out\sustained" -Matrix Current `
    -BaselineUnavailableReason 'Current-only run'
./Benchmarks/Invoke-RenderingHistory.ps1 -ModulePath (Get-Module -ListAvailable PSPublishModule | Select-Object -First 1).Path `
    -RunnerIdentity my-machine -Mode FunctionalProof -OutputRoot "$out\history"
```

Add `-WarmupCount 0 -IterationCount 1` for a smoke run that only proves a runner
works, or `-Plan` to list its matrix. PowerForge rejects a run when the source
changes while it measures, so do not edit the worktree during a run. The
Topology, Charts and Scenes suites pair a `Baseline` and a `Candidate` lane;
without `-BaselineAssemblyPath` both use the current binary as a repeatability
check.

The Charts suite also measures `Responsive`, the compressed
`HtmlResponsiveChartRenderer` fragment report hosts embed, when the
responsive adapter is built beside both binaries. For a baseline, pass the
`ChartForgeX.dll` from a baseline `ChartForgeX.Interactivity.Html` build output,
which holds both assemblies.

## Reference measurements

Measured on 9 November 2026 on an AMD Ryzen 9 9950X3D2 with Windows 11, .NET 8
and headless Chromium. Medians from one warmup and three to five measured runs.
They are machine-specific and show orders of magnitude, not guarantees.

| Runner | Result |
| --- | --- |
| Rendering | 72-point report chart: SVG 29 ms, RGBA 75 ms, PNG 87 ms. 128-node force topology: SVG 183 ms, PNG 335 ms |
| Decimation | 100,000 to 1,200 points: LTTB 11.9 ms, min/max 11.8 ms |
| Charts | 60-lane status timeline: SVG 45 ms, PNG 228 ms. Small report charts: SVG 3–6 ms, PNG 15–34 ms |
| Direct PNG export | Measured 27 December 2026 on an Apple M4, .NET 10, 1,200 × 675, against 5.7.3 in alternating runs with other work on the machine, so times are ratios. 72-point report chart: 1.4–1.6 times faster, 22.7 → 2.4 MiB allocated. 10,000-point line: 4.0–4.8 times, 138 → 27 MiB. 100,000-point line: 15–16 times, 1,170 → 103 MiB. 10,000-point scatter: 8.5–9.2 times, 295 → 15 MiB. PNG bytes are identical except for crowded scatters, which lose their marker rings, and for lines of 4,096 or more points that share pixel columns |
| Memory of a PNG export | Measured 28 December 2026 on an Apple M4, .NET 10, 1,200 × 675, alternating with the previous source. Allocated beside the chart itself: 100,000-point line 82–84 → 24 MiB, 100,000-point scatter 94–96 → 16–22 MiB, 10,000-point line 25–28 → 11–12 MiB, 10,000-point scatter 13–14 → 2–14 MiB, 72-point report chart 1.9 → 1.0 MiB. The chart's own points take 16 → 7 MiB at 100,000. Other work ran on the machine, so times come from the quieter of two rounds: 100,000-point line 62 → 41 ms, small charts within 15% either way. A canvas drops its work buffers with the export, and only the pixel buffers are kept, weakly, so 1.2 MiB stays alive after a full collection as before. PNG bytes are identical |
| Dense series to SVG | Measured 27 December 2026 on an Apple M4, .NET 10, 1,200 × 675, alternating with the previous source while other work ran. 100,000-point line: 57.9 → 0.6 MB, 2,150 → 49 ms, 1,207 → 70 MiB allocated. 10,000-point line: 5.9 → 0.3 MB, 245 → 13 ms, 123 → 12 MiB. 10,000-point scatter, whose markers share a path: 7.0 → 0.6 MB, 106 → 9.4 ms, 139 → 17 MiB |
| Charts, responsive fragment | Measured 21 November 2026 on an Apple M5 Max, .NET 8, against the previous release in the same process. 60-lane status timeline: 58.4 → 41.0 ms, 96.7 → 66.4 MiB allocated. Two-series latency line: 6.2 → 3.3 ms, 5.9 → 4.6 MiB. 8-lane timeline: 8.2 → 5.9 ms. Output is byte-identical |
| Responsive drawings without the XML pass | Measured 28 December 2026 on an Apple M4, .NET 10, against the previous source, times from the quieter of two rounds. 60-lane status timeline: 77 → 60 MiB allocated; two-series latency line: 2.4 → 1.5 ms, 4.3 → 3.1 MiB; 8-lane timeline: 3.5 → 2.4 ms, 6.9 → 5.4 MiB; calendar: 0.54 → 0.37 ms, 1.5 → 1.1 MiB; linked heatmap: 9.1 → 7.2 ms, 15.9 → 15.0 MiB. Output is byte-identical |
| Large Gantt charts | Measured 23 December 2026 on an Apple M5 Max, .NET 10, against the previous source in alternating runs with other work on the machine. Mermaid source to SVG: 50 tasks 11 → 2 ms, 121 → 104 KB; 300 tasks 69 → 13 ms, 701 → 605 KB. To PNG: 50 tasks 131 → 35 ms; 300 tasks 678 → 148 ms. 300 typed tasks to PNG: 520 → 196 ms; to SVG 21 → 17 ms, 1,096 → 971 KB. 300 lanes to SVG: 97 → 87 ms. PNG bytes are identical |
| Topology | Small groups: prepare and SVG about 7.5 ms. 40–60 node dense meshes, overviews and replication maps: prepare 2.4–2.7 s; a reused prepared snapshot exports SVG in 6–8 ms |
| Topology, first layout | Measured 27 December 2026 on an Apple M4, .NET 10, against the previous source in alternating runs with other work on the machine, after warm-up on other charts. 40 nodes and 80 links: 3.6 → 0.5 s; 60 nodes and 120 links: 5.4 → 1.0 s; 60 replication sites and 131 links: 2.0 → 0.3 s. SVG and PNG bytes are identical |
| XZoom | Zoom-bank preparation 10.9 ms (median of case medians); prepared window 0.27 ms; prepared SVG 0.62 ms |
| Interactivity | 16 pointer hovers: 170 ms at 1,000 Scatter points, 840 ms at 5,000 |
| Section preparation | 3-point fixtures 9.8–16.3 ms; 1,000-point scatter 29–70 ms |
| Sustained update | 32 points: about 67 ms per update; 1,000 per series with a secondary value: about 5.1 s per update |
| Browser data window | Measured 21 December 2026 on an Apple M5 Max with other work running. Two series of 5,000 periods, five appends per second for 10 minutes: update p95 2.1 ms, no task over 50 ms, 409 DOM nodes, flat heap. Drawing every observation took 67.6 ms. See [sustained-update measurement](../browser-data-renderer.md#sustained-update-measurement) |
| Report charts for every width | A 60-lane status timeline takes 1.5 ms as data against 36.6 ms as three drawings; two 96-sample lines 1.0 against 9.5 ms. See [one form for every width](../browser-data-renderer.md#one-form-for-every-width) |

Interactive line charts bind in time proportional to their points. A raw
100,000-point line in interactive HTML describes every point. `AddAdaptiveLine` keeps
binding and export near 200–400 ms by retaining about two points per pixel.

### Dense interactive lines

The line from `InteractiveBindingScalingBrowserTests` (1200 × 600, no legend)
saved with `ToInteractiveHtmlPage`, opened from disk in headless Chromium at
1400 × 900. *Zoom* pages enable Tooltips, Zoom and Pan; *review* pages add the
default report features (selection, keyboard, crosshair, compare). Ready is
navigation to the bound marker plus the next frame. Hover is the time from a
pointer move to the second painted frame, measured in the page over 40 moves
that alternate between the line and the empty plot, so each one crosses the
line. Zoom is one toolbar zoom-in from the click until the eased window settles.
Before and after pages ran interleaved in one browser; best of three loads.

| Line | Ready before | Ready after | Hover p95 before | Hover p95 after | Zoom before | Zoom after |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1,000, zoom | 132 ms | 132 ms | 42 ms | 33 ms | 344 ms | 333 ms |
| 1,000, review | 199 ms | 198 ms | 46 ms | 33 ms | 359 ms | 333 ms |
| 10,000, zoom | 733 ms | 698 ms | 256 ms | 51 ms | 543 ms | 424 ms |
| 10,000, review | 1,433 ms | 1,254 ms | 280 ms | 51 ms | 637 ms | 513 ms |
| 50,000, zoom | 3,449 ms | 3,232 ms | 37 ms | 49 ms | 1,375 ms | 926 ms |
| 50,000, review | 6,169 ms | 6,200 ms | 59 ms | 69 ms | 1,965 ms | 1,434 ms |

Measured on 11 November 2026 on the machine above; single loads vary by up to a
third, so the pairs compare and the ready times are within noise. Ready
includes parsing the saved page, 10 MB at 10,000 points and 45 MB at 50,000.
Median hover at 10,000 points fell from 158 ms to 37 ms (zoom) and from 193 ms
to 41 ms (review). At 50,000 points the pointer never leaves the series band,
so the series hover and the mode switch never ran there; hover stays within
run-to-run variation, and repeats of the review page measured its
p95 at 54–69 ms before and 61–82 ms after.

Crossing a dense line no longer restyles the whole series. Entering a line,
area or bar series used to hover the series group, whose inherited stroke width
and descendant marker rules restyled every mark, and the stage readout then
moved the hover to the nearest observation in its next frame, restyling them
all again. Unless only exact hits read out, the stage readout now takes that
pointer directly. Switching between series and shared hover used to toggle
cfx-hover-series on every observation; a series hover unit now marks only the
series, its legend items and other summaries, and an observation carries
cfx-hover-series only when the hover unit is the point. The legend's hover tint
now follows its hit area's own `:hover`, so the pointer entering the chart or a
series no longer restyles every observation's hit area.

Zooming used to rewrite the geometry of the hit area and hover marker that the
runtime adds to each observation. An observation drawn by nothing else now
moves by one translation, and both marks keep their drawn size, as markers
already did. Its region stays in its own coordinates, which the translation
carries to the screen. What remains at 50,000 points is restyling the moved
observations (about 0.2 s), laying out and painting the drawing, and the
keyboard and axis refresh.

### Embedded interactive charts

Charts of 800 × 320 with two lines, rendered with
`RenderFragmentWithoutAssets` as a host embeds them: adaptive, browser text,
with the default review features, zoom and pan, and the shared runtime, styles
and fonts on the page once (777 KB, 330 KB gzip). The 24 linked charts also
have a navigator and scrollbar. Each page was opened from disk in headless
Chromium at 1400 × 900. Ready is navigation to the second frame after every
chart is bound; hover is the p95 of 40 moves, to the second frame. Median of
five loads, before and after interleaved.

| Page | HTML before | HTML after | Gzip before | Gzip after | Ready before | Ready after | Hover before | Hover after |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 24 charts, 200 points a line | 17.8 MB | 3.0 MB | 2,391 KB | 838 KB | 871 ms | 803 ms | 35 ms | 33 ms |
| 1 chart, 5,000 points a line | 16.9 MB | 1.6 MB | 1,877 KB | 590 KB | 687 ms | 620 ms | 51 ms | 52 ms |

Measured on 23 December 2026 on an Apple M5 Max with macOS 27.2 and .NET 10,
with other work running (load average 23).

For each of the 24 charts, about 87% of the old markup described the 800 marks of the two
drawings: an element with some twenty attributes (about 530 bytes) and a
prepared region (about 240 bytes) each. Long runs now travel as columns, and
the runtime rebuilds the same elements and regions when it mounts the chart.
The navigator's overview image no longer repeats the drawing's text and fonts;
with a theme font that ChartForgeX embeds, each image used to carry a further
180 KB. `PackedMarksTests` guards the size of one embedded chart.

### Dense series scale

`DenseSeriesScaleBrowserTests` measures raw and decimated line and scatter
report charts at 1,000, 10,000 and 50,000 source points. Each chart is
1200 × 600 with the default report-review features plus zoom and pan, saved
with `ToInteractiveHtmlPage` and opened from disk in headless Chromium at
1400 × 900. *Raw* is `AddLine` or `AddScatter`; *decimated* is
`AddAdaptiveLine` or `AddAdaptiveScatter` for a 1,200-pixel width, which keeps up to
2,400 points with the default trend policy. The signal carries a spike and a
dip that decimation must keep. `DenseSeriesDecimationContractTests` checks
the extrema, the source order and the exact retained points. It checks source
indices and observation IDs in SVG and interactive HTML, and compares
repeated SVG and PNG renders byte for byte.

| Metric | How it is measured |
| --- | --- |
| HTML, gzip | The saved page, and the same bytes gzip-compressed |
| Elements | Elements in the bound document |
| Ready | Navigation to the first frame painted after the runtime marks the chart bound; median of three loads |
| Hover p50, p95 | Pointer event to the second animation-frame callback, over 80 moves that alternate between a retained point and a position 160 px away |
| Zoom | One toolbar zoom-in until the viewport changes and the drawing settles, with reduced motion |
| JS heap | Used JavaScript heap after a forced collection |

The run fails when the decimated 10,000-point line or scatter is not ready
within 1 s or hovers above 50 ms at p95. It is `Category=Performance`, so CI
leaves it out:

```powershell
$env:CFX_DENSE_SERIES_REPORT = '<scratch>/dense-series.md'   # optional: keep the table
$env:CFX_DENSE_SERIES_SIZES = '1000'                         # optional: a quick smoke run
./Build/Test-BrowserQuality.ps1 -Performance -OutputRoot <absolute scratch>
```

Each case must use at least 160 nodes and stay within the chosen renderer's
interactive limit. The benchmark checks the active renderer before waiting for
stabilization.

**Mac Studio, indication only**. This baseline was measured before delegated
binding on 28 November 2026 with an Apple M5 Max, macOS 27.2, .NET 8 and
Playwright's headless Chromium. The one-minute load average was 420 at the
start and 465 at the end.

| Series | Source | Rendered | HTML | Gzip | Elements | Ready | Hover p50 | Hover p95 | Zoom | JS heap |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| line, raw | 1,000 | 1,000 | 2.0 MB | 576 KB | 3,189 | 137 ms | 29 ms | 32 ms | 23 ms | 5.4 MiB |
| line, decimated | 1,000 | 1,000 | 2.0 MB | 576 KB | 3,189 | 121 ms | 28 ms | 33 ms | 24 ms | 5.5 MiB |
| line, raw | 10,000 | 10,000 | 9.5 MB | 1.4 MB | 30,181 | 997 ms | 44 ms | 52 ms | 140 ms | 31.2 MiB |
| line, decimated | 10,000 | 2,400 | 3.1 MB | 727 KB | 7,381 | 238 ms | 28 ms | 32 ms | 45 ms | 9.5 MiB |
| line, raw | 50,000 | 50,000 | 42.9 MB | 5.0 MB | 150,199 | 4,469 ms | 151 ms | 178 ms | 583 ms | 148.4 MiB |
| line, decimated | 50,000 | 2,400 | 3.1 MB | 722 KB | 7,399 | 251 ms | 29 ms | 33 ms | 29 ms | 9.5 MiB |
| scatter, raw | 1,000 | 1,000 | 2.3 MB | 583 KB | 3,206 | 114 ms | 28 ms | 33 ms | 24 ms | 5.7 MiB |
| scatter, decimated | 1,000 | 1,000 | 2.3 MB | 583 KB | 3,206 | 142 ms | 28 ms | 33 ms | 24 ms | 5.6 MiB |
| scatter, raw | 10,000 | 10,000 | 12.3 MB | 1.5 MB | 30,203 | 1,362 ms | 89 ms | 149 ms | 156 ms | 33.5 MiB |
| scatter, decimated | 10,000 | 2,400 | 3.8 MB | 742 KB | 7,403 | 260 ms | 32 ms | 49 ms | 50 ms | 10.0 MiB |
| scatter, raw | 50,000 | 50,000 | 57.0 MB | 5.2 MB | 150,213 | 6,550 ms | 438 ms | 656 ms | 2,046 ms | 158.6 MiB |
| scatter, decimated | 50,000 | 2,400 | 3.8 MB | 735 KB | 7,413 | 296 ms | 32 ms | 50 ms | 71 ms | 10.2 MiB |

Raw cost grows with every retained point. In this baseline, a 10,000-point line
saves about 650 bytes of SVG and 270 bytes of prepared layout per point; the
[packed form](#embedded-interactive-charts) has since replaced both. Here,
binding checked each point's eligibility repeatedly and added a hover marker,
a hit area and listeners to each observation. With the default trend policy,
decimation draws at most 2,400 points for these fixtures.

#### Binding and hover on dense drawings

A drawing with 1,000 or more targets now binds one listener per event type on
its SVG instead of listeners on every target, and runs each target's handlers
in the order the event would have reached them. Dense line observations whose
point group moves as a unit create a marker when first hovered, selected or
highlighted. Markers on individually projected observations, such as stacked
areas, are captured with the rest of the geometry. Smaller drawings bind as
before.

Hover restyled every observation on each crossing for two reasons. A hovered
series group set the inherited hover stroke width, so every mark inside it was
restyled; the width now applies to the hovered marks only, whose own stroke
widths were already set. And the rules that dim observations were keyed on the
hover mode and state, which change on each crossing between a point and empty
plot; they now key on flags written once per task from the settled state, and
the series and legend dimming keys on a class instead of `data-cfx-role`, which
every mark carries.

Leaving the plot clears the hover, and coming back sets it again. Each of those
still restyled every observation of a dense scatter, because the chart kept two
series-fade flags and marked every other observation of the series as related.
The default graphite look paints neither, so it no longer sets them.
`LeavingAndReenteringADenseScatterRestylesOnlyTheObservationsItReads` counts the
restyled elements.

**Mac mini**. Measured on 29 November 2026 on an Apple M4 with macOS 27.0.1, .NET
SDK 10.0.404 and headless Chromium, with the test project on .NET 10. *Before*
is `main` just before delegated binding (#500). *After* is `main` with #511, so
it also has the later changes merged in between, but not the leave and re-entry
change above. Each cell gives both passes, run before, after, after, before. The
one-minute load average was 2.5 to 3.5 on 10 cores, with an unrelated process
using about one core. Hover is measured to the second frame, so about 33 ms is
the floor at 60 Hz.

| 10,000 points | Ready before | Ready after | Hover p95 before | Hover p95 after |
| --- | ---: | ---: | ---: | ---: |
| line, raw | 783, 815 ms | 692, 691 ms | 53, 52 ms | 38, 35 ms |
| line, decimated | 207, 223 ms | 188, 186 ms | 39, 37 ms | 38, 34 ms |
| scatter, raw | 874, 894 ms | 869, 864 ms | 128, 130 ms | 81, 82 ms |
| scatter, decimated | 224, 226 ms | 222, 221 ms | 48, 50 ms | 44, 43 ms |

Raw scatter's median hover fell from 91 ms to 31–32 ms, which left an 81–82 ms
p95. At 50,000 raw points, hover p95 fell from 152–153 ms to 63–67 ms for lines and
from 483–494 ms to 100–107 ms for scatter.

The leave and re-entry change was measured on the same Mac mini the same day, with
the same SDK and setup. *Before* is `main` with #512 and *after* adds this change,
run before, after, after, before. Other builds ran during the middle
passes, and the one-minute load average was 3.5 to 10.8, so the busier passes are
both *after* ones.

| 10,000 points, raw scatter | Ready | Hover p50 | Hover p95 |
| --- | ---: | ---: | ---: |
| before | 946, 852 ms | 32, 34 ms | 88, 82 ms |
| after | 942, 893 ms | 33, 32 ms | 50, 41 ms |

The other 10,000-point charts hovered at 35–41 ms p95 in both runs. Raw scatter at
50,000 points still hovers at 103–123 ms p95 and 10,000 points sits at the 50 ms
limit on a busy host. `AddAdaptiveScatter` decimates a dense scatter and hovers
within the limit at both sizes.

### Graph Explorer worker layout

`GraphLayoutScaleBrowserTests` opens a seeded random tree with about 1.5 edges
per node (every node joins an earlier one, plus half as many extra links) with
the Barnes-Hut solver and stabilization on. The page and its runtime are split
into asset files on one origin, so physics runs in the shipped worker file.
From navigation to `cfxgraphstabilized` it records main-thread long tasks,
animation-frame gaps, layout time, and the script, style and layout time
Chromium reports. It is `Category=Performance`:

```powershell
$env:CFX_GRAPH_LAYOUT_SIZES = 'svg:1000,canvas:2500,webgl:5000'   # default; renderer:nodes pairs
$env:CFX_GRAPH_LAYOUT_REPORT = '<scratch>/graph-layout.md'        # optional: keep the table
$env:CFX_GRAPH_LAYOUT_HEADED = '1'                                # optional: a visible browser
./Build/Test-BrowserQuality.ps1 -Performance -OutputRoot <absolute scratch>
```

Measured on 28 November 2026 on a Mac mini (Apple M4, macOS 27.0) with .NET 8 and
Playwright's headless Chromium, one-minute load average 2 to 5. Main against
this change, interleaved, two rounds; the ranges cover both rounds.

| Renderer | Nodes | Layout | Long tasks | Long-task total | Frame gap max | Style |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| SVG, before, SDK not recorded | 1,000 | 71.9–74.0 s | 252 | 64.3–66.2 s | 700–733 ms | 59.1–60.9 s |
| SVG, after, SDK not recorded | 1,000 | 10.6–11.2 s | 26–27 | 5.8–6.2 s | 550 ms | 5.3–5.7 s |
| Canvas, before, SDK not recorded | 2,500 | 25.5 s | 2 | 0.3 s | 233 ms | 0.0 s |
| Canvas, after, SDK not recorded | 2,500 | 20.6–20.7 s | 2 | 0.3 s | 233 ms | 0.0 s |
| WebGL, before, SDK not recorded | 5,000 | 50.6–50.7 s | 252 | 15.8–15.9 s | 617–717 ms | 0.0 s |
| WebGL, after, SDK not recorded | 5,000 | 45.1–46.0 s | 223–238 | 18.4–18.5 s | 683–967 ms | 0.0 s |

The median frame gap is 16.7 ms in every row. The SVG cost was style
recalculation: each batch moves every node, label group and edge, and Chromium
restyles about 5,500 elements for it. The worker used to wait for the page to
paint each four-tick batch before computing the next, so a 250 ms restyle per
batch set the pace of the whole layout. The worker now runs up to four batches
ahead, the page keeps only the latest batch and paints it at most once per
frame, and a frame that took longer than 50 ms to render is followed by as long
without a paint. A physics frame also rewrites only the nodes that moved and
their edges, and reads theme colours once before it writes, instead of the
whole scene and a forced style flush.

Headless WebGL uses software rendering, which makes each drawn frame a long
task. With a visible browser on a loaded Mac Studio (load average about 250, so
an indication only), WebGL at 5,000 nodes went from 3 long tasks totalling 2.2 s
and a 1.8 s worst frame gap to 2 long tasks totalling 0.6 s and a 466 ms worst
gap, and laid out in 48.3 s instead of 69.0 s.

### Graph Explorer main-thread layout

The same harness measures main-thread physics, as on pages that can't use the
worker, with `CFX_GRAPH_LAYOUT_THREAD=main`. The table then also has a
`Positions` column: a fingerprint of the final layout, so two runs of one seed
show whether they end in the same place.

```powershell
$env:CFX_GRAPH_LAYOUT_THREAD = 'main'
$env:CFX_GRAPH_LAYOUT_SIZES = 'svg:1000,webgl:5000'
./Build/Test-BrowserQuality.ps1 -Performance -OutputRoot <absolute scratch>
```

Measured on 29 November 2026 on a Mac Studio (Apple M5 Max, macOS 27.2) with
.NET SDK 10.0.404 (tests on .NET 8) and Playwright's headless Chromium, one run
each, comparing the original loop and the initial batching implementation. The machine was heavily loaded (one-minute
load average 78 to 98 before, 100 to 149 after), so treat the numbers as an
indication. They were not repeated on the Mac mini because its benchmark
account has no .NET SDK of its own.

| Renderer | Nodes | Layout | Long tasks | Long-task total | Frames | Frame gap median | Style | Positions |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| SVG, before | 1,000 | 409.9 s | 1,002 | 408.6 s | 1,004 | 283.3 ms | 386.2 s | `39a2d3c0` |
| SVG, initial batching | 1,000 | 16.8 s | 30 | 8.7 s | 509 | 16.7 ms | 7.7 s | `39a2d3c0` |
| WebGL, before | 5,000 | 167.3 s | 1,001 | 166.7 s | 1,003 | 100.1 ms | 0.0 s | `92bbec65` |
| WebGL, initial batching | 5,000 | 77.2 s | 82 | 40.9 s | 1,003 | 33.4 ms | 0.0 s | `92bbec65` |
| WebGL, with displayed positions retained | 5,000 | 73.9 s | 105 | 39.3 s | 1,002 | 33.4 ms | 0.0 s | `92bbec65` |

The final WebGL run used the same Studio on macOS 27.2.1. The one-minute load
average was 116 at the start and 147 at the end. The worst frame gap was 3.7 s.
The solver continues between slow paints, while pointer picking follows the
displayed geometry. Both sizes reached the same final positions in the runs
shown.

## Guards in the test suite

| Guard | Test | Fails when |
| --- | --- | --- |
| Runtime size | `InteractiveBundleTests` | A chart, feature, diagram, topology or graph Explorer runtime exceeds its raw or gzip budget (see [interactivity](../interactivity.md#selecting-an-offline-runtime)) |
| Static export scaling | `StaticExportScalingTests` | Four times the points of a raw line chart costs more than eight times the SVG or PNG time, or more than six times the allocation |
| Large Gantt plans | `LargeGanttExportTests` | A Mermaid task allocates more than 40 KB while it is read, or takes more than 2,150 bytes of SVG |
| Interactive binding scaling | `InteractiveBindingScalingBrowserTests` | Four times the points of an interactive line chart takes more than eight times as long to bind in Chromium |
| Dense binding paths | `DenseSeriesDelegatedTargetBrowserTests` | Hover, selection or keyboard navigation differs between a delegated drawing and a directly bound one, or crossing a dense scatter rewrites the dimming flags |
| Dense line locality | `DenseLineInteractionBrowserTests` | Crossing a 2,000-point line hovers the whole series or repaints more than a few observations, or a zoom rewrites the observations' hit areas and hover markers |
| Release budgets | The release-budget smoke test, `GraphiteRenderingBudgetTests`, `TopologyReplicationBudgetTests` | Representative renders exceed generous time or allocation ceilings |

The scaling guards compare two sizes on the same machine and take the best of
three runs, so machine speed cancels out. Linear work gives a ratio near four
and quadratic work near sixteen. They run in the non-parallel
`RenderingBudgetCollection`; the browser guard runs only where browser tests are
enabled (`HFX_TEST_ENABLE_PLAYWRIGHT=1`).
