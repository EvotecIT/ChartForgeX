# Rendering benchmarks

The [performance page](../docs/performance/benchmarks.md) lists every runner's command, reference measurements and the size and scaling guards in the test suite.

Run the benchmark wrappers with PowerShell 7.6 or later. They load the .NET 10 assemblies in the PowerShell process.

The rendering suite measures representative ChartForgeX SVG, direct RGBA, and encoded PNG work through PowerForge's reusable benchmark runner. It covers a three-series, 72-point, 1,200 x 675 report chart and a deterministic 128-node, 230-edge force topology. The RGBA cases isolate rendering from image encoding for composition-heavy hosts such as wallpaper and report generators.

```powershell
.\Benchmarks\Invoke-RenderingBenchmark.ps1
```

Use `-Plan` to inspect the matrix without running it. Results are machine-specific and are written under `Ignore/Benchmarks/Rendering` by default, including raw samples, normalized summaries, run metadata, and Markdown output. The recorded assembly hash ties every result to the measured binary.

This suite is a regression baseline for ChartForgeX rendering. It does not claim a direct speed ranking against ApexCharts, Chart.js, or vis-network: those libraries primarily measure browser startup, layout, paint, and interaction, while this suite measures deterministic .NET artifact generation. Browser performance is reviewed separately through the graph scale fixtures and render-work telemetry described in `docs/graph-explorer.md`.

Run the explicit dense-series reduction suite through the same wrapper:

```powershell
.\Benchmarks\Invoke-RenderingBenchmark.ps1 -Suite Decimation
```

It reduces a deterministic 100,000-point signal to at most 1,200 retained points with both LTTB and min/max algorithms. Validation checks source count, point budget, endpoint preservation, and source-index consumption. The suite measures point reduction only; the rendering suite remains the separate artifact-generation baseline.

The topology suite measures dense layout, completed routes and exports on small linked groups, a wrapped mesh, an overview, a 60-site replication capture from a large directory-monitoring report and mixed authored/planned routes:

```powershell
.\Benchmarks\Invoke-RenderingBenchmark.ps1 -Suite Topology -WarmupCount 2 -IterationCount 9
```

`Prepare` measures detached layout and can defer route planning. `CompletePrepare` includes `Analyze()` to finish and inspect the routes inside the timed operation. `Svg` creates a fresh snapshot and exports it; `PreparedSvg` reuses a fully planned snapshot. The dense planner shares a plan between charts whose planning inputs are equal (a host's light and dark drawings of one chart), so `Prepare`, `CompletePrepare` and `Svg` clear that cache before they run; `RepeatSvg` is `Svg` without clearing it, as a host drawing the same chart again. Each lane checks attached ends, dimensions, node/edge counts, complete diagnostic digests and SVG outside timing.

The charts suite measures the report charts of that large monitoring report: a 60-lane status timeline with about 1,300 periods, an 8-lane overview timeline, a two-series latency line, a calendar heatmap, a 12 × 30 heatmap with a link on every cell, a Cartesian chart and a donut. Each uses host colour variables. The suite compares SVG and PNG, plus compressed responsive HTML when both adapters are present.

```powershell
.\Benchmarks\Invoke-RenderingBenchmark.ps1 -Suite Charts -WarmupCount 2 -IterationCount 9
```

Every lane validates byte-identical SVG and PNG outside timing, and both suites record `ThreadAllocatedBytes`, the managed allocation of the rendering thread inside the measured operation.
Pass `-BaselineAssemblyPath` with a saved `net10.0/ChartForgeX.dll` to compare a change against that binary. Both binaries run in the same process with rotated ordering and identical fixtures; a geometry or SVG difference fails the comparison. Without a saved baseline, both lanes use the current binary as a repeatability check. Keep raw samples, binary hashes, source commits and processor/power settings with qualified comparisons. These machine-specific measurements run separately from ordinary correctness CI.

## Other .NET libraries

`Comparison/` renders the same data with ChartForgeX, ScottPlot, OxyPlot and LiveCharts2 and prints one CSV row per run: size, output KiB, first, median and p95 milliseconds, allocated MiB per render and sample count. Each run is its own process. It measures every library's defaults, so the charts do not look the same, and the native Skia memory of the other libraries is not part of the managed allocation. The project stays outside the solution.

```powershell
$out = 'D:\Scratch\cfx-comparison'   # any scratch directory outside the repository
dotnet build ./Benchmarks/Comparison/LibraryComparison.csproj -c Release -o $out
dotnet $out/LibraryComparison.dll chartforgex report png
dotnet $out/LibraryComparison.dll scottplot scatter-10k png scatter.png
```

Build the solution in Release first, or pass `-p:ChartForgeXAssembly=/path/to/ChartForgeX.dll` to measure another build. Run one row at a time on an idle machine.

## Direct-scene proof

The `Scenes` suite compares the frozen legacy public export path with the prepared-scene path for six models: a seven-category Cartesian combination and donut, three-series grouped and stacked bars over 24 categories with positive, negative and zero values, 500 numeric scatter points, and a 1,000-point line with four explicit breaks. Both lanes use the canonical token JSON, the licensed Carlito regular/bold fixtures, an 800 × 440 logical viewport, explicit identical marker density and raster scale 1. The fixture project references a built product DLL and stays outside the solution and shipped packages.

```powershell
./Benchmarks/Invoke-RenderingBenchmark.ps1 -Suite Scenes -SkipBuild -BaselineAssemblyPath /path/to/frozen/ChartForgeX.dll -BaselineApiProfile Legacy -WarmupCount 2 -IterationCount 9 -OutputRoot /path/to/task-evidence/scenes
```

`Svg`, `Rgba` and `Png` include layout and export in both lanes. Candidate-only `Compile` measures preparation; `PreparedSvg`, `PreparedRgba` and `PreparedPng` reuse a scene prepared outside timing. Compare complete operations with their legacy counterpart. Prepared export timings describe scene reuse and do not represent complete rendering.

Validation checks exact source-data digests across both lanes, every SVG source point and value (including radial aggregation coverage), nonempty drawing commands, SVG title, exact SVG/PNG/RGBA dimensions, decoded PNG/RGBA ink and deterministic SVG/PNG bytes within each unchanged lane. Each lane validates a complete SVG before samples, so raster workloads have the same source-coverage proof. Approved layout changes can alter old/new output bytes; the existing `Charts` suite retains its separate byte-identical preservation gate. `ThreadAllocatedBytes` measures managed allocations on the rendering thread; `OutputBytesOrRegions` reports bytes for exported outputs or semantic-region count for `Compile`.

`-SceneGroup Phase2` is the default and retains those six fixtures and their operation names. `-SceneGroup Phase3` selects eight additional workloads; `-SceneGroup All` includes both groups. The additional groups have separate suite names, so their results cannot silently replace the six-fixture history. All exported formats also check deterministic RGBA pixels; compilation checks deterministic SVG and nonempty semantic regions outside timing.

| Phase 3 fixture | Authored input | Complete SVG source proof |
| --- | --- | --- |
| `matrix` | Eight heatmap rows × twelve columns, including zero values | Every row/column and numeric value in its accessible name; numeric metadata where emitted |
| `calendar` | A fixed 120-day interval, 102 authored days, missing and zero days | Every authored date and value; empty cells remain distinct from authored zero values |
| `progress` | Six labeled rows from zero to a maximum of 100 | Every row index and value, including zero |
| `polar` | Two series of 24 angle/radius pairs | Every series/point index, angle and radius |
| `map` | Six labeled, weighted world locations | Every index, label, longitude, latitude and weight |
| `treemap` | Twelve labeled positive weights | Every tile index, label and weight |
| `sankey` | Eight weighted directed links between six nodes | Every source/target label pair and weight |
| `topology` | Twelve nodes and eleven orthogonal links in a layered tree | Every node ID, label and status; every edge ID, endpoints and label |

```powershell
./Benchmarks/Invoke-RenderingBenchmark.ps1 -Suite Scenes -SceneGroup Phase3 -SkipBuild -BaselineAssemblyPath /path/to/frozen/ChartForgeX.dll -BaselineApiProfile Legacy -WarmupCount 2 -IterationCount 9 -OutputRoot /path/to/task-evidence/scenes-phase3
```

Use `-BaselineApiProfile Legacy` for the frozen integrated baseline `fdb8fe16df11037c1228168c6984ed31316ae04f`. Each lane's fixture is compiled against its measured product DLL. The legacy profile uses the historical Sankey link API and validates numeric endpoint indices, source/target labels and weights. It retains the original authoring labels outside the measured chart and requires rendered endpoint labels to match them. The default `Current` profile uses authored node/link IDs and validates those identities, endpoints, labels and weights; it also supports the current-binary repeatability check when no saved baseline is supplied. The source digests compare common authoring labels and actual directed endpoints and weights, without requiring identities the historical API did not have. Profiles are explicit compile-time choices; malformed or mixed relationship metadata fails validation.

The Phase 3 chart factories set padding 24, raster scale 1 and supersampling 2 explicitly. Both lanes register the same regular/bold Carlito files and apply the same canonical light palette and title/subtitle/axis/legend/data-label sizes of 22/13/11/12/11. Public baseline mode preserves the historical convenience-export comparison; its topology surface and typography mapping can differ from the candidate's explicit frame. Flow and sequence are excluded from this paired group because their frozen public exporters cannot accept the same token/font request. The dedicated topology suite remains the separate dense-routing proof. These small workloads do not establish performance for every option or for large datasets.

For a baseline that already supports the current relationship APIs and prepared scenes, use `-BaselineRendering Direct` with the default `Current` API profile. The wrapper compiles the same direct adapter source separately against each product binary, so constructor changes cannot bind the baseline to the candidate's API. Both lanes receive the same explicit frame, canonical colors, typography, font files and raster settings. Their visual behavior may differ because the product changed; retained source counts, dimensions and within-lane determinism are still validated. The run records both adapter hashes, the API profile and the selected baseline boundary. Direct mode requires a compatible prepared-scene baseline and rejects the legacy profile.

Paired chart, topology and scene comparisons use shared fixture scenarios, format-specific operation names, and `Baseline`/`Candidate` engines. Case variables are identical between paired engines, so PowerForge's rotated ordering alternates which engine runs first in each group. Do not put a lane name in the scenario or case variables: that creates separate groups and defeats paired rotation. Compare summary rows by scenario, operation, host and OS, using the engine field to identify each lane. The topology suite retains its 22 supported pairs and explicitly skips the six mixed-fixture SVG work items.

Direct scene adapters explicitly pin padding to 24 and legend placement to `TopLeft`, with legend visibility enabled for chart fixtures and disabled for topology. Optional constructor defaults are compiled into each adapter; leaving those settings implicit can select different requests when the product API changes. Typography roles and visual geometry inside the product can still differ intentionally.

Qualify a stable candidate by first inspecting `-Plan`, then running a zero-warmup, one-iteration correctness smoke, and finally the two-warmup, nine-iteration rotated comparison with no other heavy work running. Even `-SkipBuild -Plan` builds the fixture adapter and loads both product assemblies; it is not a source-only command. Freeze and hash the product DLLs, adapter DLL, suite/helper files, token JSON and both fonts before the measured run. Keep the baseline source revision and original binary hash with the report. A failed source, drawing, dimensions, decoded-ink or determinism check invalidates the affected case; resolve it before interpreting timings. Compare only paired complete operations against the requested 10% threshold, retaining all raw samples and the environment record.

PowerForge rejects measurements when source provenance changes during a run. Freeze the participating worktree and binaries before qualification. An immutable copy of the same suite/helper and hashed product, fixture, token and font inputs can exercise validation while other development continues, but a zero-warmup, one-sample smoke run establishes no performance result. Record source revisions, input hashes, SDK/runtime, CPU/OS, power policy and quality settings with paired results. Keep raw samples; investigate any requested complete-operation regression above 10% rather than treating the separate history noise allowance as that proof.

## Browser pointer hover

`Invoke-InteractivityBenchmark.ps1` measures pointer hover on 1,000-point and 5,000-point Scatter charts with nearest tooltips. Each timed operation dispatches 16 deterministic `pointermove` events on the plot stage of the unchanged page in a persistent Chromium session owned by HtmlTinkerX. The animation frames those moves request run synchronously inside the batch, so each query covers nearest-observation acquisition, hover state and tooltip commit without waiting for display refresh. PowerForge owns warmups, rotated engine order, timing and result files. Chart preparation, browser startup, an independent geometry oracle and a real mouse hover check run outside timing; every measured query must hover the expected source observation.

After building the Release test dependencies, supply their binary directory and an explicit scratch output directory:

```powershell
./Benchmarks/Invoke-InteractivityBenchmark.ps1 `
    -ProductBinaryRoot ./ChartForgeX.Tests/bin/Release/net10.0 `
    -OutputRoot /path/to/results `
    -WarmupCount 2 -IterationCount 9
```

Use `-Plan` to inspect the matrix without opening browsers. The wrapper builds only its isolated benchmark fixture. `-SkipFixtureBuild` reuses that fixture. A paired comparison also takes `-BaselineBinaryRoot`, pointing to frozen baseline DLLs; both lanes run their own shipped runtime through the same public events. The page is not modified, and the shipped runtime exposes no benchmark API.

Compare `Baseline` and `Candidate` rows for the same scenario in PowerForge's `comparison.md` and `summary.json`. `MedianMs` measures the complete query batch, including the Playwright round trip and serialization. Dividing by the query count gives an amortized hover cost, not a per-event latency percentile. Browser paint after the hover and application event handlers are not included.

Keep both source and adapter hashes, fixture hash, actual browser versions, policy flags, host activity and raw samples with the result. Freeze inputs during measurement; an immutable scratch copy lets ordinary implementation continue elsewhere. The suite is optional and adds no timing threshold to correctness CI.

## Adaptive native section preparation

`Invoke-SectionPreparationBenchmark.ps1` measures one public `PrepareSection` call, including the native scenes and wide/narrow SVG/HTML it creates. The `Shared` matrix compares full-domain and X-window preparation through the canonical Cartesian viewport API. Both binary bundles must expose `ChartCartesianViewport` and the corresponding public preparation overload; a retired X-only baseline is incompatible. Full-domain lanes use the ordinary no-viewport call, and X lanes supply an explicit Cartesian input. `Cartesian` measures current-only Y/XY windows separately. Both use 3-point edge-padding and 1,000-point scatter fixtures with explicit or automatic full domains, an 800 × 440 drawing and a 390 × 440 alternate.

```powershell
./Benchmarks/Invoke-SectionPreparationBenchmark.ps1 -ProductBinaryRoot /path/to/current/net10.0 -BaselineBinaryRoot /path/to/baseline/net10.0 -OutputRoot /path/to/results/shared -Matrix Shared -Plan
./Benchmarks/Invoke-SectionPreparationBenchmark.ps1 -ProductBinaryRoot /path/to/current/net10.0 -BaselineBinaryRoot /path/to/baseline/net10.0 -OutputRoot /path/to/results/shared -Matrix Shared -SkipFixtureBuild
./Benchmarks/Invoke-SectionPreparationBenchmark.ps1 -ProductBinaryRoot /path/to/current/net10.0 -OutputRoot /path/to/results/cartesian -Matrix Cartesian
```

`-Plan` builds the isolated fixtures unless `-SkipFixtureBuild` is supplied; it does not prepare scenes or start a browser. `-Case small-auto-x` selects a focused smoke case. Every lane validates complete source identities/coordinates, native dimensions, requested windows, unchanged authored axes and deterministic HTML outside timing. Current drawings additionally require aligned full X/Y domains and inverse projections. Historical automatic envelopes may differ between widths and are recorded in receipts. First/final HTML and native SVG/PNG receipts are written after measurements; identical outputs share stored artifacts. PNG encoding, file IO, model construction, font setup and validation are outside the measured call.

Use separate output roots for independent launches, retain all rotated samples and losses, and record observed host activity with `-HostNoise` and before/after environment receipts. The default policy is two warmups, nine measurements and no outlier removal. There is no browser or quiet-host requirement. Results describe warm section-generation latency and managed thread allocations for these fixtures; they do not measure browser paint, native connection round trips, cold startup, concurrency or historical Y/XY support.

## Accepted rendering history

`Invoke-RenderingHistory.ps1` uses PowerForge's `Test-BenchmarkHistory` to verify three fixed 500 × 180 rendering cases: twelve composition labels with default and full hinting, and twelve imported SVG labels. The original portable font fixture avoids installed-font discovery. Every case checks dimensions and visible ink in all twelve rows outside timing. The benchmark fixture is excluded from solution and package builds.

Supply the path to a built PSPublishModule manifest containing `Test-BenchmarkHistory`:

```powershell
./Benchmarks/Invoke-RenderingHistory.ps1 -ModulePath /path/to/PSPublishModule.psd1 -RunnerIdentity my-rendering-runner -Mode FunctionalProof
./Benchmarks/Invoke-RenderingHistory.ps1 -ModulePath /path/to/PSPublishModule.psd1 -RunnerIdentity my-rendering-runner -Mode CalibrationProof
./Benchmarks/Invoke-RenderingHistory.ps1 -ModulePath /path/to/PSPublishModule.psd1 -RunnerIdentity my-rendering-runner -Mode AcceptReference
./Benchmarks/Invoke-RenderingHistory.ps1 -ModulePath /path/to/PSPublishModule.psd1 -RunnerIdentity my-rendering-runner -Mode Verify
```

`FunctionalProof` renders and validates all three actual cases without measuring them. It then passes fixed synthetic raw samples through PowerForge's history command: five explicit fixture acceptances, a healthy boundary check and a rejected slowdown. Incomplete iterations and nonpositive durations must fail both verification and acceptance. Verification and rejected acceptance must leave the synthetic history unchanged. The synthetic workload, environment, runner identity and `synthetic-contract/synthetic-history.json` are separate from accepted rendering history. These samples prove the command contract and establish no rendering performance result. Use a fresh output root for each proof; `-HistoryPath` is reserved for live modes.

`CalibrationProof` requires a separate empty history path. It explicitly accepts five live benchmark executions, verifies a sixth, then proves that adding a deliberate 50 ms delay to each operation fails without changing history. This contemporaneous cohort is sensitive to runner noise and is not a longitudinal fleet baseline. `AcceptReference` accepts one run only by explicit request; inspect raw measurements before accepting it. `Verify` is read-only and fails when history is missing, incomparable, incomplete or regressed.

Each live execution retains two warmups and nine rotated samples per lane without removing outliers. A gate requires five accepted executions in the same workload, CPU, OS, SDK/runtime, measurement boundary and process-policy environment. Its allowance is the historical median plus the largest of 10%, 3 ms or three median absolute deviations. These are visible operational noise floors, not a confidence interval or a portable performance promise. PowerForge measures the guarded operation-body invocation after captured-context and native-exit guard setup, and records `GuardedScriptBodyV1` in run metadata. References collected with the earlier wrapper-inclusive timing boundary require fresh qualification; they cannot establish the new boundary's baseline. A changed workload requires a new workload ID; product commit and binary hashes are retained as provenance rather than resetting the history for every code change.

The separate `Rendering history` workflow runs Linux, Windows and macOS. Benchmark-path PRs run `FunctionalProof`; live timing is confined to manual and scheduled execution. Manual execution can accept or verify references or run live calibration proof, and the weekly scheduled run verifies the latest successful explicit `AcceptReference` run on `main`. Five separate accepted runs are needed to bootstrap a runner environment. Updated runner hardware, images or SDKs require new calibration instead of reusing an incompatible threshold. No accepted run means verification fails visibly.

The workflow builds pinned [PowerForge source](https://github.com/EvotecIT/PSPublishModule/commit/77bb1364bd4e21a23200189504c6805f8c13c8dc) at its declared module version, using its exact SDK policy, without installation, signing or publication. PowerForge captures the SDK selected from the benchmark source directory; compiled fixture hashes remain separate provenance. Process priority is controlled only on Windows, where that option is supported. The workflow restores only the small accepted-history artifact from a successful explicit main-branch acceptance; current raw samples, environment and gate reports are retained separately for 90 days. It never automatically accepts a regression or downloads executable benchmark code from a reference artifact.

## Complete rolling-source updates

`Invoke-SustainedUpdateBenchmark.ps1` adds a separate full-path workload: keyed remove/replace/append transactions, actual adaptive native `PrepareSection`, and the public browser `controller.update` commit. PowerForge times the declared batch including each Playwright round-trip and one animation-frame callback after the DOM commit. Input planning, browser/font startup, full source/native/browser verification, actual SVG/PNG downloads and captures remain outside timing. This is ordinary host-pushed delivery; managed request supersession remains a correctness contract, and the acquisition/preparation suites retain their narrower scope.

```powershell
./Benchmarks/Invoke-SustainedUpdateBenchmark.ps1 -ProductBinaryRoot /path/to/frozen/net10.0 -OutputRoot /path/to/task/update-smoke -Case points-32-primary -UpdatesPerOperation 1 -WarmupCount 0 -IterationCount 1
```

The current-only matrix has 32 primary observations, 1,000 observations per series with a secondary-value companion, and a dense 5,000-per-series case. A declared `Shared` matrix compares only the 32/1,000 cases against compatible baseline binaries using the same fixture sources compiled independently and an exact input/policy digest. Missing or incompatible historical APIs produce no surrogate comparison. Default measurements use two warmups, nine samples, rotated ordering and no removed outliers. Keep two independent-launch results and observed host activity together; no performance result, frame-p95, total-memory claim or historical ranking is established merely by adding this runner.
