using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

/// <summary>Collects the legend entries of several charts into one legend, without repeating those that read the same.</summary>
internal sealed class ChartGridLegend {
    private static readonly ChartGridLegend None = new(Array.Empty<Shared>());
    private readonly HashSet<int> _panels;

    private ChartGridLegend(IReadOnlyList<Shared> entries) {
        Entries = entries.Select((item, index) => item.Entry.ForSharedLegend("shared-" + index.ToString(CultureInfo.InvariantCulture))).ToArray();
        _panels = new HashSet<int>(entries.SelectMany(item => item.Members).Select(member => member.Panel));
    }

    internal IReadOnlyList<VisualLegendEntry> Entries { get; }

    /// <summary>Whether the shared legend names this panel's marks, so the panel doesn't repeat them.</summary>
    internal bool Covers(int panel) => _panels.Contains(panel);

    internal static ChartGridLegend Create(ChartGrid grid, VisualRenderContext context, bool show) =>
        show ? Create(grid, context.Theme, context.ThemeMode) : None;

    internal static ChartGridLegend Create(ChartGrid grid, VisualTheme theme, ThemeMode mode) => !grid.SharedLegend ? None
        : new ChartGridLegend(Merge(grid.Charts, chart => grid.UsePanelThemes ? chart.Options.Theme.Resolve(chart.Options.ThemeMode) : theme.Resolve(mode)));

    /// <summary>Merges the charts' entries in panel order.</summary>
    internal static IReadOnlyList<Shared> Merge(IReadOnlyList<Chart> charts, Func<Chart, VisualThemeColors> colors, Func<Chart, bool>? include = null) {
        var result = new List<Shared>();
        var seen = new Dictionary<(string Label, ChartColor Color, VisualFrameLayout.LegendGlyph Glyph, ChartFillPattern Pattern, ChartSeriesState State, string Dash), Shared>();
        for (var panel = 0; panel < charts.Count; panel++) {
            var chart = charts[panel];
            if (chart.Options.HostOwnsFrame || !SharesLegend(chart) || include?.Invoke(chart) == false) continue;
            var own = PanelEntries(chart, colors(chart));
            // Values describe one panel's marks, so such a legend stays beside them.
            if (own.Any(entry => !string.IsNullOrEmpty(entry.Value))) continue;
            for (var index = 0; index < own.Count; index++) {
                var entry = own[index]; var dash = Dash(chart, entry);
                var key = (entry.Label, entry.Color, VisualFrameLayout.Glyph(entry), entry.Pattern, entry.StateRole, dash);
                if (!seen.TryGetValue(key, out var shared)) { seen.Add(key, shared = new Shared(entry, dash)); result.Add(shared); }
                shared.Members.Add((panel, index, entry.Id));
            }
        }
        return result;
    }

    internal static IReadOnlyList<VisualLegendEntry> PanelEntries(Chart chart, VisualThemeColors colors) =>
        VisualChartCompiler.LegendEntries(VisualChartCompiler.Family(chart), chart, colors);

    // Zero entries leaves only the scales a legend would draw; those belong to one panel.
    private static bool SharesLegend(Chart chart) => chart.Series.Count > 0 && chart.Options.Legend.Visible
        && !ChartLegendVisibility.ForPreparedContent(chart, 0) && !ChartLegendVisibility.RepeatsRowLabels(chart)
        && !ChartLegendVisibility.UsesDirectSeriesLabels(chart);

    private static string Dash(Chart chart, VisualLegendEntry entry) {
        var series = string.IsNullOrEmpty(entry.SeriesKey) ? null : chart.Series.FirstOrDefault(item => item.InteractionIdentityKey == entry.SeriesKey);
        var dash = entry.KeyDash ?? (series == null ? null : VisualSeriesStroke.Style(series)?.Dash);
        return dash == null ? string.Empty : string.Join(" ", dash.Select(value => value.ToString("R", CultureInfo.InvariantCulture)));
    }

    /// <summary>One entry of the shared legend and the panel entries it stands for.</summary>
    internal sealed class Shared {
        internal Shared(VisualLegendEntry entry, string dash) { Entry = entry; Dash = dash; }
        internal VisualLegendEntry Entry { get; }
        internal string Dash { get; }
        internal List<(int Panel, int Index, string Id)> Members { get; } = new();
    }
}
