using System;
using System.Linq;
using ChartForgeX.Accessibility;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Typography;

namespace ChartForgeX.Core;

public sealed partial class ChartGrid : IVisualRenderable {
    /// <summary>Gets the text alternative for the complete chart comparison.</summary>
    public VisualAccessibility Accessibility { get; } = new();

    /// <summary>Prepares all panels once in the supplied fixed viewport and common frame.</summary>
    /// <remarks>Panel spans, column preservation and shared axis bounds configured on the source grid are retained.
    /// The common frame permits panel legends, plot surfaces and cards; a false visibility setting hides that feature
    /// in every panel, while a true setting preserves each chart's own visibility choice. Panel headings, padding
    /// and authored legend positions come from each chart. Common legend limits also cap each panel's model limits.
    /// By default the context also supplies every panel's theme, mode and font. With PanelThemes enabled,
    /// each chart supplies those three values, including its native font-file request; explicit context theme/font
    /// overrides then apply only to the outer frame. Child scenes are translated and clipped directly.</remarks>
    public PreparedVisual Prepare(VisualRenderContext context) {
        if (context == null) throw new ArgumentNullException(nameof(context));
        if (Charts.Count == 0) throw new InvalidOperationException("Chart grids must contain at least one chart.");
        var frame = context.Frame;
        var colors = context.Theme.Resolve(context.ThemeMode);
        TextStyle Heading(TextStyle? explicitStyle, TextStyleOverride modelStyle, double size, ChartColor color, int weight) {
            var font = context.Font; font.Weight = weight;
            return modelStyle.Resolve(explicitStyle ?? new TextStyle { Font = font, FontSize = size, Color = color, Alignment = TitleAlignment ?? context.Theme.TitleAlignment });
        }
        var explicitLegendWeight = frame.HasExplicitLegendWeight;
        frame = new VisualFrame(frame.Title ?? Title, frame.Subtitle ?? Subtitle, frame.ShowLegend, SharedLegend && !frame.HasExplicitLegendPosition ? SharedLegendPosition : frame.LegendPosition,
            frame.ShowSurface, frame.TransparentBackground,
            Heading(frame.TitleStyle, TitleStyle, context.Theme.Typography.TitleSize, colors.Foreground, context.Theme.Typography.TitleWeight),
            Heading(frame.SubtitleStyle, SubtitleStyle, context.Theme.Typography.SubtitleSize, colors.MutedForeground, 400), frame.LegendStyle,
            frame.LegendMaximumRows, frame.LegendMaximumHeightFraction, showCard: frame.ShowCard, legendTitle: frame.LegendTitle) { HasExplicitLegendWeight = explicitLegendWeight };
        var resolved = new VisualRenderContext(context.Layout, context.Theme, context.ThemeMode, frame, context.Font);
        var builder = new VisualSceneBuilder(context.Layout.Size, context.Font) { MinimumTextSize = context.Theme.Typography.MinimumTextSize };
        var shared = ChartGridLegend.Create(this, context, frame.ShowLegend);
        var content = VisualFrameLayout.Build(builder, resolved, shared.Entries);
        var columns = PreserveEmptyColumns ? Columns : Math.Min(Columns, Charts.Count);
        var placements = ChartGridLayout.PlacePanels(this, columns);
        var rows = placements.Max(placement => placement.Row + placement.RowSpan);
        var unitWidth = (content.Width - (columns - 1) * Gap) / columns;
        var unitHeight = (content.Height - (rows - 1) * Gap) / rows;
        if (unitWidth <= 0 || unitHeight <= 0) {
            builder.AddDiagnostic(new VisualDiagnostic("grid.insufficient-space", "The fixed viewport cannot accommodate the configured panel gaps."));
        } else using (builder.PushClip(content)) {
            for (var i = 0; i < Charts.Count; i++) {
                var placement = placements[i]; var chart = Charts[i];
                var cell = new ChartRect(content.Left + placement.Column * (unitWidth + Gap), content.Top + placement.Row * (unitHeight + Gap),
                    unitWidth * placement.ColumnSpan + Gap * (placement.ColumnSpan - 1), unitHeight * placement.RowSpan + Gap * (placement.RowSpan - 1));
                var sourceSize = PanelSize ?? chart.Options.Size;
                var width = cell.Width; var height = cell.Height;
                if (PanelFit == VisualPanelFit.Contain) {
                    var scale = Math.Min(width / sourceSize.Width, height / sourceSize.Height);
                    width = sourceSize.Width * scale; height = sourceSize.Height * scale;
                }
                var x = cell.Left + (cell.Width - width) / 2; var y = cell.Top + (cell.Height - height) / 2;
                var panelId = "panel-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var options = chart.Options;
                var modelFrame = !options.HostOwnsFrame;
                var maximumRows = frame.LegendMaximumRows.HasValue && options.Legend.MaxRows.HasValue
                    ? Math.Min(frame.LegendMaximumRows.Value, options.Legend.MaxRows.Value)
                    : frame.LegendMaximumRows ?? options.Legend.MaxRows;
                var panelTheme = PanelThemes ? options.Theme : context.Theme;
                var panelType = panelTheme.Typography.ForWidth(width);
                var panelFont = PanelThemes ? VisualExportRequest.ChartFont(options) : context.Font;
                panelFont.Weight = panelType.PanelTitleWeight;
                var panelTitle = options.TitleStyle.Resolve(new TextStyle { Font = panelFont, FontSize = panelType.TileLabelSize,
                    Alignment = options.TitleAlignment ?? panelTheme.TitleAlignment,
                    Color = panelTheme.Resolve(PanelThemes ? options.ThemeMode : context.ThemeMode).Foreground });
                var panelFrame = new VisualFrame(options.ShowHeader && modelFrame ? chart.Title : string.Empty,
                    options.ShowHeader && modelFrame ? chart.Subtitle : string.Empty,
                    !frame.ShowLegend || !modelFrame || shared.Covers(i) ? false : options.Legend.HasExplicitVisibility ? options.Legend.Visible : null,
                    options.Legend.PositionIn(panelTheme) ?? ChartLegendPosition.TopLeft,
                    frame.ShowSurface && options.ShowPlotBackground && modelFrame, transparentBackground: true,
                    titleStyle: panelTitle, legendStyle: frame.LegendStyle, legendMaximumRows: maximumRows,
                    legendMaximumHeightFraction: Math.Min(frame.LegendMaximumHeightFraction, options.Legend.MaxHeightFraction),
                    showCard: frame.ShowCard && options.ShowCard && modelFrame, legendTitle: frame.LegendTitle) {
                    HasExplicitLegendWeight = frame.HasExplicitLegendWeight || options.LegendStyle.FontWeight != null
                };
                var padding = options.HostOwnsFrame ? ChartPadding.All(0) : options.Padding;
                var panelPadding = new ChartPadding(Math.Min(padding.Left, width / 4), Math.Min(padding.Top, height / 4),
                    Math.Min(padding.Right, width / 4), Math.Min(padding.Bottom, height / 4));
                var panelContext = new VisualRenderContext(new VisualLayoutOptions(new VisualSize(width, height), panelPadding),
                    PanelThemes ? options.Theme : context.Theme, PanelThemes ? options.ThemeMode : context.ThemeMode,
                    panelFrame, PanelThemes ? VisualExportRequest.ChartFont(options) : context.Font)
                    .WithPixelsOnly(context.PixelsOnly).WithStaticDrawing(context.StaticDrawing);
                var child = chart.Prepare(panelContext);
                builder.AddRegion(new VisualSemanticRegion(panelId, "panel", new ChartRect(x, y, width, height), chart.Title));
                using (builder.PushClip(cell)) builder.Append(child.Scene, x, y, panelId,
                    PanelThemes ? new VisualSceneColorScope(options.SvgColorVariables) : null);
            }
        }
        var accessibility = Accessibility.Clone();
        accessibility.Name ??= string.IsNullOrWhiteSpace(frame.Title) ? Title : frame.Title;
        accessibility.Description ??= string.IsNullOrWhiteSpace(frame.Subtitle) ? Subtitle : frame.Subtitle;
        return new PreparedVisual(builder.Build(), accessibility,
            svgOptions: new VisualSvgOptions(colorVariables: SvgColorVariables));
    }

    /// <summary>Prepares this grid for one script-free SVG export at its authored size.</summary>
    internal PreparedVisual PrepareDrawing() => Prepare(VisualExportRequest.ForGrid(this).Context.WithStaticDrawing(true));
}
