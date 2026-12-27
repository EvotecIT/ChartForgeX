using System;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void InteractivityContractsAreHostNeutral() {
        var options = ChartInteractionOptions.ReportReview();
        Assert(options.HasFeature(ChartInteractionFeatures.Tooltips), "Report-review interactivity should include tooltips.");
        Assert(options.HasFeature(ChartInteractionFeatures.Selection), "Report-review interactivity should include selection.");
        Assert(options.SelectionMode == ChartSelectionMode.Toggle && options.BrushAxis == ChartBrushAxis.XY, "Interaction defaults should preserve toggled selection and a two-axis brush.");
        Assert(options.HasFeature(ChartInteractionFeatures.LegendToggles), "Report-review interactivity should include legend toggles.");
        Assert(options.HasFeature(ChartInteractionFeatures.KeyboardNavigation), "Report-review interactivity should include keyboard navigation.");
        Assert(options.HasFeature(ChartInteractionFeatures.Crosshair), "Report-review interactivity should include nearest-point crosshair exploration.");
        Assert(options.HasFeature(ChartInteractionFeatures.CompareMarkers), "Report-review interactivity should include reusable selected-target comparison.");
        Assert(!options.HasFeature(ChartInteractionFeatures.FocusTrail), "Report-review interactivity should leave playful focus trails as an opt-in preset.");
        Assert(!options.HasFeature(ChartInteractionFeatures.RevealLabels), "Report-review interactivity should leave playful reveal labels as an opt-in preset.");
        Assert(!options.HasFeature(ChartInteractionFeatures.StateBookmarks), "Report-review interactivity should leave reusable state bookmarks as an opt-in host feature.");
        Assert(!options.HasFeature(ChartInteractionFeatures.Zoom), "Report-review interactivity should leave zoom as an opt-in host feature.");
        var renderedTargets = new ChartInteractionScenario { Id = "rendered-targets", Label = "Rendered targets" }
            .AddRegionStep("region-emea")
            .AddNodeStep("service-api")
            .AddLinkStep("api-database")
            .AddLegendStep("latency");
        Assert(renderedTargets.Steps[0].TargetKind == ChartInteractionTargetKinds.Region && renderedTargets.Steps[1].TargetKind == ChartInteractionTargetKinds.Node && renderedTargets.Steps[2].TargetKind == ChartInteractionTargetKinds.Link && renderedTargets.Steps[3].TargetKind == ChartInteractionTargetKinds.Legend, "Scenario helpers should address rendered regions, nodes, links, and legend entries without adapter-specific role strings.");
        Assert(!options.HasFeature(ChartInteractionFeatures.Scenarios), "Report-review interactivity should leave scenario routes as an opt-in host feature.");

        options.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan | ChartInteractionFeatures.SynchronizedCharts | ChartInteractionFeatures.Scenarios | ChartInteractionFeatures.StepPlayback | ChartInteractionFeatures.DeepLinks | ChartInteractionFeatures.FocusTrail | ChartInteractionFeatures.RevealLabels | ChartInteractionFeatures.StateBookmarks);
        options.ChartId = "security-posture";
        options.GroupName = "executive-dashboard";
        Assert(options.HasFeature(ChartInteractionFeatures.Zoom) && options.HasFeature(ChartInteractionFeatures.Pan), "Interactivity contracts should model future zoom and pan adapters.");
        Assert(options.HasFeature(ChartInteractionFeatures.SynchronizedCharts), "Interactivity contracts should model synchronized chart groups.");
        Assert(options.HasFeature(ChartInteractionFeatures.FocusTrail), "Interactivity contracts should model opt-in focus trail presets.");
        Assert(options.HasFeature(ChartInteractionFeatures.RevealLabels), "Interactivity contracts should model opt-in reveal label presets.");
        Assert(options.HasFeature(ChartInteractionFeatures.StateBookmarks), "Interactivity contracts should model opt-in state bookmark presets.");
        Assert(options.HasFeature(ChartInteractionFeatures.Scenarios) && options.HasFeature(ChartInteractionFeatures.StepPlayback) && options.HasFeature(ChartInteractionFeatures.DeepLinks), "Interactivity contracts should model reusable scenario routes, ordered playback, and deep-linked state.");
        Assert(options.ChartId == "security-posture" && options.GroupName == "executive-dashboard", "Interactivity identifiers should preserve trimmed values.");
        AssertThrows<ArgumentException>(() => options.ChartId = " ", "Interactivity chart IDs should reject empty values.");
        AssertThrows<ArgumentException>(() => options.GroupName = "", "Interactivity group names should reject empty values.");

        var scenarioOptions = ChartInteractionOptions.ReportReview()
            .AddScenario("ops.route", "Operations route", scenario => scenario
                .Color("#2563EB")
                .Description("Operator review flow")
                .PlaybackDelayMilliseconds(1200).LoopPlayback().AutoPlay(false)
                .FocusMode(ChartInteractionScenarioFocusMode.Spotlight)
                .Metadata("owner", "noc")
                .AddSeriesStep("latency", "Latency", configure: step => step.DurationMilliseconds(1800).Metadata("unit", "ms"))
                .AddAnnotationStep("failover-window", "Failover"))
            .ActiveScenario("ops.route")
            .DeepLinkState();
        Assert(scenarioOptions.HasFeature(ChartInteractionFeatures.Scenarios), "Adding a scenario should enable reusable scenario interactivity.");
        Assert(scenarioOptions.HasFeature(ChartInteractionFeatures.StepPlayback), "Adding ordered scenario steps should enable reusable step playback.");
        Assert(scenarioOptions.HasFeature(ChartInteractionFeatures.DeepLinks) && scenarioOptions.EnableDeepLinkState, "Deep-link state should be a reusable opt-in interaction contract.");
        scenarioOptions.DeepLinkState(false);
        Assert(!scenarioOptions.HasFeature(ChartInteractionFeatures.DeepLinks) && !scenarioOptions.EnableDeepLinkState, "Disabling deep-link state should clear the reusable deep-link feature flag.");
        scenarioOptions.DeepLinkState();
        Assert(scenarioOptions.ActiveScenarioId == "ops.route" && scenarioOptions.Scenarios.Count == 1, "Interactivity options should preserve active scenario state and scenario definitions.");
        Assert(scenarioOptions.Scenarios[0].Steps.Count == 2 && scenarioOptions.Scenarios[0].Steps[0].TargetKind == ChartInteractionTargetKinds.Series, "Reusable scenarios should target adapter-defined chart elements.");
        Assert(scenarioOptions.Scenarios[0].Metadata["owner"] == "noc" && scenarioOptions.Scenarios[0].Steps[0].Metadata["unit"] == "ms", "Reusable scenarios should carry host metadata on scenarios and steps.");
        Assert(scenarioOptions.Scenarios[0].PlaybackDelayMilliseconds == 1200 && scenarioOptions.Scenarios[0].LoopPlayback && scenarioOptions.Scenarios[0].FocusMode == ChartInteractionScenarioFocusMode.Spotlight, "Reusable scenarios should own timeline playback and focus intent without adapter-specific configuration.");
        Assert(scenarioOptions.Scenarios[0].Steps[0].DurationMilliseconds == 1800, "Reusable scenario steps should support intentional per-step pacing.");
        Assert(scenarioOptions.ActiveScenarioId(null).ActiveScenarioId == null, "Interactivity options should expose a fluent active scenario clear helper.");
        AssertThrows<ArgumentException>(() => ChartInteractionOptions.ReportReview().AddScenario("bad id", "Route"), "Reusable scenario ids should reject tokens that cannot round-trip through host adapters.");
        AssertThrows<ArgumentException>(() => ChartInteractionOptions.ReportReview().AddScenario("route", " "), "Reusable scenario labels should reject empty labels.");
        AssertThrows<ArgumentException>(() => new ChartInteractionScenario { Id = "route", Label = "Route" }.AddStep("bad kind", "target"), "Reusable scenario target kinds should stay token-shaped for adapter attributes.");
        AssertThrows<ArgumentException>(() => new ChartInteractionScenario { Id = "route", Label = "Route" }.AddSeriesStep(" "), "Reusable scenario target ids should reject empty values.");
        AssertThrows<ArgumentOutOfRangeException>(() => new ChartInteractionScenario { Id = "route", Label = "Route" }.PlaybackDelayMilliseconds(100).LoopPlayback(false).AutoPlay(false), "Reusable scenario timelines should reject unreadable playback delays.");
        AssertThrows<ArgumentOutOfRangeException>(() => new ChartInteractionScenario { Id = "route", Label = "Route" }.FocusMode((ChartInteractionScenarioFocusMode)99), "Reusable scenario timelines should reject unknown focus modes.");
        AssertThrows<ArgumentOutOfRangeException>(() => new ChartInteractionScenario { Id = "route", Label = "Route", FocusMode = (ChartInteractionScenarioFocusMode)99 }, "Direct scenario focus-mode assignment should reject unknown values.");
    }

    private static void InteractiveHtmlWrapsSvgWithoutExternalDependencies() {
        var chart = SampleChart();
        var html = chart.ToInteractiveHtmlPage(options => {
            options.PageTitle = "Interactive security posture";
            options.IdScope = "security-posture";
            options.Nonce = "nonce-1";
            options.Interaction.ChartId = "security-posture";
            options.Interaction.GroupName = "dashboard-a";
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan | ChartInteractionFeatures.Brush | ChartInteractionFeatures.Export | ChartInteractionFeatures.SynchronizedCharts | ChartInteractionFeatures.FocusTrail | ChartInteractionFeatures.RevealLabels | ChartInteractionFeatures.StateBookmarks);
            options.Interaction
                .AddScenario("ops-route", "Ops route", scenario => scenario
                    .Color("#2563EB")
                    .Description("Operations review path")
                    .PlaybackDelayMilliseconds(1100).LoopPlayback().AutoPlay(false)
                    .Metadata("owner", "noc")
                    .AddSeriesStep(chart.Series[0].Id, "Passed", configure: step => step.DurationMilliseconds(1400).Metadata("unit", "checks"))
                    .AddSeriesStep(chart.Series[1].Id, "Failed")
                    .AddPointStep("1:2", "Failed Friday")
                    .AddAnnotationStep("horizontal-line", "Threshold")
                    .AddElementStep("authored-mark-detail", "Mark detail"))
                .ActiveScenario("ops-route")
                .DeepLinkState();
        });
        html = CompactAssetSources.Expand(html);

        Assert(html.Contains("<title>Interactive security posture</title>", StringComparison.Ordinal), "Interactive HTML should use the configured page title.");
        Assert(html.Contains("data-cfx-asset-source=\"document\"", StringComparison.Ordinal), "Interactive pages should declare document-owned assets on their chart section.");
        Assert(html.Contains("data-cfx-chart-id=\"security-posture\"", StringComparison.Ordinal), "Interactive HTML should expose a stable chart ID.");
        Assert(html.Contains("role=\"group\" aria-label=\"A &lt; B &amp; C\"", StringComparison.Ordinal) && html.Contains("aria-label=\"Chart controls\"", StringComparison.Ordinal), "Interactive HTML should expose the chart title and named control region to assistive technology.");
        Assert(html.Contains("data-cfx-responsive-layout=\"readable\"", StringComparison.Ordinal) && html.Contains("--cfx-native-width:640px", StringComparison.Ordinal), "Interactive HTML should preserve readable chart geometry in narrow containers by default.");
        Assert(html.Contains("data-cfx-interaction-group=\"dashboard-a\"", StringComparison.Ordinal), "Interactive HTML should expose a synchronized chart group.");
        Assert(html.Contains("data-cfx-interaction-features=\"", StringComparison.Ordinal) && html.Contains("Zoom", StringComparison.Ordinal) && html.Contains("Pan", StringComparison.Ordinal) && html.Contains("Brush", StringComparison.Ordinal) && html.Contains("SynchronizedCharts", StringComparison.Ordinal), "Interactive HTML should describe enabled host-neutral features.");
        Assert(html.Contains("<script nonce=\"nonce-1\">", StringComparison.Ordinal), "Interactive HTML should support CSP nonces.");
        Assert(html.Contains("class=\"cfx-tooltip\"", StringComparison.Ordinal), "Interactive HTML should include an HTML tooltip surface.");
        Assert(html.Contains("class=\"cfx-crosshair\"", StringComparison.Ordinal) && html.Contains("data-cfx-crosshair-label=\"true\"", StringComparison.Ordinal), "Interactive HTML should include a reusable crosshair overlay.");
        Assert(html.Contains("class=\"cfx-compare-tray\"", StringComparison.Ordinal) && html.Contains("data-cfx-compare-tray=\"true\"", StringComparison.Ordinal), "Interactive HTML should include a reusable selected-target compare tray.");
        Assert(html.Contains("cfx-selected", StringComparison.Ordinal), "Interactive HTML should include selectable-region styling and behavior.");
        Assert(html.Contains("cfx-hovered", StringComparison.Ordinal) && html.Contains("cfx-hover-related", StringComparison.Ordinal), "Interactive HTML should include reusable hover spotlight styling and behavior.");
        Assert(html.Contains("cfx-series-muted", StringComparison.Ordinal), "Interactive HTML should include legend-toggle behavior.");
        Assert(html.Contains("&quot;name&quot;:&quot;Passed&quot;", StringComparison.Ordinal) && html.Contains("&quot;key&quot;:&quot;cfx:auto:1&quot;", StringComparison.Ordinal), "Interactive hosts should retain stable semantic series identity in their detached metadata.");
        Assert(html.Contains("data-cfx-zoom=\"in\"", StringComparison.Ordinal) && html.Contains("data-cfx-zoom=\"out\"", StringComparison.Ordinal), "Interactive HTML should include zoom controls when zoom is enabled.");
        Assert(html.Contains("data-cfx-mode-button=\"pan\"", StringComparison.Ordinal), "Interactive HTML should include a pan mode control when pan is enabled.");
        Assert(html.Contains("data-cfx-mode-button=\"brush\"", StringComparison.Ordinal), "Interactive HTML should include a brush mode control when brush is enabled.");
        Assert(html.Contains("data-cfx-export=\"svg\"", StringComparison.Ordinal), "Interactive HTML should include an SVG export control when export is enabled.");
        Assert(html.Contains("data-cfx-export=\"png\"", StringComparison.Ordinal), "Interactive HTML should include a PNG export control when export is enabled.");
        Assert(html.Contains("data-cfx-scenario=\"ops-route\"", StringComparison.Ordinal), "Interactive HTML should include reusable scenario controls when scenarios are configured.");
        Assert(html.Contains("data-cfx-scenario-panel=\"true\"", StringComparison.Ordinal), "Interactive HTML should include a reusable scenario panel when scenarios are configured.");
        Assert(html.Contains("data-cfx-active-scenario=\"ops-route\"", StringComparison.Ordinal), "Interactive HTML should preserve the configured active scenario.");
        Assert(html.Contains("data-cfx-deep-link-state=\"true\"", StringComparison.Ordinal), "Interactive HTML should expose opt-in scenario deep-link state.");
        Assert(html.Contains("&quot;targetKind&quot;:&quot;element&quot;,&quot;targetId&quot;:&quot;authored-mark-detail&quot;", StringComparison.Ordinal),
            "Interactive scenario metadata should retain authored SVG child IDs for element steps.");
        Assert(html.Contains("data-cfx-scenario-steps=\"[{&quot;index&quot;:0,&quot;targetKind&quot;:&quot;series&quot;,&quot;targetId&quot;:&quot;cfx:auto:1&quot;", StringComparison.Ordinal), "Interactive HTML should expose reusable ordered scenario step metadata.");
        Assert(html.Contains("&quot;metadata&quot;:{&quot;unit&quot;:&quot;checks&quot;}", StringComparison.Ordinal), "Interactive HTML should expose reusable scenario step metadata.");
        Assert(html.Contains("data-cfx-scenario-step-control=\"play\"", StringComparison.Ordinal), "Interactive HTML should include reusable scenario playback controls.");
        Assert(html.Contains("data-cfx-scenario-playback=\"idle\"", StringComparison.Ordinal) && html.Contains("data-cfx-scenario-playback-delay=\"900\"", StringComparison.Ordinal), "Interactive HTML should expose reusable scenario playback state and cadence.");
        Assert(html.Contains("data-cfx-scenario-step-control=\"link\"", StringComparison.Ordinal), "Interactive HTML should include reusable scenario link controls when deep-link state is enabled.");
        Assert(html.Contains("class=\"cfx-scenario-progress\"", StringComparison.Ordinal) && html.Contains("data-cfx-scenario-progress=\"true\"", StringComparison.Ordinal), "Interactive HTML should include reusable scenario step progress chrome.");
        Assert(html.Contains("cfxscenario", StringComparison.Ordinal) && html.Contains("cfxscenariostep", StringComparison.Ordinal) && html.Contains("cfxscenarioplayback", StringComparison.Ordinal) && html.Contains("cfxscenariolink", StringComparison.Ordinal), "Interactive HTML should publish reusable scenario host events.");
        Assert(html.Contains("data-cfx-coordinate-system=\"cartesian\"", StringComparison.Ordinal), "Interactive HTML should retain Cartesian producer metadata.");
        Assert(html.Contains(".cfx-tooltip--pinned", StringComparison.Ordinal) && html.Contains("cfx-tooltip__meta", StringComparison.Ordinal), "Interactive HTML should retain pinned and metadata tooltip styling.");
        Assert(html.Contains(".cfx-series-isolated-out", StringComparison.Ordinal) && html.Contains(".cfx-scenario-step-muted", StringComparison.Ordinal), "Interactive HTML should retain series isolation and spotlight scenario styling.");
        Assert(html.Contains("FocusTrail", StringComparison.Ordinal) && html.Contains("RevealLabels", StringComparison.Ordinal) && html.Contains("StateBookmarks", StringComparison.Ordinal), "Interactive HTML should retain enabled trail, reveal and bookmark feature metadata.");
        Assert(CountOccurrences(html, "<script nonce=\"nonce-1\">") == 1
            && html.Contains("<script nonce=\"nonce-1\">" + HtmlInteractiveChartRenderer.Script + "</script>", StringComparison.Ordinal),
            "Interactive pages should embed the actual shipped runtime once under the authored CSP nonce.");
        var keyedSeries = ChartSeries.CreateBar(new ChartSeriesId("result.passed"), "Passed", ChartPoints.FromValues(1, 2));
        var keyedChart = Chart.Create().AddSeries(keyedSeries);
        AssertThrows<ArgumentException>(() => new ChartSeriesId("cfx:auto:1"), "The deterministic automatic identity namespace is reserved.");
        var keyedHtml = keyedChart.ToInteractiveHtmlFragmentWithoutAssets();
        Assert(keyedHtml.Contains("&quot;name&quot;:&quot;Passed&quot;", StringComparison.Ordinal) && keyedHtml.Contains("&quot;key&quot;:&quot;result.passed&quot;", StringComparison.Ordinal), "Interactive series should support stable keys that are independent from display names.");
        keyedChart.Legend(false);
        var legendFreeKeyedHtml = keyedChart.ToInteractiveHtmlFragmentWithoutAssets();
        Assert(legendFreeKeyedHtml.Contains("&quot;key&quot;:&quot;result.passed&quot;", StringComparison.Ordinal) && legendFreeKeyedHtml.Contains("&quot;name&quot;:&quot;Passed&quot;", StringComparison.Ordinal), "Legend-free charts should preserve semantic series identity in host metadata.");
        keyedSeries.Name("Localized passed");
        Assert(keyedChart.ToSvg().Contains("data-cfx-series-key=\"result.passed\"", StringComparison.Ordinal), "Renaming a retained series must preserve its explicit identity.");
        var numericNameChart = Chart.Create().Size(320, 220).AddLine("0", ChartPoints.FromValues(1, 2));
        Assert(numericNameChart.ToSvg().Contains("data-cfx-series-key=\"cfx:auto:1\"", StringComparison.Ordinal), "Automatic semantic identity should be independent of numeric display names.");
        var linkedHtml = Chart.Create().XLabels("API")
            .StateCategories(new ChartStateCategory("pass", "Passed", ChartColor.FromHex("#1d8a52")))
            .AddHeatmapCategoryRow("Service", new ChartHeatmapCell("pass", "1", href: "#evidence"))
            .ToInteractiveHtmlFragmentWithoutAssets();
        var link = ReadEmbeddedSvgs(linkedHtml).Single().Descendants().Single(element => element.Name.LocalName == "a"
            && (string?)element.Attribute("data-cfx-role") == "heatmap-cell-link");
        Assert((string?)link.Attribute("href") == "#evidence" && (string?)link.Attribute("tabindex") == "0",
            "Interactive HTML should retain the authored native link and its keyboard focus target.");
        var linkedCell = link.Ancestors().Single(element => (string?)element.Attribute("data-cfx-role") == "heatmap-cell");
        Assert(linkedCell.Attribute("tabindex") == null && (string?)linkedCell.Attribute("data-cfx-point") == "0",
            "Linked cells should retain source identity without creating a second authored focus target.");
        Assert(html.Contains("data-cfx-tooltip-anchor=\"pointer\"", StringComparison.Ordinal)
            && html.Contains("data-cfx-tooltip-placements=\"auto\"", StringComparison.Ordinal)
            && html.Contains("data-cfx-tooltip-gap=\"12\"", StringComparison.Ordinal), "Interactive HTML should retain the default pointer placement policy in its public adapter metadata.");
        Assert(html.Contains("min-width: 0;", StringComparison.Ordinal) && html.Contains("flex-wrap: wrap;", StringComparison.Ordinal), "Interactive chrome should stay within narrow viewports instead of forcing horizontal overflow.");
        var scrubber = System.Text.RegularExpressions.Regex.Match(html, "<input\\b[^>]*data-cfx-scenario-scrubber=\"true\"[^>]*>");
        Assert(scrubber.Success && scrubber.Value.Contains("type=\"range\"", StringComparison.Ordinal)
            && scrubber.Value.Contains("aria-label=\"Scenario timeline step\"", StringComparison.Ordinal),
            "Interactive scenario timelines should expose an accessible direct-manipulation scrubber.");
        Assert(html.Contains("data-cfx-scenario-playback-delay=\"1100\"", StringComparison.Ordinal) && html.Contains("data-cfx-scenario-loop=\"true\"", StringComparison.Ordinal) && html.Contains("&quot;durationMilliseconds&quot;:1400", StringComparison.Ordinal), "Interactive scenario timelines should serialize scenario and per-step pacing deterministically.");
        Assert(html.Contains("class=\"cfx-reveal-layer\"", StringComparison.Ordinal) && html.Contains("data-cfx-reveal-layer=\"true\"", StringComparison.Ordinal), "Interactive HTML should include an opt-in reveal label layer.");
        Assert(html.Contains("class=\"cfx-brush-box\"", StringComparison.Ordinal), "Interactive HTML should include a brush selection overlay.");
        Assert(html.Contains("aria-label=\"Reset view\" title=\"Reset view\" data-cfx-reset=\"true\" hidden=\"hidden\"", StringComparison.Ordinal) && !html.Contains("class=\"cfx-reset\"", StringComparison.Ordinal), "Interactive HTML with a toolbar should lead it with a contextual Reset view control that starts hidden, with no reserved reset row.");
        Assert(SampleChart().ToInteractiveHtmlPage().Contains("<button class=\"cfx-reset\" type=\"button\" data-cfx-reset=\"true\" hidden>Reset view</button>", StringComparison.Ordinal), "Interactive HTML without a toolbar should keep the contextual reset control below the plot, hidden by default.");
        Assert(!SampleChart().ToInteractiveHtmlPage().Contains("class=\"cfx-toolbar\"", StringComparison.Ordinal), "Report-review charts without zoom, pan, brush, or export should not render permanent toolbar chrome.");
        Assert(html.Contains("<svg", StringComparison.Ordinal), "Interactive HTML should embed the static SVG output.");
        Assert(html.Contains("aria-live=\"polite\"", StringComparison.Ordinal), "Interactive tooltips should expose polite assistive announcements.");
        Assert(!html.Contains("<link", StringComparison.OrdinalIgnoreCase), "Interactive HTML should not reference external stylesheets.");
        Assert(!html.Contains("@import", StringComparison.OrdinalIgnoreCase), "Interactive HTML should not import external stylesheets.");
        var withoutSvgNamespace = ResourceMarkup(html);
        Assert(!withoutSvgNamespace.Contains("http://", StringComparison.OrdinalIgnoreCase) && !withoutSvgNamespace.Contains("https://", StringComparison.OrdinalIgnoreCase), "Interactive HTML should remain self-contained.");

        var fragment = SampleChart().ToInteractiveHtmlFragment(options => {
            options.IdScope = "embedded-security-posture";
            options.Interaction.ChartId = "embedded-security-posture";
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan | ChartInteractionFeatures.Export);
        });
        fragment = CompactAssetSources.Expand(fragment);
        Assert(fragment.Contains("data-cfx-interactive-assets=\"true\"", StringComparison.Ordinal), "Interactive fragments should include embeddable CSS assets.");
        Assert(fragment.Contains("data-cfx-asset-source=\"inline\"", StringComparison.Ordinal), "Self-contained interactive fragments should declare inline assets.");
        Assert(!fragment.Contains("\n:root {", StringComparison.Ordinal) && !fragment.Contains("\nbody {", StringComparison.Ordinal) && !fragment.Contains("\n* {", StringComparison.Ordinal), "Interactive fragments should not inject page-level CSS selectors into host documents.");
        Assert(fragment.Contains(".cfx-interactive-chart,.cfx-interactive-chart *{", StringComparison.Ordinal), "Interactive fragment CSS should scope reset rules to the embedded chart subtree.");
        Assert(fragment.Contains("class=\"cfx-interactive-chart\"", StringComparison.Ordinal), "Interactive fragments should include the reusable interactive chart section.");
        Assert(fragment.Contains("data-cfx-chart-id=\"embedded-security-posture\"", StringComparison.Ordinal), "Interactive fragments should preserve configured chart ids for host synchronization.");
        Assert(fragment.Contains("cfxRuntimeBound", StringComparison.Ordinal), "Interactive fragments should guard chart roots against duplicate event binding when embedded several times.");
        Assert(fragment.Contains("<script>", StringComparison.Ordinal), "Interactive fragments should include the dependency-free runtime script.");
        var assetlessFragment = SampleChart().ToInteractiveHtmlFragmentWithoutAssets(options => {
            options.IdScope = "assetless-security-posture";
            options.Interaction.ChartId = "assetless-security-posture";
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan);
        });
        Assert(assetlessFragment.Contains("class=\"cfx-interactive-chart\"", StringComparison.Ordinal), "Asset-light interactive fragments should still include the reusable chart section.");
        Assert(assetlessFragment.Contains("data-cfx-chart-id=\"assetless-security-posture\"", StringComparison.Ordinal), "Asset-light interactive fragments should preserve configured chart ids.");
        Assert(!assetlessFragment.Contains("data-cfx-interactive-assets=\"true\"", StringComparison.Ordinal), "Asset-light interactive fragments should omit inline interactive chart CSS assets.");
        Assert(assetlessFragment.Contains("data-cfx-asset-source=\"host\"", StringComparison.Ordinal), "Asset-light interactive fragments should declare that the embedding host owns their assets.");
        Assert(!assetlessFragment.Contains("<script>", StringComparison.Ordinal), "Asset-light interactive fragments should omit the inline interactive chart runtime script.");
        Assert(HtmlInteractiveChartRenderer.StyleSheet.Contains(".cfx-interactive-chart,.cfx-interactive-chart *{", StringComparison.Ordinal), "Host-registered interactive chart CSS should remain scoped to chart fragments.");
        Assert(HtmlInteractiveChartRenderer.Script.Contains("cfxRuntimeBound", StringComparison.Ordinal), "Host-registered interactive chart runtime should keep duplicate binding guards.");
        Assert(!HtmlInteractiveChartRenderer.Script.Contains("<script>", StringComparison.Ordinal), "Host-registered interactive chart runtime should return raw JavaScript for library registration.");

        Action<HtmlChartInteractionOptions> tooltipOnlyOptions = options => {
            options.IncludeResetButton = false;
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Fit;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips;
        };
        var noResetChart = SampleChart();
        var noReset = CompactAssetSources.Expand(noResetChart.ToInteractiveHtmlPage(tooltipOnlyOptions));
        var noResetSection = noResetChart.ToInteractiveHtmlFragmentWithoutAssets(tooltipOnlyOptions);
        Assert(!noResetSection.Contains("data-cfx-reset=\"true\"", StringComparison.Ordinal), "Interactive HTML should allow reset controls to be suppressed.");
        Assert(!noResetSection.Contains("data-cfx-zoom=", StringComparison.Ordinal), "Interactive HTML should hide zoom controls when zoom is disabled.");
        Assert(!noResetSection.Contains("data-cfx-mode-button=\"pan\"", StringComparison.Ordinal), "Interactive HTML should hide pan controls when pan is disabled.");
        Assert(!noResetSection.Contains("data-cfx-mode-button=\"brush\"", StringComparison.Ordinal), "Interactive HTML should hide brush controls when brush is disabled.");
        Assert(!noResetSection.Contains("data-cfx-export=\"svg\"", StringComparison.Ordinal), "Interactive HTML should hide SVG export controls when export is disabled.");
        Assert(!noResetSection.Contains("data-cfx-export=\"png\"", StringComparison.Ordinal), "Interactive HTML should hide PNG export controls when export is disabled.");
        Assert(!noResetSection.Contains("data-cfx-compare-tray=\"true\"", StringComparison.Ordinal), "Interactive HTML should hide compare trays when compare markers are disabled.");
        Assert(noReset.Contains("data-cfx-interaction-features=\"Tooltips\"", StringComparison.Ordinal), "Interactive HTML should honor narrowed feature profiles.");
        Assert(noReset.Contains("data-cfx-responsive-layout=\"fit\"", StringComparison.Ordinal), "Interactive HTML should allow hosts to opt back into whole-chart fitting.");
        var noPlaybackChart = SampleChart();
        var noPlayback = noPlaybackChart.ToInteractiveHtmlPage(options => {
            options.Interaction
                .AddScenario("review", "Review", scenario => scenario.AddSeriesStep(noPlaybackChart.Series[0].Id, "Passed"))
                .Disable(ChartInteractionFeatures.StepPlayback);
        });
        Assert(!noPlayback.Contains("<button class=\"cfx-tool\" type=\"button\" data-cfx-scenario-step-control=\"play\"", StringComparison.Ordinal), "Interactive HTML should hide scenario playback controls when StepPlayback is disabled.");

        var noDeepLinkChart = SampleChart();
        var noDeepLink = noDeepLinkChart.ToInteractiveHtmlPage(options => {
            options.Interaction
                .AddScenario("review", "Review", scenario => scenario.AddSeriesStep(noDeepLinkChart.Series[0].Id, "Passed"))
                .Enable(ChartInteractionFeatures.StepPlayback);
        });
        Assert(!noDeepLink.Contains("data-cfx-scenario-step-control=\"link\"", StringComparison.Ordinal), "Interactive HTML should hide scenario link controls when deep-link state is disabled.");

        var escapedScenario = SampleChart().ToInteractiveHtmlPage(options => {
            options.Interaction.AddScenario("escaped", "Escaped", scenario => scenario
                .Description("Line\tTab")
                .Metadata("z", "last")
                .Metadata("a", "first")
                .AddElementStep("target-id", "Line\tTab"));
        });
        Assert(escapedScenario.Contains("Line\\tTab", StringComparison.Ordinal), "Scenario JSON payloads should escape tabs and other control characters.");
        Assert(escapedScenario.Contains("data-cfx-scenario-metadata=\"{&quot;a&quot;:&quot;first&quot;,&quot;z&quot;:&quot;last&quot;}\"", StringComparison.Ordinal), "Scenario metadata JSON should be deterministic by key order.");
    }

    private static void InteractiveHtmlEscapesHostProvidedAttributes() {
        var html = SampleChart().ToInteractiveHtmlPage(options => {
            options.PageTitle = "A < B & \"C\"";
            options.Nonce = "nonce\" data-bad=\"1";
            options.Interaction.ChartId = "chart\" onmouseover=\"bad";
            options.Interaction.GroupName = "group<one>&\"two\"";
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Export);
        });

        Assert(html.Contains("<title>A &lt; B &amp; &quot;C&quot;</title>", StringComparison.Ordinal), "Interactive HTML should escape page titles.");
        Assert(html.Contains("<script nonce=\"nonce&quot; data-bad=&quot;1\">", StringComparison.Ordinal), "Interactive HTML should escape CSP nonces without creating extra attributes.");
        Assert(html.Contains("data-cfx-chart-id=\"chart&quot; onmouseover=&quot;bad\"", StringComparison.Ordinal), "Interactive HTML should escape host-provided chart IDs.");
        Assert(html.Contains("data-cfx-interaction-group=\"group&lt;one&gt;&amp;&quot;two&quot;\"", StringComparison.Ordinal), "Interactive HTML should escape synchronized group names.");
        Assert(!html.Contains("data-bad=\"1\"", StringComparison.Ordinal), "Escaped nonces should not become additional HTML attributes.");
        Assert(!html.Contains("onmouseover=\"bad\"", StringComparison.Ordinal), "Escaped chart IDs should not become event handler attributes.");
        Assert(html.Contains("<button class=\"cfx-tool cfx-tool--icon\" type=\"button\" aria-label=\"Zoom in\" title=\"Zoom in\" data-cfx-zoom=\"in\"><svg ", StringComparison.Ordinal), "Typed toolbar rendering should preserve zoom button markup.");
        Assert(html.Contains("<button class=\"cfx-tool\" type=\"button\" data-cfx-export=\"png\" title=\"Download PNG\">PNG</button>", StringComparison.Ordinal), "Typed toolbar rendering should preserve PNG export button markup.");
    }

    private static void InteractiveHtmlDashboardSynchronizesMultipleCharts() {
        var charts = new[] {
            SampleChart().Title("Service availability"),
            SampleChart().Title("Response latency")
        };
        var html = charts.ToInteractiveHtmlDashboardPage(options => {
            options.PageTitle = "Executive interactive dashboard";
            options.IdScope = "exec-dashboard";
            options.Columns = 2;
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Fit;
            options.Interaction.GroupName = "exec-review";
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan | ChartInteractionFeatures.Brush | ChartInteractionFeatures.Export | ChartInteractionFeatures.SynchronizedCharts);
            options.Interaction
                .AddScenario("ops-route", "Ops route", scenario => scenario
                    .Color("#2563EB")
                    .Description("Operations review path")
                    .PlaybackDelayMilliseconds(1200).LoopPlayback().AutoPlay()
                    .FocusMode(ChartInteractionScenarioFocusMode.Spotlight)
                    .AddSeriesStep(charts[0].Series[0].Id, "Passed", configure: step => step.DurationMilliseconds(1600))
                    .AddSeriesStep(charts[0].Series[1].Id, "Failed"))
                .ActiveScenario("ops-route")
                .DeepLinkState();
        });

        Assert(html.Contains("<title>Executive interactive dashboard</title>", StringComparison.Ordinal), "Interactive dashboards should use the configured page title.");
        Assert(charts.ToInteractiveHtmlDashboardPage(options => options.Nonce = "nonce-dashboard").Contains("<script nonce=\"nonce-dashboard\">", StringComparison.Ordinal), "Interactive dashboards should support CSP nonces.");
        Assert(html.Contains("class=\"cfx-dashboard\"", StringComparison.Ordinal), "Interactive dashboards should render a grouped dashboard surface.");
        Assert(html.Contains("--cfx-dashboard-columns:2", StringComparison.Ordinal), "Interactive dashboards should honor configured column counts.");
        Assert(CountOccurrences(html, "class=\"cfx-interactive-chart\"") == 2, "Interactive dashboards should render one interactive chart section per chart.");
        Assert(CountOccurrences(html, "data-cfx-asset-source=\"document\"") == 2, "Interactive dashboards should declare document-owned assets on every chart section.");
        Assert(html.Contains("data-cfx-chart-id=\"exec-dashboard-1\"", StringComparison.Ordinal) && html.Contains("data-cfx-chart-id=\"exec-dashboard-2\"", StringComparison.Ordinal), "Interactive dashboards should assign deterministic child chart IDs.");
        Assert(CountOccurrences(html, "data-cfx-interaction-group=\"exec-review\"") == 2, "Interactive dashboards should place every child chart in the shared interaction group.");
        Assert(System.Text.RegularExpressions.Regex.Matches(html, "<section\\b[^>]*data-cfx-responsive-layout=\"fit\"[^>]*>").Count == 2, "Interactive dashboards should propagate the selected responsive layout to every child chart.");
        Assert(html.Contains("role=\"group\" aria-label=\"Service availability\"", StringComparison.Ordinal) && html.Contains("role=\"group\" aria-label=\"Response latency\"", StringComparison.Ordinal), "Interactive dashboard chart regions should use each chart title as their accessible name.");
        Assert(!html.Contains("role=\"group\" aria-label=\"Executive interactive dashboard\"", StringComparison.Ordinal), "Interactive dashboard chart regions should not inherit the shared page title when a chart title is available.");
        Assert(CountOccurrences(html, "data-cfx-scenario=\"ops-route\"") == 2 && CountOccurrences(html, "data-cfx-active-scenario=\"ops-route\"") == 2, "Interactive dashboards should copy reusable scenarios into each synchronized child chart.");
        Assert(CountOccurrences(html, "data-cfx-deep-link-state=\"true\"") == 2, "Interactive dashboards should preserve reusable scenario deep-link state for each child chart.");
        Assert(CountOccurrences(html, "data-cfx-scenario-playback-delay=\"1200\"") == 2 && CountOccurrences(html, "data-cfx-scenario-loop=\"true\"") == 2 && CountOccurrences(html, "data-cfx-scenario-autoplay=\"true\"") == 2 && CountOccurrences(html, "data-cfx-scenario-focus-mode=\"spotlight\"") == 2, "Interactive dashboards should preserve scenario playback and focus settings in every child chart.");
        Assert(CountOccurrences(html, "&quot;durationMilliseconds&quot;:1600") == 2, "Interactive dashboards should preserve per-step playback durations in every child chart.");
        var noncedDashboard = charts.ToInteractiveHtmlDashboardPage(options => options.Nonce = "nonce-dashboard");
        Assert(CountOccurrences(noncedDashboard, "<script nonce=\"nonce-dashboard\">") == 1
            && noncedDashboard.Contains("<script nonce=\"nonce-dashboard\">" + HtmlInteractiveChartRenderer.Script + "</script>", StringComparison.Ordinal),
            "Interactive dashboards should share one copy of the actual shipped runtime under the authored CSP nonce.");
        Assert(html.Contains("data-cfx-export=\"svg\"", StringComparison.Ordinal) && html.Contains("data-cfx-export=\"png\"", StringComparison.Ordinal), "Interactive dashboards should include enabled per-chart export controls.");
        Assert(!html.Contains("<link", StringComparison.OrdinalIgnoreCase), "Interactive dashboards should not reference external stylesheets.");
        Assert(!html.Contains("@import", StringComparison.OrdinalIgnoreCase), "Interactive dashboards should not import external stylesheets.");
        // Bundled font faces carry their OFL notice as a CSS comment; its licence URLs are text, not fetches.
        var withoutSvgNamespace = System.Text.RegularExpressions.Regex.Replace(html, @"/\*.*?\*/", string.Empty, System.Text.RegularExpressions.RegexOptions.Singleline)
            .Replace("http://www.w3.org/2000/svg", string.Empty)
            .Replace("http://www.w3.org/XML/1998/namespace", string.Empty);
        Assert(!withoutSvgNamespace.Contains("http://", StringComparison.OrdinalIgnoreCase) && !withoutSvgNamespace.Contains("https://", StringComparison.OrdinalIgnoreCase), "Interactive dashboards should remain self-contained.");
        AssertThrows<ArgumentException>(() => new HtmlInteractiveDashboardRenderer().RenderPage(Array.Empty<ChartForgeX.Core.Chart>()), "Interactive dashboards should reject empty chart sets.");
    }
}
