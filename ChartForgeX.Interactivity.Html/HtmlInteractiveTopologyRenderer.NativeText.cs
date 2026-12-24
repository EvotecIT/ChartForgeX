using ChartForgeX.Html;
using ChartForgeX.Rendering;
using ChartForgeX.Topology;

namespace ChartForgeX.Interactivity.Html;

public sealed partial class HtmlInteractiveTopologyRenderer {
    // Topology reports use Automatic; caller-owned presentation callbacks retain their own SVG.
    internal static string AutomaticText(PreparedTopology prepared) => Text(prepared, HtmlChartTextPresentation.Automatic, false);

    private static string Text(PreparedTopology prepared, HtmlChartTextPresentation presentation, bool followsPage) {
        var emission = prepared.Visual.ExportSvgEmission(HtmlCapturedFontAssets.Apply(prepared.Visual.DefaultSvgOptions, presentation, followsPage));
        var writer = new HtmlMarkupWriter(); writer.RawTrusted(emission.Svg);
        HtmlCapturedFontAssets.Write(writer, emission.Fonts);
        return writer.Build();
    }
}
