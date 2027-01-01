using System;
using System.Linq;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyScenariosValidateReusableReferences() {
        var chart = new TopologyChart()
            .Id("scenario-validation")
            .Viewport(new TopologyViewport(420, 240, 20))
            .Node("a", "A", 40, 80)
            .Node("b", "B", 220, 80)
            .Edge("a-b", "a", "b")
            .Scenario("route", "Route", scenario => scenario
                .NodeStep("missing-node")
                .EdgeStep("missing-edge"))
            .Scenario("route", "Duplicate", scenario => scenario
                .NodeStep("a"));

        var result = new TopologyChartValidator().Validate(chart);
        Assert(!result.IsValid, "Invalid topology scenarios should report validation errors.");
        Assert(result.Errors.Any(error => error.Code == "duplicate-scenario-id"), "Topology validator should detect duplicate scenario ids.");
        Assert(result.Errors.Any(error => error.Code == "missing-scenario-node"), "Topology validator should detect scenarios referencing missing nodes.");
        Assert(result.Errors.Any(error => error.Code == "missing-scenario-edge"), "Topology validator should detect scenarios referencing missing edges.");
        AssertThrows<TopologyValidationException>(() => chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false }), "Topology rendering should fail before rendering scenarios with missing references.");

        var emptyScenario = new TopologyChart()
            .Node("a", "A", 40, 80)
            .Scenario("empty", "Empty");
        var emptyResult = new TopologyChartValidator().Validate(emptyScenario);
        Assert(emptyResult.Errors.Any(error => error.Code == "scenario-empty"), "Topology validator should reject scenarios without any node or edge steps.");
    }

    private static void TopologyScenarioMetadataIncludesEdgeEndpoints() {
        var chart = new TopologyChart()
            .Id("edge-only-scenario")
            .Viewport(new TopologyViewport(420, 240, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 40, 80)
            .Node("b", "B", 220, 80)
            .Edge("a-b", "a", "b")
            .Scenario("edge-only", "Edge only", scenario => scenario
                .EdgeStep("a-b", "Segment"));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(CountOccurrences(svg, "data-scenario-ids=\"edge-only\"") == 3, "Edge-only scenarios should mark the edge and both endpoint nodes as scenario members.");
        Assert(CountOccurrences(svg, "data-scenario-step-indices=\"edge-only:0\"") == 3, "Endpoint nodes should carry the edge step index for static scenario consumers.");
        Assert(svg.Contains("data-node-id=\"a\"", StringComparison.Ordinal) && svg.Contains("data-node-id=\"b\"", StringComparison.Ordinal), "Scenario endpoint metadata should preserve normal node ids.");
        Assert(svg.Contains("data-edge-id=\"a-b\"", StringComparison.Ordinal), "Scenario edge metadata should preserve normal edge ids.");

        var duplicateEdges = new TopologyChart()
            .Id("duplicate-edge-scenario")
            .Viewport(new TopologyViewport(520, 260, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 40, 80)
            .Node("b", "B", 220, 80)
            .Node("c", "C", 380, 80)
            .Edge("dup", "a", "b")
            .Edge("dup", "b", "c")
            .Scenario("duplicate-edge", "Duplicate edge", scenario => scenario.EdgeStep("dup"));
        var duplicateSvg = duplicateEdges.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(CountOccurrences(duplicateSvg, "data-scenario-ids=\"duplicate-edge\"") == 5, "Duplicate-id edge scenario steps should mark every matching edge and all endpoint nodes.");
        Assert(CountOccurrences(duplicateSvg, "data-scenario-step-indices=\"duplicate-edge:0\"") == 5, "Duplicate-id edge scenario steps should keep node metadata complete for every matching edge instance.");
    }

    private static void TopologyActiveScenarioHighlightsStaticOutput() {
        var chart = new TopologyChart()
            .Id("active-scenario")
            .Viewport(new TopologyViewport(560, 260, 20))
            .Legend((TopologyLegend?)null)
            .Group("main", "Main", 20, 70, 360, 130)
            .Node("a", "A", 60, 110, n => n.GroupId("main"))
            .Node("b", "B", 220, 110, n => n.GroupId("main"))
            .Node("c", "C", 410, 110)
            .Edge("a-b", "a", "b")
            .Edge("b-c", "b", "c")
            .Scenario("route", "Route", scenario => scenario
                .EdgeStep("a-b"));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false, ActiveScenarioId = "route" });
        Assert(svg.Contains("data-cfx-active-scenario=\"route\"", StringComparison.Ordinal), "Static topology SVG should expose the resolved active scenario id.");
        Assert(svg.Contains("data-group-id=\"main\"", StringComparison.Ordinal) && svg.Contains("cfx-topology--highlighted", StringComparison.Ordinal), "Static active scenarios should keep groups that contain route nodes highlighted.");
        Assert(svg.Contains("data-edge-id=\"a-b\"", StringComparison.Ordinal) && svg.Contains("cfx-topology--highlighted", StringComparison.Ordinal), "Static active scenarios should highlight route edges.");
        Assert(svg.Contains("data-edge-id=\"b-c\"", StringComparison.Ordinal) && svg.Contains("cfx-topology--dimmed", StringComparison.Ordinal), "Static active scenarios should not highlight unrelated connected edges.");
        Assert(TopologyEntity(svg, "node", "c").Descendants().Single(mark => (string?)mark.Attribute("data-cfx-role") == "topology-node-surface").RenderedColor("stroke").A == 255, "Default static scenarios should preserve unrelated context rather than dimming it.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false, ActiveScenarioId = "route" }).Length > 64, "Static active scenario highlighting should render as PNG.");

        chart.Scenarios[0].Spotlight();
        var spotlightSvg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false, ActiveScenarioId = "route" });
        Assert(TopologyEntity(spotlightSvg, "node", "c").Descendants().Single(mark => (string?)mark.Attribute("data-cfx-role") == "topology-node-surface").RenderedColor("stroke").A == (byte)Math.Round(255 * .28), "Explicit spotlight scenarios should dim nodes outside the route in static output.");

        var missing = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false, ActiveScenarioId = "missing" });
        Assert(!missing.Contains("data-cfx-active-scenario=\"missing\"", StringComparison.Ordinal), "Unknown active scenario ids should not be emitted as resolved static scenario state.");

        var focusedViewSvg = chart.ToSvg(new TopologyRenderOptions {
            IncludeLegend = false,
            View = new TopologyView { NodeIds = { "a", "b" } }
        });
        Assert(focusedViewSvg.Contains("data-chart-id=\"active-scenario\"", StringComparison.Ordinal), "Focused topology views should render when global scenarios reference nodes or edges outside the current view.");
    }

    private static void TopologyScenarioMotionRendersSvgGifAndApng() {
        var chart = new TopologyChart()
            .Id("motion-scenario")
            .Viewport(new TopologyViewport(420, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 40, 80)
            .Node("b", "B", 220, 80)
            .Edge("a-b", "a", "b", "flow", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy))
            .Scenario("route", "Route", scenario => scenario
                .Color("#2563EB")
                .NodeStep("a")
                .EdgeStep("a-b")
                .NodeStep("b"));

        var options = new TopologyRenderOptions { IncludeLegend = false };
        var motion = new TopologyMotionOptions {
                ScenarioId = "route",
                DurationSeconds = 1,
                FramesPerSecond = 4,
                MarkerRadius = 4,
                Progress = 0.375
            };
        var presentation = chart.Motion(motion, options);
        var svg = presentation.ToSvg();
        Assert(svg.Contains("data-cfx-role=\"topology-motion\"", StringComparison.Ordinal), "Topology SVG motion should emit a script-free motion layer.");
        Assert(svg.Contains("<animate", StringComparison.Ordinal) && svg.Contains("attributeName=\"stroke-dashoffset\"", StringComparison.Ordinal), "Topology SVG motion should use native SVG animation elements.");
        Assert(svg.Contains("data-cfx-role=\"topology-motion-tour-path\"", StringComparison.Ordinal), "Topology SVG motion should build one reusable tour path across the animated route.");
        var motionDocument = System.Xml.Linq.XDocument.Parse(svg);
        var tour = motionDocument.Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-motion-tour-path");
        var marker = motionDocument.Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-motion-marker");
        var reference = marker.Descendants().Single(element => element.Name.LocalName == "mpath");
        Assert((string?)reference.Attribute("href") == "#" + (string?)tour.Attribute("id") &&
            (string?)reference.Attribute(System.Xml.Linq.XName.Get("href", "http://www.w3.org/1999/xlink")) == "#" + (string?)tour.Attribute("id"), "Topology SVG motion should render one marker that follows the scoped generated tour path.");
        Assert((string?)marker.Attribute("fill") == "#2563EB", "Topology SVG motion markers should retain the selected scenario color.");
        var pulsedNodeIds = motionDocument.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "topology-motion-node")
            .Select(element => (string?)element.Attribute("data-node-id")).ToArray();
        Assert(pulsedNodeIds.SequenceEqual(new[] { "a", "b" }), "Topology scenario motion should pulse the authored route endpoint node steps.");
        Assert(svg.IndexOf("data-cfx-role=\"topology-motion-route\"", StringComparison.Ordinal) < svg.IndexOf("data-cfx-role=\"topology-node\"", StringComparison.Ordinal), "Topology SVG route pulses should render under node surfaces.");
        Assert(svg.IndexOf("data-cfx-role=\"topology-motion-marker\"", StringComparison.Ordinal) > svg.IndexOf("data-cfx-role=\"topology-node\"", StringComparison.Ordinal), "Topology SVG moving markers should render above node surfaces to match PNG frame visibility.");
        var nonLoopSvg = chart.Motion(new TopologyMotionOptions {
                ScenarioId = "route",
                DurationSeconds = 1,
                FramesPerSecond = 4,
                Loop = false
            }, new TopologyRenderOptions { IncludeLegend = false }).ToSvg();
        Assert(nonLoopSvg.Contains("repeatCount=\"1\"", StringComparison.Ordinal) && CountOccurrences(nonLoopSvg, "fill=\"freeze\"") >= 3, "Non-looping SVG motion should freeze animated route, marker, and node effects at their final frame.");
        var gif = chart.Motion(motion, options).ToGif();
        Assert(gif.Length > 128, "Topology motion GIF should render encoded frames.");
        Assert(Math.Abs(motion.Progress - 0.375) < 0.0001, "Topology GIF export should not leak sampled frame progress back into caller-owned motion options.");
        var animatedPresetOptions = new TopologyRenderOptions { IncludeLegend = false }
            .ApplyPreset(TopologyViewPreset.Dependency)
            .ApplyLayoutPreset(TopologyLayoutPreset.Dense);
        var presetMotion = new TopologyMotionOptions { ScenarioId = "route", DurationSeconds = 1, FramesPerSecond = 1 };
        animatedPresetOptions.NodeDisplayMode = TopologyNodeDisplayMode.Card;
        animatedPresetOptions.LayeredRankSpacing = 77;
        chart.Motion(presetMotion, animatedPresetOptions).ToGif();
        Assert(animatedPresetOptions.NodeDisplayMode == TopologyNodeDisplayMode.Card && animatedPresetOptions.LayeredRankSpacing == 77, "Animated topology exports should preserve caller overrides made after applying reusable presets.");
        var deferredAnimatedOptions = new TopologyRenderOptions {
            IncludeLegend = false,
            Preset = TopologyViewPreset.Offenders,
            LayoutPreset = TopologyLayoutPreset.Dense
        };
        deferredAnimatedOptions.HighlightStatuses.Add(TopologyHealthStatus.Healthy);
        chart.Motion(presetMotion, deferredAnimatedOptions).ToApng();
        Assert(deferredAnimatedOptions.HighlightStatuses.Count == 1 && deferredAnimatedOptions.HighlightStatuses[0] == TopologyHealthStatus.Healthy, "Animated topology exports should apply deferred presets to an effective clone without mutating caller collections.");
        Assert(gif[0] == (byte)'G' && gif[1] == (byte)'I' && gif[2] == (byte)'F', "Topology motion GIF should use the GIF header.");
        Assert(System.Text.Encoding.ASCII.GetString(gif).Contains("NETSCAPE2.0", StringComparison.Ordinal), "Looping topology GIFs should include the Netscape loop extension.");
        var staleActiveScenarioOptions = new TopologyRenderOptions {
            IncludeLegend = false,
            ActiveScenarioId = "missing"
        };
        Assert(chart.Motion(null, staleActiveScenarioOptions).ToGif().Length > 128, "Default GIF motion should fall back to the first routable scenario when the active scenario id is stale.");
        Assert(chart.Motion(null, staleActiveScenarioOptions).ToApng().Length > 128, "Default APNG motion should fall back to the first routable scenario when the active scenario id is stale.");
        AssertThrows<ArgumentException>(() => chart.Motion(new TopologyMotionOptions {
                ScenarioId = "missing", DurationSeconds = 1, FramesPerSecond = 4
            }, new TopologyRenderOptions { IncludeLegend = false }).ToGif(), "Explicit topology motion scenario ids should fail clearly when they do not match a scenario.");
        var fallbackRouteChart = new TopologyChart()
            .Id("motion-routable-fallback")
            .Viewport(new TopologyViewport(420, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 40, 80)
            .Node("b", "B", 220, 80)
            .Edge("a-b", "a", "b", "flow", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy))
            .Scenario("info", "Info", scenario => scenario.NodeStep("a"))
            .Scenario("route", "Route", scenario => scenario.EdgeStep("a-b"));
        Assert(fallbackRouteChart.Motion(null, new TopologyRenderOptions { IncludeLegend = false }).ToGif().Length > 128, "Default GIF motion should fall back to the first routable scenario when earlier scenarios have no edge route.");
        Assert(fallbackRouteChart.Motion(null, new TopologyRenderOptions { IncludeLegend = false, ActiveScenarioId = "missing" }).ToApng().Length > 128, "Default APNG motion should fall back to the first routable scenario when the active scenario id is stale and earlier scenarios have no edge route.");
        Assert(Math.Abs(TopologyMotionExtensions.RasterFrameProgress(new TopologyMotionOptions { Loop = false }, 0, 1) - 1) < 0.0001, "Single-frame non-loop raster motion should sample the completed route state.");
        Assert(Math.Abs(TopologyMotionExtensions.RasterFrameProgress(new TopologyMotionOptions { Loop = true }, 0, 1)) < 0.0001, "Single-frame looping raster motion should still sample the route start state.");
        using var gifStream = new System.IO.MemoryStream();
        chart.Motion(motion, options).Save(gifStream, OutputFormat.Gif);
        Assert(gifStream.ToArray().SequenceEqual(gif), "Topology motion GIF stream export should match byte-array export.");
        var gifPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "chartforgex-motion-" + Guid.NewGuid().ToString("N") + ".gif");
        try {
            chart.Motion(motion, options).Save(gifPath, OutputFormat.Gif);
            Assert(System.IO.File.ReadAllBytes(gifPath).SequenceEqual(gif), "Topology motion GIF file export should match byte-array export.");
        } finally {
            if (System.IO.File.Exists(gifPath)) System.IO.File.Delete(gifPath);
        }

        AssertThrows<ArgumentNullException>(() => chart.Motion(motion, options).Save((Stream)null!, OutputFormat.Gif), "Topology motion GIF stream export should reject null streams.");
        var apng = chart.Motion(motion, options).ToApng();
        Assert(apng.Length > 128, "Topology motion APNG should render encoded frames.");
        Assert(apng[0] == 137 && apng[1] == 80 && apng[2] == 78 && apng[3] == 71, "Topology motion APNG should use the PNG signature.");
        var apngAscii = System.Text.Encoding.ASCII.GetString(apng);
        Assert(apngAscii.Contains("acTL", StringComparison.Ordinal) && apngAscii.Contains("fcTL", StringComparison.Ordinal) && apngAscii.Contains("fdAT", StringComparison.Ordinal), "Topology motion APNG should include animation control and frame data chunks.");
        using var apngStream = new System.IO.MemoryStream();
        chart.Motion(motion, options).Save(apngStream, OutputFormat.Apng);
        Assert(apngStream.ToArray().SequenceEqual(apng), "Topology motion APNG stream export should match byte-array export.");
        var apngPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "chartforgex-motion-" + Guid.NewGuid().ToString("N") + ".apng");
        try {
            chart.Motion(motion, options).Save(apngPath, OutputFormat.Apng);
            Assert(System.IO.File.ReadAllBytes(apngPath).SequenceEqual(apng), "Topology motion APNG file export should match byte-array export.");
        } finally {
            if (System.IO.File.Exists(apngPath)) System.IO.File.Delete(apngPath);
        }

        AssertThrows<ArgumentNullException>(() => chart.Motion(motion, options).Save((Stream)null!, OutputFormat.Apng), "Topology motion APNG stream export should reject null streams.");

        var explicitEdgeOptions = new TopologyRenderOptions { IncludeLegend = false };
        var explicitEdgeMotion = TopologyMotionOptions.RoutePulseForEdges("a-b");
        var explicitEdgeSvg = chart.Motion(explicitEdgeMotion, explicitEdgeOptions).ToSvg();
        Assert(explicitEdgeSvg.Contains("data-cfx-motion-source=\"explicit-edges\"", StringComparison.Ordinal), "Topology motion should animate explicit edge ids without requiring a scenario.");
        Assert(explicitEdgeSvg.Contains("data-cfx-role=\"topology-motion-node\"", StringComparison.Ordinal), "Explicit edge motion should expose endpoint node pulses through the same reusable motion layer.");
        var explicitMotion = System.Xml.Linq.XDocument.Parse(explicitEdgeSvg);
        var healthColor = chart.Theme.Resolve(chart.ThemeMode).Status.Pass.Fill;
        Assert(explicitMotion.Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-motion-route").RenderedColor("stroke").Equals(healthColor), "Explicit edge motion routes should use the selected theme's health status color independently of scenario colors.");
        Assert(explicitMotion.Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-motion-marker").RenderedColor("fill").Equals(healthColor), "Explicit edge motion markers should use the selected theme's health status color independently of scenario colors.");

        var noScenarioChart = new TopologyChart()
            .Id("motion-explicit-edge")
            .Viewport(new TopologyViewport(420, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 40, 80)
            .Node("b", "B", 220, 80)
            .Edge("a-b", "a", "b", "flow", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy));
        var noScenarioSvg = noScenarioChart.Motion(explicitEdgeMotion, explicitEdgeOptions).ToSvg();
        Assert(noScenarioSvg.Contains("data-cfx-motion-source=\"explicit-edges\"", StringComparison.Ordinal), "Explicit edge motion should render even when the topology has no scenarios.");
        Assert(noScenarioChart.Motion(explicitEdgeMotion, explicitEdgeOptions).ToGif().Length > 128, "Explicit edge motion should export GIF frames even when the topology has no scenarios.");
        Assert(noScenarioChart.Motion(explicitEdgeMotion, explicitEdgeOptions).ToApng().Length > 128, "Explicit edge motion should export APNG frames even when the topology has no scenarios.");
        Assert(noScenarioChart.Motion(new TopologyMotionOptions {
            EdgeIds = { "a-b" },
            DurationSeconds = 1,
            FramesPerSecond = 120,
            MaximumRasterFrames = 100
        }, new TopologyRenderOptions { IncludeLegend = false }).ToGif().Length > 128, "Animated raster export should cap frame sampling to the encoded centisecond delay so high frame rates do not stretch duration or exceed the matching frame limit.");
        AssertThrows<InvalidOperationException>(() => noScenarioChart.Motion(null, new TopologyRenderOptions { IncludeLegend = false }).ToGif(), "Topology GIF export should fail clearly when no scenario or explicit edge route can be animated.");
        AssertThrows<InvalidOperationException>(() => noScenarioChart.Motion(null, new TopologyRenderOptions { IncludeLegend = false }).ToApng(), "Topology APNG export should fail clearly when no scenario or explicit edge route can be animated.");

        var curvedChart = new TopologyChart()
            .Id("motion-curved")
            .Viewport(new TopologyViewport(420, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 40, 130)
            .Node("b", "B", 270, 130)
            .Edge("curve", "a", "b", n => n.Routing(TopologyEdgeRouting.Curved));
        var curvedSvg = curvedChart.Motion(TopologyMotionOptions.RoutePulseForEdges("curve"), new TopologyRenderOptions { IncludeLegend = false }).ToSvg();
        var curvedXml = System.Xml.Linq.XDocument.Parse(curvedSvg);
        var curvedTour = curvedXml.Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-motion-tour-path");
        var curvePoints = ChartForgeX.Core.ChartMapPathParser.ParseSubpaths((string)curvedTour.Attribute("d")!, 1).Single().Points;
        var nativeCurve = curvedChart.Prepare(new TopologyRenderOptions { IncludeLegend = false }).ToInterchangeEnvelope().Edges.Single().ResolvedRoute;
        Assert(curvePoints.Count > 2 && curvePoints.Any(point => Math.Abs(point.Y - curvePoints[0].Y) > 1), "SVG motion should follow the curved route rather than the straight endpoint chord.");
        Assert(curvePoints.Count == nativeCurve.Count && curvePoints.Zip(nativeCurve, (actual, expected) => Math.Abs(actual.X - expected.X) <= .00050001 && Math.Abs(actual.Y - expected.Y) <= .00050001).All(matches => matches), "SVG motion should follow the same resolved geometry as native SVG and PNG.");

        var orderedNodeChart = new TopologyChart()
            .Id("motion-node-order")
            .Viewport(new TopologyViewport(420, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("z", "Z", 40, 130)
            .Node("a", "A", 270, 130)
            .Edge("z-a", "z", "a");
        var orderedNodeSvg = orderedNodeChart.Motion(TopologyMotionOptions.RoutePulseForEdges("z-a"), new TopologyRenderOptions { IncludeLegend = false }).ToSvg();
        Assert(orderedNodeSvg.IndexOf("data-cfx-role=\"topology-motion-node\" data-node-id=\"a\"", StringComparison.Ordinal) < orderedNodeSvg.IndexOf("data-cfx-role=\"topology-motion-node\" data-node-id=\"z\"", StringComparison.Ordinal), "Motion endpoint nodes should render in deterministic id order.");

        var scenarioOptions = TopologyMotionOptions.RoutePulseForScenario(" route ");
        Assert(scenarioOptions.ScenarioId == "route", "Topology motion scenario factories should trim stable ids.");
        scenarioOptions
            .DurationSeconds(2)
            .FramesPerSecond(4)
            .MaximumRasterFrames(4);
        AssertThrows<ArgumentOutOfRangeException>(() => chart.Motion(scenarioOptions, new TopologyRenderOptions { IncludeLegend = false }).ToGif(), "Topology GIF export should reject frame counts above the configured raster frame limit.");
    }

    private static void TopologyScenarioModelsRejectInvalidInputs() {
        var scenario = new TopologyScenario { Id = "scenario", Label = "Scenario" }
            .PlaybackDelayMilliseconds(1200).LoopPlayback().AutoPlay(false)
            .Spotlight()
            .Metadata("owner", "network")
            .Metadata("empty", null);
        Assert(scenario.Metadata["owner"] == "network" && scenario.Metadata["empty"] == string.Empty, "Topology scenario metadata helpers should keep host metadata reusable and null-safe.");
        scenario.EdgeStep("edge", "Route", configure: step => step.DurationMilliseconds(1800).Metadata("protocol", "https").Metadata("empty", null));
        Assert(scenario.Steps[0].Metadata["protocol"] == "https" && scenario.Steps[0].Metadata["empty"] == string.Empty, "Topology scenario step metadata helpers should keep route-step metadata reusable and null-safe.");
        Assert(scenario.PlaybackDelayMilliseconds == 1200 && scenario.LoopPlayback && scenario.Spotlight && scenario.Steps[0].DurationMilliseconds == 1800, "Topology scenarios should own the same paced timeline and explicit focus intent as chart scenarios.");

        var options = new TopologyRenderOptions()
            .Html(html => html.ScenarioControls(false))
            .Html(html => html.ScenarioPanel(false))
            .Html(html => html.ScenarioUrlState())
            .ActiveScenarioId("scenario");
        Assert(options.ActiveScenarioId == "scenario", "Topology render options should expose a fluent active scenario helper.");
        Assert(!options.Html.ScenarioControls, "Topology render options should expose a fluent scenario control toggle.");
        Assert(!options.Html.ScenarioPanel, "Topology render options should expose a fluent scenario panel toggle.");
        Assert(options.Html.ScenarioUrlState, "Topology render options should expose a fluent scenario URL-state toggle.");
        Assert(options.ActiveScenarioId(null).ActiveScenarioId == null, "Topology render options should expose a fluent active scenario clear helper.");

        var contextualChart = new TopologyChart()
            .Node("a", "A", 0, 0)
            .Node("b", "B", 100, 0)
            .Edge("a-b", "a", "b")
            .Scenario("context", "Context", route => route.EdgeStep("a-b"));
        var contextualHighlight = TopologyHighlightState.From(contextualChart, new TopologyRenderOptions { ActiveScenarioId = "context", DimmedOpacity = 0.2 });
        Assert(contextualHighlight.DimmedOpacity == 1d, "Default topology scenarios should highlight the route without fading the surrounding context in static output.");
        contextualChart.Scenarios[0].Spotlight();
        var spotlightHighlight = TopologyHighlightState.From(contextualChart, new TopologyRenderOptions { ActiveScenarioId = "context", DimmedOpacity = 0.2 });
        Assert(Math.Abs(spotlightHighlight.DimmedOpacity - 0.2) < 0.0001, "Explicit topology spotlight scenarios should retain focused static dimming.");

        AssertThrows<ArgumentException>(() => new TopologyScenario { Id = " " }, "Topology scenario models should reject empty ids close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyScenario { Id = "bad id" }, "Topology scenario models should reject ids that cannot be used as stable HTML tokens.");
        AssertThrows<ArgumentException>(() => new TopologyScenario { Label = " " }, "Topology scenario models should reject empty labels close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyScenarioStep { Id = " " }, "Topology scenario step models should reject empty ids close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyScenarioStep { Kind = (TopologyScenarioStepKind)999 }, "Topology scenario step models should reject undefined step kinds close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyChart().Scenario(" ", "Scenario"), "Topology scenarios should reject empty ids close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyChart().Scenario("bad id", "Scenario"), "Topology scenarios should reject ids that would break scenario membership attributes.");
        AssertThrows<ArgumentException>(() => new TopologyChart().Scenario("scenario", " "), "Topology scenarios should reject empty labels close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyScenario { Id = "scenario", Label = "Scenario" }.NodeStep(" "), "Topology scenario steps should reject empty ids close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyScenario { Id = "scenario", Label = "Scenario" }.Metadata(" ", "value"), "Topology scenario metadata helpers should reject empty keys close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyScenarioStep { Id = "node", Kind = TopologyScenarioStepKind.Node }.Metadata(" ", "value"), "Topology scenario step metadata helpers should reject empty keys close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyScenario { Id = "scenario", Label = "Scenario" }.PlaybackDelayMilliseconds(100).LoopPlayback(false).AutoPlay(false), "Topology scenario timelines should reject unreadable playback delays.");
        AssertThrows<ArgumentException>(() => new TopologyRenderOptions().ActiveScenarioId("bad id"), "Topology active scenario helpers should reject ids that cannot be used as stable HTML tokens.");
        AssertThrows<ArgumentException>(() => TopologyMotionOptions.RoutePulseForScenario("bad id"), "Topology motion scenario helpers should reject ids that cannot be used as stable HTML tokens.");
        AssertThrows<ArgumentException>(() => TopologyMotionOptions.RoutePulseForEdges(), "Topology motion explicit edge helpers should require at least one edge id.");
        AssertThrows<ArgumentException>(() => TopologyMotionOptions.RoutePulseForEdges(" "), "Topology motion explicit edge helpers should reject empty edge ids.");
        var motion = TopologyMotionOptions.RoutePulseForEdges("edge")
            .DurationSeconds(2)
            .FramesPerSecond(8)
            .MaximumRasterFrames(32)
            .MarkerRadius(6).MarkerColor(" #2563EB ")
            .AtProgress(0.5)
            .PulseRouteEndpoints(false);
        Assert(motion.DurationSeconds == 2 && motion.FramesPerSecond == 8 && motion.MaximumRasterFrames == 32 && motion.MarkerRadius == 6 && motion.MarkerColor == "#2563EB" && Math.Abs(motion.Progress - 0.5) < 0.0001 && !motion.PulseRouteEndpoints, "Topology motion fluent helpers should tune reusable route animation options close to the caller.");
        Assert(motion.MarkerColor(" ").MarkerColor == null, "Topology motion marker color helpers should clear empty overrides.");
        AssertThrows<ArgumentOutOfRangeException>(() => TopologyMotionOptions.RoutePulseForEdges("edge").DurationSeconds(0), "Topology motion fluent duration helper should reject invalid values close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => TopologyMotionOptions.RoutePulseForEdges("edge").FramesPerSecond(double.PositiveInfinity), "Topology motion fluent frame-rate helper should reject invalid values close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => TopologyMotionOptions.RoutePulseForEdges("edge").MaximumRasterFrames(0), "Topology motion fluent frame-limit helper should reject invalid values close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => TopologyMotionOptions.RoutePulseForEdges("edge").MarkerRadius(double.NaN).MarkerColor(null), "Topology motion fluent marker helper should reject invalid values close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => TopologyMotionOptions.RoutePulseForEdges("edge").AtProgress(1.1), "Topology motion fluent progress helper should reject values outside the sampled progress range.");
    }

    private static string ExtractElement(string svg, string marker) {
        var markerIndex = svg.IndexOf(marker, StringComparison.Ordinal);
        if (markerIndex < 0) return string.Empty;
        var start = svg.LastIndexOf('<', markerIndex);
        var end = svg.IndexOf('>', markerIndex);
        if (start < 0 || end < 0 || end <= start) return string.Empty;
        return svg.Substring(start, end - start + 1);
    }

}
