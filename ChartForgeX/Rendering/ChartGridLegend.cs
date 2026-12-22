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
        : new ChartGridLegend(Merge(grid.Charts, chart => grid.UsePanelThemes ? PanelContext(chart, chart.Options.ThemeMode) : Context(chart, theme, mode)));

    /// <summary>The context a chart's own keys are drawn in.</summary>
    internal static VisualRenderContext PanelContext(Chart chart, ThemeMode mode) => Context(chart, chart.Options.Theme, mode);

    private static VisualRenderContext Context(Chart chart, VisualTheme theme, ThemeMode mode) =>
        new(new VisualLayoutOptions(new VisualSize(chart.Options.Size.Width, chart.Options.Size.Height)), theme, mode);

    /// <summary>
    /// Merges the charts' entries in panel order. Where charts in <see cref="ThemeMode.Auto"/> follow the viewer, their keys must match in both modes.
    /// </summary>
    internal static IReadOnlyList<Shared> Merge(IReadOnlyList<Chart> charts, Func<Chart, VisualRenderContext> contextOf, Func<Chart, bool>? include = null, bool followsViewer = false) {
        var result = new List<Shared>();
        var seen = new Dictionary<(string Label, ChartSeriesState State, string Key), Shared>();
        for (var panel = 0; panel < charts.Count; panel++) {
            var chart = charts[panel];
            if (chart.Options.HostOwnsFrame || !SharesLegend(chart) || include?.Invoke(chart) == false) continue;
            var context = contextOf(chart); var own = PanelEntries(chart, context.Theme.Resolve(context.ThemeMode));
            // Values describe one panel's marks, so such a legend stays beside them.
            if (own.Any(entry => !string.IsNullOrEmpty(entry.Value))) continue;
            var dark = !followsViewer ? null : chart.Options.ThemeMode == ThemeMode.Auto ? PanelContext(chart, ThemeMode.Dark) : context;
            var darkOwn = dark == null || ReferenceEquals(dark, context) ? own : PanelEntries(chart, dark.Theme.Resolve(dark.ThemeMode));
            for (var index = 0; index < own.Count; index++) {
                var entry = own[index]; var drawing = KeySvg(entry, context);
                var key = (entry.Label, entry.StateRole, dark == null ? drawing : drawing + KeySvg(darkOwn[index], dark));
                if (!seen.TryGetValue(key, out var shared)) { seen.Add(key, shared = new Shared(entry, drawing)); result.Add(shared); }
                shared.Members.Add((panel, index, entry.Id));
            }
        }
        return result;
    }

    internal static IReadOnlyList<VisualLegendEntry> PanelEntries(Chart chart, VisualThemeColors colors) =>
        VisualChartCompiler.LegendEntries(VisualChartCompiler.Family(chart), chart, colors);

    // Zero entries leaves only the scales a legend would draw; those belong to one panel. Two is where a legend appears by itself.
    private static bool SharesLegend(Chart chart) => chart.Series.Count > 0
        && !ChartLegendVisibility.ForPreparedContent(chart, 0) && ChartLegendVisibility.ForPreparedContent(chart, 2);

    // The drawing itself tells keys apart, so any shape, size, dash, pattern or opacity an author chooses counts.
    private static string KeySvg(VisualLegendEntry entry, VisualRenderContext context) {
        var bounds = new ChartRect(0, 0, VisualFrameLayout.KeyWidth(entry), VisualFrameLayout.KeyHeight(entry));
        var builder = new VisualSceneBuilder(new VisualSize(bounds.Width, bounds.Height), new FontSpec());
        VisualFrameLayout.DrawKey(builder, entry.ForSharedLegend("key"), bounds, context);
        return VisualSceneSvgRenderer.Render(builder.Build());
    }

    /// <summary>One entry of the shared legend and the panel entries it stands for.</summary>
    internal sealed class Shared {
        internal Shared(VisualLegendEntry entry, string keySvg) { Entry = entry; KeySvg = keySvg; }
        internal VisualLegendEntry Entry { get; }
        /// <summary>The key as the panel draws it.</summary>
        internal string KeySvg { get; }
        internal List<(int Panel, int Index, string Id)> Members { get; } = new();
    }
}
