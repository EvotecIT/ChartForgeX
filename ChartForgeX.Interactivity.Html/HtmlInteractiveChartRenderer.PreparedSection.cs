using System;
using System.Collections.Generic;
using System.Globalization;
using ChartForgeX.Html;
using ChartForgeX.Rendering;

namespace ChartForgeX.Interactivity.Html;

public sealed partial class HtmlInteractiveChartRenderer {
    // One section shell for genuine native prepared scenes. Producers own their typed facts and native layout.
    internal sealed class PreparedSceneSectionSource {
        internal PreparedVisual Drawing { get; set; } = null!;
        internal string Title { get; set; } = string.Empty;
        internal string? Language { get; set; }
        internal string Metadata { get; set; } = string.Empty;
        // Chart sections pack long mark runs and name them in their metadata.
        internal Func<HtmlPackedMarks, IReadOnlyDictionary<string, List<ChartForgeX.Primitives.ChartRect>>, string>? MarkMetadata { get; set; }
        internal string? LocalizationJson { get; set; }
        internal string AssetSource { get; set; } = "host";
        internal string ChartId { get; set; } = string.Empty;
        internal VisualRenderContext Context { get; set; } = null!;
        internal double IntrinsicWidth { get; set; }
        internal bool Narrow { get; set; }
        internal string ThemeTokens { get; set; } = string.Empty;
        // Auto sections carry their scoped stylesheet; their theme tokens live in it instead of in ThemeTokens.
        internal ChartForgeX.Themes.AutoThemeStyle? AutoTheme { get; set; }
        internal VisualSvgOptions SvgOptions { get; set; } = null!;
        internal string NativeNavigation { get; set; } = string.Empty;
        internal string HierarchyNavigation { get; set; } = string.Empty;
        internal string? ScheduleSource { get; set; }
        internal string? LegendKeys { get; set; }
        internal Func<HtmlChartSection>? PrepareNarrow { get; set; }
        internal DrilldownMarkup? Drilldown { get; set; }
    }

    // Center is the stylesheet default and emits nothing, so existing sections keep their exact markup.
    private static string? FrameAlignmentAttribute(HtmlChartFrameAlignment alignment) => alignment switch {
        HtmlChartFrameAlignment.Center => null,
        HtmlChartFrameAlignment.Start => "start",
        HtmlChartFrameAlignment.End => "end",
        _ => throw new ArgumentOutOfRangeException(nameof(alignment))
    };

    internal static HtmlChartSection BuildPreparedSceneSection(PreparedSceneSectionSource source, HtmlChartInteractionOptions options) {
        var prepared = source.Drawing;
        var svgOptions = source.SvgOptions.WithTextPresentation(HtmlCapturedFontAssets.Resolve(options.TextPresentation))
            .WithExplorableSemantics(options.Interaction.HasFeature(ChartForgeX.Interactivity.ChartInteractionFeatures.KeyboardNavigation));
        // Captured text keeps its embedded fonts; browser text reads in the host page's font, as the static Auto drawings do.
        if (source.AutoTheme != null && options.TextPresentation == HtmlChartTextPresentation.Browser) svgOptions = svgOptions.WithSharedFont();
        var emission = (options.Interaction.HasFeature(ChartForgeX.Interactivity.ChartInteractionFeatures.Export)
            ? prepared.ForInteractivePngExport() : prepared).ExportSvgEmission(svgOptions);
        var drawing = emission.Svg; var metadata = source.Metadata;
        if (source.MarkMetadata != null) {
            var interiors = PreparedFillInteriors(prepared);
            var marks = HtmlPackedMarks.Pack(drawing, prepared.Regions, interiors);
            drawing = marks.Svg; metadata = source.MarkMetadata(marks, interiors);
        }
        var adaptive = options.ResponsiveLayout == HtmlChartResponsiveLayout.Adaptive;
        var scenarioControls = options.Interaction.HasFeature(ChartForgeX.Interactivity.ChartInteractionFeatures.Scenarios) && options.Interaction.Scenarios.Count > 0;
        var writer = new HtmlMarkupWriter();
        writer.StartElement("section")
            .Attribute("class", "cfx-interactive-chart").Attribute(ChartForgeX.Themes.AutoThemeStyle.ScopeAttribute, source.AutoTheme?.Id)
            .Attribute(ChartForgeX.Themes.AutoThemeStyle.Attribute, source.AutoTheme == null ? null : ChartForgeX.Themes.AutoThemeStyle.AttributeValue)
            .Attribute("data-cfx-look", "graphite")
            .Attribute("role", "group")
            .Attribute("aria-label", source.Title)
            .Attribute("lang", options.Localization.ResolveLanguage(source.Language))
            .Attribute("dir", options.Localization.DirectionAttribute)
            .Attribute("data-cfx-ui", source.LocalizationJson ?? options.Localization.ToJson())
            .Attribute("data-cfx-label-value", options.Localization[HtmlChartText.Value])
            .Attribute("data-cfx-asset-source", source.AssetSource)
            .Attribute("data-cfx-chart-id", source.ChartId)
            .Attribute("data-cfx-prepared-chart", metadata)
            .Attribute("data-cfx-interaction-features", options.Interaction.Features.ToString())
            .Attribute("data-cfx-interaction-group", options.Interaction.GroupName)
            .Attribute("data-cfx-scenario-count", options.Interaction.Scenarios.Count)
            .Attribute("data-cfx-active-scenario", options.Interaction.ActiveScenarioId)
            .Attribute("data-cfx-deep-link-state", scenarioControls && options.Interaction.EnableDeepLinkState)
            .Attribute("data-cfx-scenario-playback", scenarioControls && options.Interaction.HasFeature(ChartForgeX.Interactivity.ChartInteractionFeatures.StepPlayback) ? "idle" : null)
            .Attribute("data-cfx-scenario-playback-delay", scenarioControls && options.Interaction.HasFeature(ChartForgeX.Interactivity.ChartInteractionFeatures.StepPlayback) ? "900" : null)
            .Attribute("data-cfx-responsive-layout", options.ResponsiveLayout.ToString().ToLowerInvariant())
            .Attribute("data-cfx-adaptive-breakpoint", adaptive ? options.Adaptive.Breakpoint.ToString(CultureInfo.InvariantCulture) : null)
            .Attribute("data-cfx-adaptive-drawing", adaptive ? source.Narrow ? "narrow" : "wide" : null)
            .Attribute("data-cfx-legend-keys", source.LegendKeys)
            .Attribute("data-cfx-shared-legend", options.SharedLegendPanel == null ? null : "true")
            .Attribute("data-cfx-legend-panel", options.SharedLegendPanel == null ? null : options.SharedLegendPanel.Value.ToString(CultureInfo.InvariantCulture) + ":" + source.LegendKeys)
            .Attribute("data-cfx-toolbar", options.Toolbar.ToString().ToLowerInvariant())
            .Attribute("data-cfx-wheel-zoom", options.WheelZoom == HtmlChartWheelZoom.WithModifier ? "modifier" : null)
            .Attribute("data-cfx-compare-space", options.CompareTray == HtmlChartCompareTray.Collapse ? "collapse" : null)
            .Attribute("data-cfx-frame-align", FrameAlignmentAttribute(options.FrameAlignment))
            .Attribute("data-cfx-context-menu", options.HasContextMenu ? "true" : null)
            .Attribute("data-cfx-context-items", ContextMenuItemsJson(options))
            .Attribute("data-cfx-pdf-font", string.IsNullOrWhiteSpace(options.PdfFontUrl) ? null : options.PdfFontUrl)
            .Attribute("data-cfx-pdf-font-bold", string.IsNullOrWhiteSpace(options.PdfBoldFontUrl) ? null : options.PdfBoldFontUrl)
            .Attribute("data-cfx-motion-duration", options.Motion.EffectiveDuration.ToString(CultureInfo.InvariantCulture))
            .Attribute("data-cfx-progress-editing", options.ProgressEditing.Enabled ? "true" : null)
            .Attribute("data-cfx-schedule-edit", source.ScheduleSource == null ? null : options.ScheduleEditing.ToJson())
            .Attribute("data-cfx-schedule-targets", source.ScheduleSource == null ? null : options.ScheduleEditing.TargetTokens)
            .Attribute("data-cfx-schedule-source", source.ScheduleSource)
            .Attribute("data-cfx-progress-step-ratio", options.ProgressEditing.Enabled ? options.ProgressEditing.StepRatio.ToString("R", CultureInfo.InvariantCulture) : null)
            .Attribute("data-cfx-selection-mode", options.Interaction.SelectionMode.ToString().ToLowerInvariant())
            .Attribute("data-cfx-brush-axis", options.Interaction.BrushAxis.ToString().ToLowerInvariant())
            .Attribute("data-cfx-dim-others-selected", options.Highlight.DimOthersWhileSelected ? "true" : "false")
            .Attribute("data-cfx-pin-on-select", options.Tooltip.PinOnSelect ? "true" : "false")
            .Attribute("data-cfx-tooltip-mode", options.Tooltip.Mode == HtmlChartTooltipMode.Auto ? "auto" : options.Tooltip.Mode == HtmlChartTooltipMode.Single ? "single" : "shared-x")
            .Attribute("data-cfx-tooltip-range", options.Tooltip.Range.SerializedKind)
            .Attribute("data-cfx-tooltip-distance", options.Tooltip.Range.CssPixels?.ToString("R", CultureInfo.InvariantCulture))
            .Attribute("data-cfx-tooltip-delay", options.Tooltip.DelayMilliseconds.ToString(CultureInfo.InvariantCulture))
            .Attribute("data-cfx-tooltip-template", options.Tooltip.Template)
            .Attribute("data-cfx-tooltip-anchor", options.Tooltip.Position.Anchor.ToString().ToLowerInvariant())
            .Attribute("data-cfx-tooltip-placements", options.Tooltip.Position.SerializedPlacements)
            .Attribute("data-cfx-tooltip-gap", options.Tooltip.Position.Gap.ToString("R", CultureInfo.InvariantCulture))
            .Attribute("data-cfx-tooltip-offset-x", options.Tooltip.Position.OffsetX.ToString("R", CultureInfo.InvariantCulture))
            .Attribute("data-cfx-tooltip-offset-y", options.Tooltip.Position.OffsetY.ToString("R", CultureInfo.InvariantCulture))
            .Attribute("data-cfx-crosshair-label", options.Crosshair.ShowLabel ? "true" : "false")
            .Attribute("data-cfx-crosshair-styled", options.Crosshair.HasLineOverrides ? "true" : null)
            .Attribute("data-cfx-drill", source.Drilldown?.Attribute)
            .Attribute("style", "--cfx-intrinsic-width:" + source.IntrinsicWidth.ToString(CultureInfo.InvariantCulture)
                + "px;--cfx-native-width:" + source.Context.Layout.Size.Width.ToString(CultureInfo.InvariantCulture)
                + "px;--cfx-native-height:" + source.Context.Layout.Size.Height.ToString(CultureInfo.InvariantCulture)
                + "px" + source.ThemeTokens + CrosshairInteractionTokens(options.Crosshair));
        WriteHighlightOptions(writer, options.Highlight);
        writer.EndStartElement().Line();
        if (scenarioControls) {
            writer.RawTrusted(BuildScenarioControls(options));
            writer.RawTrusted(BuildScenarioPanel(options));
        }

        writer.StartElement("div").Attribute("class", "cfx-frame").EndStartElement().Line()
            .StartElement("div").Attribute("class", "cfx-stage").EndStartElement().Line()
            .RawTrusted(drawing).Line()
            .StartElement("div").Attribute("class", "cfx-brush-box").BooleanAttribute("hidden").EndStartElement().EndElement().Line()
            .StartElement("div").Attribute("class", "cfx-crosshair").BooleanAttribute("hidden").EndStartElement().Line()
            .StartElement("span").Attribute("class", "cfx-crosshair__line cfx-crosshair__line--x").EndStartElement().EndElement()
            .StartElement("span").Attribute("class", "cfx-crosshair__line cfx-crosshair__line--y").EndStartElement().EndElement()
            .StartElement("span").Attribute("class", "cfx-crosshair__label").Attribute("data-cfx-crosshair-label", "true").EndStartElement().EndElement()
            .EndElement().Line()
            .RawTrusted(BuildRevealLayer(options))
            .EndElement().Line()
            .RawTrusted(BuildResetControl(options));
        // The toolbar follows the plot in focus order and floats over the frame's top-right corner.
        var toolbar = BuildToolbar(options);
        if (toolbar.Length > 0) {
            writer.StartElement("div").Attribute("class", "cfx-toolbar")
                .Attribute("aria-label", options.Localization[HtmlChartText.ChartControls]).EndStartElement()
                .RawTrusted(toolbar)
                .EndElement().Line();
        }

        writer.RawTrusted(source.NativeNavigation)
            .RawTrusted(source.HierarchyNavigation)
            .RawTrusted(BuildCompareTray(options))
            .EndElement().Line()
            .StartElement("div").Attribute("class", "cfx-tooltip").Attribute("data-cfx-pinned-label", options.Localization[HtmlChartText.Pinned])
            .Attribute("role", "status").Attribute("aria-live", "polite").BooleanAttribute("hidden").EndStartElement().EndElement().Line();
        HtmlChartSection? narrowSection = null;
        if (source.PrepareNarrow != null) {
            narrowSection = source.PrepareNarrow();
            writer.StartElement("template").Attribute("data-cfx-adaptive-narrow", "true").EndStartElement()
                .RawTrusted(narrowSection.Html)
                .EndElement().Line();
        }
        if (source.Drilldown != null) writer.RawTrusted(source.Drilldown.Templates);
        // Keep the root's records last so transition capture can distinguish identical child records.
        var fontPayloads = !source.Narrow ? HtmlCapturedFontAssets.Write(writer, emission.Fonts, narrowSection?.WideEmission?.Fonts) : null;
        writer.EndElement();
        return new HtmlChartSection(writer.Build(), prepared, narrowSection?.PreparedVisual, svgOptions, emission, narrowSection?.WideEmission, fontPayloads) {
            AutoThemeStyleSheet = CombineAutoThemeStyleSheets(source.AutoTheme?.StyleSheet, source.Drilldown),
            DrilldownAssets = source.Drilldown?.Assets ?? default,
            UsesFrameAlignment = options.FrameAlignment != HtmlChartFrameAlignment.Center || source.Drilldown?.UsesFrameAlignment == true
        };
    }

}
