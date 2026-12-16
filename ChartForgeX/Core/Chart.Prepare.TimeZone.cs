using System.Linq;
using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>Prepares a static export that names the zone once, by the axis caption, when the caption is drawn whole;
    /// otherwise each instant keeps it.</summary>
    internal PreparedVisual PrepareNamingTimeZoneOnce(bool staticWidth = false) {
        var axis = Options.XAxis;
        if (axis.Scale != ChartScaleKind.Time || !axis.ShowTimeZone) return PrepareCore(VisualExportRequest.ForChart(this).Context, null, staticWidth: staticWidth);
        var caption = ChartTimeScale.DecorateTitle(this);
        var context = VisualExportRequest.ForChart(this).Context;
        var prepared = PrepareCore(context, null, captionNamesTimeZone: true, staticWidth: staticWidth);
        foreach (var node in prepared.Scene.Nodes)
            if (node is VisualSceneText { Role: "schedule-x-axis-title" or "axis-x-title" } text
                && string.Join(" ", text.Text.Lines.Select(line => line.Text)) == caption) return prepared;
        return PrepareCore(context, null, staticWidth: staticWidth);
    }

    /// <summary>Prepares this chart for one SVG policy at its authored size.</summary>
    internal PreparedVisual PrepareFor(VisualSvgOptions options) => options.CompactMarkup ? PrepareNamingTimeZoneOnce() : PrepareExport();

    private PreparedVisual PrepareExport() => Prepare(VisualExportRequest.ForChart(this).Context);
}
