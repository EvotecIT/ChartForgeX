using ChartForgeX.Html;
using ChartForgeX.Core;
using ChartForgeX.Themes;

namespace ChartForgeX.Interactivity.Html;

internal static class HtmlInteractivePage {
    internal static string ChartSurfaceStyle(Chart chart) => SurfaceColors(chart.Options.ResolvedTheme)
        + ";font-family:" + HtmlChartRenderer.CssFontFamily(chart.Options.ResolvedTheme.FontFamily);

    private static string SurfaceColors(ResolvedVisualTheme theme) => "background:" + theme.Background.ToCss() + ";color:" + theme.Text.ToCss();

    /// <summary>
    /// Returns the page surface of a chart's document. For an Auto chart without host colours the colours move from the
    /// inline style into a scoped rule on the body and shell, so they follow the viewer's colour scheme.
    /// </summary>
    internal static (string Style, AutoThemeStyle? Auto) ChartSurface(Chart chart) {
        var auto = AutoThemeStyle.ForHtml(chart.Options.Theme, chart.Options.ThemeMode, chart.Options.SvgColorVariables);
        if (auto == null) return (ChartSurfaceStyle(chart), null);
        string Colors(ThemeMode mode) => SurfaceColors(chart.Options.Theme.ResolvePresentation(mode));
        auto.WithRule("&", Colors).WithRule("& .cfx-shell", Colors);
        return ("font-family:" + HtmlChartRenderer.CssFontFamily(chart.Options.ResolvedTheme.FontFamily), auto);
    }

    internal static HtmlMarkupWriter StartDocument(string title, HtmlAssetReferences? assets = null, string? bodyStyle = null,
        string language = "en", string? direction = null, string? productFontStyle = null, AutoThemeStyle? autoTheme = null, bool useFrameAlignment = false) {
        var writer = new HtmlMarkupWriter();
        writer.Doctype().Line()
            .StartElement("html").Attribute("lang", language).Attribute("dir", direction).EndStartElement().Line()
            .StartElement("head").EndStartElement().Line();
        var pageStyle = "body{" + HtmlSurfacePolish.BrowserTextPolishCss + "}"
            + HtmlSurfacePolish.PrintBodyCss("0", "body{background:transparent!important}.cfx-shell{min-height:auto;padding:0;background:transparent!important}");
        var chartStyle = assets == null
            ? HtmlInteractiveAssets.Style + (useFrameAlignment ? HtmlInteractiveAssets.AlignmentStyle : string.Empty)
            : null;
        HtmlChartRenderer.WriteDocumentHead(writer, title, chartStyle);
        if (assets != null) {
            HtmlInteractiveAssetFiles.WriteStylesheet(writer, assets, HtmlInteractiveAssetFiles.ChartStyle);
            if (useFrameAlignment) HtmlInteractiveAssetFiles.WriteStylesheet(writer, assets, HtmlInteractiveAssetFiles.ChartFrameAlignmentStyle);
        }
        writer.StartElement("style").EndStartElement().RawTrusted(pageStyle).EndElement().Line();
        if (!string.IsNullOrEmpty(productFontStyle))
            writer.StartElement("style").Attribute("data-cfx-product-fonts", "true").EndStartElement()
                .RawTrusted(productFontStyle!).EndElement().Line();

        if (autoTheme != null) writer.RawTrusted(autoTheme.StyleElement).Line();
        writer.EndElement().Line()
            .StartElement("body").Attribute(ChartForgeX.Themes.AutoThemeStyle.ScopeAttribute, autoTheme?.Id)
            .Attribute(AutoThemeStyle.Attribute, autoTheme == null ? null : AutoThemeStyle.AttributeValue)
            .Attribute("style", bodyStyle).EndStartElement().Line();
        return writer;
    }

    internal static void EndDocument(HtmlMarkupWriter writer, string? scriptNonce, HtmlAssetReferences? assets = null,
        HtmlChartRuntime runtime = HtmlChartRuntime.Full,
        ChartForgeX.Interactivity.ChartInteractionFeatures features = ChartForgeX.Interactivity.ChartInteractionFeatures.ReportReview,
        bool adaptive = false, HtmlChartFeatureBundles bundles = HtmlChartFeatureBundles.None,
        HtmlChartFeatureBundles deferred = HtmlChartFeatureBundles.None) {
        if (assets == null) {
            WriteInlineFeatures(writer, scriptNonce, bundles);
            writer.StartElement("script")
                .Attribute("nonce", scriptNonce)
                .EndStartElement()
                .RawTrusted(HtmlInteractiveAssets.ScriptFor(runtime, features, adaptive, (bundles & HtmlChartFeatureBundles.Drilldown) != 0))
                .EndElement();
        } else {
            // The synchronous controller needs lane groups before the chart runtime mounts.
            if ((bundles & HtmlChartFeatureBundles.Schedule) != 0) {
                var index = System.Array.FindIndex(HtmlInteractiveAssets.FeatureBundles, feature => feature.Bundle == HtmlChartFeatureBundles.Schedule);
                HtmlInteractiveAssetFiles.WriteScript(writer, assets, HtmlInteractiveAssetFiles.ChartFeatureScripts[index], scriptNonce);
                bundles &= ~HtmlChartFeatureBundles.Schedule;
            }
            HtmlInteractiveAssetFiles.WriteScript(writer, assets, HtmlInteractiveAssetFiles.ChartScriptFor(runtime, features, adaptive, (bundles & HtmlChartFeatureBundles.Drilldown) != 0), scriptNonce, bundles, deferred);
        }

        writer.Line()
            .EndElement().Line()
            .EndElement();
    }

    /// <summary>Embeds declared feature bundles ahead of the runtime so they are registered before charts mount.</summary>
    internal static void WriteInlineFeatures(HtmlMarkupWriter writer, string? scriptNonce, HtmlChartFeatureBundles bundles) {
        foreach (var bundle in HtmlInteractiveAssets.FeatureBundles) {
            if ((bundles & bundle.Bundle) == 0) continue;
            writer.StartElement("script").Attribute("nonce", scriptNonce).Attribute("data-cfx-feature", bundle.Name).EndStartElement()
                .RawTrusted(HtmlInteractiveAssets.FeatureScript(bundle.Name)).EndElement().Line();
        }
    }
}
