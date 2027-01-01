using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

/// <summary>One colour and ordering owner for the static renderers and their legends.</summary>
internal static class ChartSeriesColours {
    /// <summary>Resolves prepared series paint from canonical context tokens, with explicit paint taking precedence.</summary>
    internal static ChartColor Resolve(Chart chart, int index, VisualThemeColors colors) => Resolve(chart.Series[index], index, colors);

    internal static ChartColor Resolve(ChartSeries series, int index, VisualThemeColors colors) {
        if (series.Color.HasValue) return series.Color.Value;
        return State(series.StateRole, colors, IsOtherSeries(series) ? colors.Other : Palette(series, index, colors));
    }

    /// <summary>A category or series named Other is the remainder: the neutral Other grey, never a categorical hue.</summary>
    internal static bool IsOther(string? name) => name != null && string.Equals(name.Trim(), "Other", StringComparison.OrdinalIgnoreCase);

    /// <summary>A bar series named Other is the remainder segment of its stack or group; other kinds keep their slot.</summary>
    internal static bool IsOtherSeries(ChartSeries series) => series.Kind is ChartSeriesKind.Bar or ChartSeriesKind.HorizontalBar && IsOther(series.Name);

    /// <summary>Whether a part-to-whole point is the authored Other category of its chart's category labels.</summary>
    internal static bool IsOtherCategory(ChartSeries series, int point) {
        if (series.Owner == null || point < 0 || point >= series.RenderPoints.Count || !ChartSeriesKindTraits.IsPieLikeKind(series.Kind)) return false;
        return IsOther(ChartAxisValueFormatter.FindExplicitLabel(series.Owner.Options.XAxis.Labels, series.RenderPoints[point].X));
    }

    internal static ChartColor Palette(ChartSeries series, int index, VisualThemeColors colors, int offset = 0) =>
        colors.CategoricalColor(PaletteIndex(series, index, colors.Palette.Count) + offset);

    /// <summary>Part-to-whole categories retain their own ordinal palette instead of inheriting one series slot.</summary>
    internal static ChartColor CategoryPoint(ChartSeries series, int point, VisualThemeColors colors) =>
        PointOverride(series, point) ?? series.Color ?? State(series.StateRole, colors,
            IsOtherCategory(series, point) ? colors.Other : colors.CategoricalColor(CategorySourceOrdinal(series, point)));

    /// <summary>
    /// The palette ordinal an automatic colour of this paint came from: the category ordinal for part-to-whole and
    /// per-category radial kinds, otherwise the series position. Identity-hashed series return -1 (matched by colour).
    /// The SVG writer takes it modulo the mapped palette and checks the colour, so a wrong guess only falls back.
    /// </summary>
    internal static int SlotOrdinal(ChartSeries series, int point) {
        if (series.Kind is ChartSeriesKind.Pie or ChartSeriesKind.Donut or ChartSeriesKind.PolarArea or ChartSeriesKind.ProgressRing or ChartSeriesKind.LayeredRadial)
            return point >= 0 ? CategorySourceOrdinal(series, point) : -1;
        var owner = series.Owner;
        if (owner == null) return -1;
        // A presentation copy retains its authored owner and identity, while the owner keeps its original handles.
        for (var index = 0; index < owner.Series.Count; index++) if (owner.Series[index].Id == series.Id)
            return PaletteIndex(series, index, owner.Options.Theme.Resolve(owner.Options.ThemeMode).Palette.Count);
        return -1;
    }

    // Filtered Pie/Donut models keep source category palette identity while sparse overrides follow the visible native ordinal.
    private static int CategorySourceOrdinal(ChartSeries series, int point) {
        if (!ChartSeriesKindTraits.IsPieLikeKind(series.Kind) || point < 0) return point;
        if (series.CategoryPaletteOrdinals != null && point < series.CategoryPaletteOrdinals.Length) return series.CategoryPaletteOrdinals[point];
        // Other takes no hue, so the ranked categories keep contiguous palette slots without it.
        // Only slices beside a label called Other need the full lookup, so a long catalogue isn't read for every pair of slices.
        var others = series.Owner?.Options.XAxis.Labels.Where(label => IsOther(label.Text)).ToArray();
        return CategoryRank(series.RenderPoints, point, others is not { Length: > 0 } ? null
            : other => ChartAxisValueFormatter.FindExplicitLabel(others, series.RenderPoints[other].X) != null && IsOtherCategory(series, other));
    }

    internal static int CategoryRank(IReadOnlyList<ChartPoint> points, int point, Func<int, bool>? excluded = null) {
        var rank = 0;
        for (var i = 0; i < points.Count; i++)
            if (excluded?.Invoke(i) != true && (points[i].Y > points[point].Y || points[i].Y.Equals(points[point].Y) && i < point)) rank++;
        return rank;
    }

    /// <summary>The share of white each successive funnel or pyramid stage blends into the series colour (about 12% lightness on a mid-tone).</summary>
    internal const double StageWhiteStep = .24;

    /// <summary>The most white a stage sequence blends in, so the last stage of a long sequence keeps a visible fill.</summary>
    internal const double StageWhiteRange = .6;

    /// <summary>
    /// The share of white a funnel or pyramid stage blends into its automatic series colour, or zero when the stage keeps it:
    /// the first stage, explicit point, series or state paint. The share depends only on the stage order, so light and dark
    /// drawings tint their own series colour by the same amount.
    /// </summary>
    internal static double StageShare(ChartSeries series, int point, int count) =>
        point <= 0 || count < 2 || PointOverride(series, point).HasValue || series.Color.HasValue || series.StateRole != ChartSeriesState.None
            ? 0 : point * Math.Min(StageWhiteStep, StageWhiteRange / (count - 1));

    /// <summary>Ordered stages (funnel, pyramid) share one hue: the automatic series colour, lightened per stage by <see cref="StageShare"/>.</summary>
    internal static ChartColor Stage(ChartSeries series, int point, int count, VisualThemeColors colors) {
        if (PointOverride(series, point) is { } authored) return authored;
        var source = Resolve(series, 0, colors);
        var share = StageShare(series, point, count);
        return share > 0 ? ChartColorMath.Blend(source, ChartColor.White.WithAlpha(source.A), share) : source;
    }
    internal static ChartColor State(ChartSeriesState state, VisualThemeColors colors, ChartColor fallback) {
        if (state == ChartSeriesState.None) return fallback;
        var status = colors.Status;
        return state switch {
            ChartSeriesState.Danger => status.Critical.Fill,
            ChartSeriesState.Warning => status.Medium.Fill,
            ChartSeriesState.Info => status.Info.Fill,
            ChartSeriesState.Neutral => status.Neutral.Fill,
            ChartSeriesState.Success => status.Pass.Fill,
            // Quiet is the healthy state that should recede: its own theme role, not the success green.
            ChartSeriesState.Quiet => colors.Quiet,
            _ => fallback
        };
    }

    internal static ChartColor Point(ChartSeries series, int seriesIndex, int pointIndex, VisualThemeColors colors) =>
        PointOverride(series, pointIndex) ?? Resolve(series, seriesIndex, colors);

    internal static ChartColor Point(ChartSeries series, int pointIndex, VisualThemeColors colors, ChartColor fallback) =>
        PointOverride(series, pointIndex) ?? series.Color ?? State(series.StateRole, colors, fallback);

    internal static ChartColor? PointOverride(ChartSeries series, int pointIndex) =>
        series.PreparedItemStyle(pointIndex)?.Color ?? (pointIndex >= 0 && pointIndex < series.PointColors.Count ? series.PointColors[pointIndex] : null);

    internal static ChartColor Resolve(Chart chart, int index) {
        var series = chart.Series[index]; var t = chart.Options.ResolvedTheme;
        if (series.Color.HasValue) return series.Color.Value;
        return series.StateRole switch {
            ChartSeriesState.Danger => t.Negative,
            ChartSeriesState.Warning => t.Warning,
            ChartSeriesState.Info => t.Info,
            ChartSeriesState.Neutral => t.Neutral,
            ChartSeriesState.Success or ChartSeriesState.Quiet => ChartSeriesKindTraits.UsesOptionalLineMarker(series.Kind) ? t.QuietLine : t.Quiet,
            _ => t.CategoricalColor(PaletteIndex(series, index, t.Palette.Length))
        };
    }

    /// <summary>Series take palette colours in series order, so the first series is always the theme accent.</summary>
    /// <remarks>With <see cref="ChartSeriesColorAssignment.Identity"/>, explicit identities select deterministic palette slots instead:
    /// collisions are resolved in identifier order, independently of drawing order. Membership changes can recolor a
    /// colliding identity; explicit colours and semantic state colours retain their authored meaning.</remarks>
    internal static int PaletteIndex(ChartSeries series, int index, int count) {
        if (series.Owner?.Options.SeriesColorAssignment != ChartSeriesColorAssignment.Identity
            || series.AutomaticIdentityOwner != null || !series.HasIdentity) return index;
        return IdentityPaletteIndex(series, count);
    }

    // Separate, so the ordinary ordinal path above does not allocate these closures for every point.
    private static int IdentityPaletteIndex(ChartSeries series, int count) {
        // FNV-1a over UTF-16 code units is stable across runtimes and platforms, unlike string.GetHashCode().
        uint Hash(ChartSeries candidate) {
            var hash = 2166136261u;
            foreach (var value in candidate.Id.Value) hash = unchecked((hash ^ value) * 16777619u);
            return hash;
        }
        var automatic = series.Owner!.Series.Where(s => !s.Color.HasValue && s.StateRole == ChartSeriesState.None).ToArray();
        var occupied = new HashSet<int>(automatic.Where(s => s.AutomaticIdentityOwner != null || !s.HasIdentity)
            .Select(s => series.Owner.IndexOfSeries(s)));
        foreach (var candidate in automatic.Where(s => s.AutomaticIdentityOwner == null && s.HasIdentity)
            .OrderBy(s => s.Id.Value, System.StringComparer.Ordinal)) {
            var slot = (int)(Hash(candidate) % (uint)count);
            while (!occupied.Add(slot)) slot++;
            if (ReferenceEquals(candidate, series)) return slot;
        }
        return (int)(Hash(series) % (uint)count);
    }
    internal static int Priority(ChartSeriesState role) => role switch {
        ChartSeriesState.Success or ChartSeriesState.Quiet => 0,
        ChartSeriesState.Neutral => 1,
        ChartSeriesState.None => 2,
        ChartSeriesState.Info => 3,
        ChartSeriesState.Warning => 4,
        ChartSeriesState.Danger => 5,
        _ => 2
    };
    internal static IEnumerable<int> DrawingOrder(Chart chart) => Enumerable.Range(0, chart.Series.Count).OrderBy(i => Priority(chart.Series[i].StateRole));
}
