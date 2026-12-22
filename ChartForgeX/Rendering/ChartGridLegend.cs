using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

/// <summary>Collects the legend entries of several charts into one legend, without repeating those that read the same.</summary>
internal sealed class ChartGridLegend {
    private static readonly ChartGridLegend None = new(Array.Empty<Shared>());
    private readonly HashSet<int> _panels;

    private ChartGridLegend(IReadOnlyList<Shared> entries, ChartGrid? ownThemes = null) {
        Entries = entries.Select((item, index) => {
            var id = "shared-" + index.ToString(CultureInfo.InvariantCulture);
            if (ownThemes == null) return item.Entry.ForSharedLegend(id);
            var options = ownThemes.Charts[item.Members[0].Panel].Options;
            return item.Entry.ForSharedLegend(id, PanelContext(ownThemes.Charts[item.Members[0].Panel], options.ThemeMode), new VisualSceneColorScope(options.SvgColorVariables));
        }).ToArray();
        _panels = new HashSet<int>(entries.SelectMany(item => item.Members).Select(member => member.Panel));
    }

    internal IReadOnlyList<VisualLegendEntry> Entries { get; }

    /// <summary>Whether the shared legend names this panel's marks, so the panel doesn't repeat them.</summary>
    internal bool Covers(int panel) => _panels.Contains(panel);

    internal static ChartGridLegend Create(ChartGrid grid, VisualRenderContext context, bool show) =>
        show ? Create(grid, context.Theme, context.ThemeMode) : None;

    internal static ChartGridLegend Create(ChartGrid grid, VisualTheme theme, ThemeMode mode) => !grid.SharedLegend ? None
        : new ChartGridLegend(Merge(grid.Charts, chart => grid.UsePanelThemes ? PanelContext(chart, chart.Options.ThemeMode) : Context(chart, theme, mode),
            ownColors: grid.UsePanelThemes), grid.UsePanelThemes ? grid : null);

    /// <summary>The context a chart's own keys are drawn in.</summary>
    internal static VisualRenderContext PanelContext(Chart chart, ThemeMode mode) => Context(chart, chart.Options.Theme, mode);

    private static VisualRenderContext Context(Chart chart, VisualTheme theme, ThemeMode mode) =>
        new(new VisualLayoutOptions(new VisualSize(chart.Options.Size.Width, chart.Options.Size.Height)), theme, mode);

    /// <summary>
    /// Merges the charts' entries in panel order. Where charts in <see cref="ThemeMode.Auto"/> follow the viewer, their keys must match in both modes.
    /// </summary>
    internal static IReadOnlyList<Shared> Merge(IReadOnlyList<Chart> charts, Func<Chart, VisualRenderContext> contextOf, Func<Chart, bool>? include = null, bool followsViewer = false, bool ownColors = true) {
        var result = new List<Shared>();
        var seen = new Dictionary<(string Label, ChartSeriesState State, bool Custom, string Key), Shared>();
        for (var panel = 0; panel < charts.Count; panel++) {
            var chart = charts[panel];
            if (chart.Options.HostOwnsFrame || !SharesLegend(chart) || include?.Invoke(chart) == false) continue;
            foreach (var (entry, light, dark) in PanelKeys(chart, contextOf(chart), followsViewer, ownColors ? chart.Options.SvgColorVariables : null)) {
                // An authored item stands for no series, so it can't take over a button that does.
                var key = (entry.Label, entry.StateRole, entry.IsCustom, light.Svg + dark?.Svg);
                if (!seen.TryGetValue(key, out var shared)) { seen.Add(key, shared = new Shared(entry, light, dark)); result.Add(shared); }
                shared.Members.Add((panel, entry.Id));
            }
        }
        return result;
    }

    /// <summary>
    /// Identifies everything a chart's legend shows, in order, so a page can tell whether a replaced chart still matches a shared legend.
    /// Null when the chart has no legend to share, or when its entries come from callbacks or single points: preparation formats
    /// those once, and a callback may answer differently the next time.
    /// </summary>
    internal static string? Fingerprint(Chart chart) {
        if (chart.Options.HostOwnsFrame || !SharesLegend(chart) || !NamesSeries(chart) || OnSide(chart)) return null;
        var text = new StringBuilder();
        foreach (var (entry, light, dark) in PanelKeys(chart, PanelContext(chart, chart.Options.ThemeMode), followsViewer: true, chart.Options.SvgColorVariables))
            foreach (var part in new[] { entry.Id, entry.Label, entry.StateRole.ToString(), light.Svg, dark?.Svg ?? "" })
                text.Append(part.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(part);
        return text.Length == 0 ? null : AutoThemeStyle.Hash(text.ToString());
    }

    /// <summary>Whether the legend stands beside the plot. Moving it would leave a wide empty column, so dashboards leave it there.</summary>
    internal static bool OnSide(Chart chart) => chart.Options.Legend.Position is ChartLegendPosition.Left or ChartLegendPosition.Right;

    private static bool NamesSeries(Chart chart) => !chart.Options.Legend.ShowPoints && chart.Options.Legend.ItemFormatter == null && chart.Series[0].Kind != ChartSeriesKind.PolarArea
        && VisualChartCompiler.Family(chart) is VisualChartFamily.Cartesian or VisualChartFamily.NumericRadial or VisualChartFamily.Polar;

    // Each entry with its key, and the dark one where the chart follows the viewer and draws it differently. A page that maps
    // a chart's colours decides both modes itself.
    private static IEnumerable<(VisualLegendEntry Entry, Key Light, Key? Dark)> PanelKeys(Chart chart, VisualRenderContext context, bool followsViewer, SvgColorVariables? colors) {
        var own = PanelEntries(chart, context.Theme.Resolve(context.ThemeMode));
        // Values describe one panel's marks, so such a legend stays beside them.
        if (own.Any(entry => !string.IsNullOrEmpty(entry.Value))) yield break;
        var dark = followsViewer && chart.Options.ThemeMode == ThemeMode.Auto && chart.Options.SvgColorVariables == null ? PanelContext(chart, ThemeMode.Dark) : null;
        var darkOwn = dark == null ? own : PanelEntries(chart, dark.Theme.Resolve(dark.ThemeMode));
        for (var index = 0; index < own.Count; index++) {
            var light = new Key(own[index], context, colors); var other = dark == null ? null : new Key(darkOwn[index], dark, colors);
            yield return (own[index], light, other?.Svg == light.Svg ? null : other);
        }
    }

    private static IReadOnlyList<VisualLegendEntry> PanelEntries(Chart chart, VisualThemeColors colors) =>
        VisualChartCompiler.LegendEntries(VisualChartCompiler.Family(chart), chart, colors);

    // Zero entries leaves only the scales a legend would draw; those belong to one panel. Two is where a legend appears by itself.
    private static bool SharesLegend(Chart chart) => chart.Series.Count > 0
        && !ChartLegendVisibility.ForPreparedContent(chart, 0) && ChartLegendVisibility.ForPreparedContent(chart, 2);

    // The drawing itself tells keys apart, so any shape, size, dash, pattern or opacity an author chooses counts.
    private static string KeySvg(VisualLegendEntry entry, VisualRenderContext context, SvgColorVariables? colors) {
        var bounds = new ChartRect(0, 0, VisualFrameLayout.KeyWidth(entry), VisualFrameLayout.KeyHeight(entry));
        var builder = new VisualSceneBuilder(new VisualSize(bounds.Width, bounds.Height), new FontSpec());
        VisualFrameLayout.DrawKey(builder, entry.ForSharedLegend("key"), bounds, context);
        return VisualSceneSvgRenderer.Render(builder.Build(), options: colors == null ? null : new VisualSvgOptions(colorVariables: colors));
    }

    /// <summary>One entry of the shared legend and the panel entries it stands for.</summary>
    internal sealed class Shared {
        internal Shared(VisualLegendEntry entry, Key light, Key? dark) { Entry = entry; Light = light; Dark = dark; }
        internal VisualLegendEntry Entry { get; }
        /// <summary>The key as the panel draws it.</summary>
        internal Key Light { get; }
        /// <summary>The key a viewer in dark mode sees, where it differs.</summary>
        internal Key? Dark { get; }
        internal List<(int Panel, string Id)> Members { get; } = new();
    }

    /// <summary>An entry's key as a drawing of its own, with the colour of its marks.</summary>
    internal sealed class Key {
        internal Key(VisualLegendEntry entry, VisualRenderContext context, SvgColorVariables? colors) {
            Svg = KeySvg(entry, context, colors);
            var literal = entry.Color.ToCss();
            var mapped = colors == null ? null : Regex.Match(Svg, "\"(var\\(--[^\"]*, " + Regex.Escape(literal) + "\\))\"");
            Color = mapped is { Success: true } ? mapped.Groups[1].Value : literal;
        }
        /// <summary>The CSS colour of the entry's marks as the key writes it, through the page's variable where one is mapped.</summary>
        internal string Color { get; }
        internal string Svg { get; }
    }
}
