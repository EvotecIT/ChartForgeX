using System;
using ChartForgeX.Primitives;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>
    /// Adds a Gantt task with a start date, end date, progress value, and optional dependency.
    /// </summary>
    /// <param name="name">The row label.</param>
    /// <param name="start">The start.</param>
    /// <param name="end">The end, not earlier than <paramref name="start"/>.</param>
    /// <param name="progress">The completed share, from zero to one.</param>
    /// <param name="dependsOn">An optional predecessor already attached to this chart. The relationship retains that handle when rows move.</param>
    /// <param name="color">Optional bar color.</param>
    /// <param name="group">Optional section. Consecutive rows with the same section share one band, named by this text or by the
    /// label of the lane group registered under this ID. Interactive HTML can collapse the section.</param>
    /// <param name="id">Optional stable series identity. When omitted, the chart assigns a local ID.</param>
    /// <returns>The current chart.</returns>
    public Chart AddGanttTask(string name, DateTime start, DateTime end, double progress = 0, ChartSeries? dependsOn = null, ChartColor? color = null,
        string? group = null, ChartSeriesId? id = null) {
        AddGanttRange(name, start.ToOADate(), end.ToOADate(), progress, dependsOn, false, color, group: group, id: id);
        Options.XAxis.UseTimeScaleByDefault();
        return this;
    }

    /// <summary>
    /// Adds a Gantt task with numeric start and end schedule values.
    /// </summary>
    /// <param name="name">The row label.</param>
    /// <param name="start">The start.</param>
    /// <param name="end">The end, not earlier than <paramref name="start"/>.</param>
    /// <param name="progress">The completed share, from zero to one.</param>
    /// <param name="dependsOn">An optional predecessor already attached to this chart. The relationship retains that handle when rows move.</param>
    /// <param name="color">Optional bar color.</param>
    /// <param name="group">Optional section. Consecutive rows with the same section share one band, named by this text or by the
    /// label of the lane group registered under this ID. Interactive HTML can collapse the section.</param>
    /// <param name="id">Optional stable series identity. When omitted, the chart assigns a local ID.</param>
    /// <returns>The current chart.</returns>
    public Chart AddGanttTask(string name, double start, double end, double progress = 0, ChartSeries? dependsOn = null, ChartColor? color = null,
        string? group = null, ChartSeriesId? id = null) =>
        AddGanttRange(name, start, end, progress, dependsOn, false, color, group: group, id: id);

    /// <summary>
    /// Adds a Gantt milestone at the specified date.
    /// </summary>
    /// <param name="name">The row label.</param>
    /// <param name="when">The milestone's position.</param>
    /// <param name="dependsOn">An optional predecessor already attached to this chart. The relationship retains that handle when rows move.</param>
    /// <param name="color">Optional bar color.</param>
    /// <param name="group">Optional section. Consecutive rows with the same section share one band, named by this text or by the
    /// label of the lane group registered under this ID. Interactive HTML can collapse the section.</param>
    /// <param name="id">Optional stable series identity. When omitted, the chart assigns a local ID.</param>
    /// <returns>The current chart.</returns>
    public Chart AddGanttMilestone(string name, DateTime when, ChartSeries? dependsOn = null, ChartColor? color = null,
        string? group = null, ChartSeriesId? id = null) {
        AddGanttRange(name, when.ToOADate(), when.ToOADate(), 1, dependsOn, true, color, group: group, id: id);
        Options.XAxis.UseTimeScaleByDefault();
        return this;
    }

    /// <summary>
    /// Adds a Gantt milestone at the specified numeric schedule value.
    /// </summary>
    /// <param name="name">The row label.</param>
    /// <param name="when">The milestone's position.</param>
    /// <param name="dependsOn">An optional predecessor already attached to this chart. The relationship retains that handle when rows move.</param>
    /// <param name="color">Optional bar color.</param>
    /// <param name="group">Optional section. Consecutive rows with the same section share one band, named by this text or by the
    /// label of the lane group registered under this ID. Interactive HTML can collapse the section.</param>
    /// <param name="id">Optional stable series identity. When omitted, the chart assigns a local ID.</param>
    /// <returns>The current chart.</returns>
    public Chart AddGanttMilestone(string name, double when, ChartSeries? dependsOn = null, ChartColor? color = null,
        string? group = null, ChartSeriesId? id = null) =>
        AddGanttRange(name, when, when, 1, dependsOn, true, color, group: group, id: id);

    private Chart AddGanttRange(string name, double start, double end, double progress, ChartSeries? dependsOn, bool milestone, ChartColor? color,
        bool verticalMarker = false, string? group = null, ChartSeriesId? id = null) {
        ChartGuards.Finite(start, nameof(start));
        ChartGuards.Finite(end, nameof(end));
        ChartGuards.UnitInterval(progress, nameof(progress));
        if (end < start) throw new ArgumentOutOfRangeException(nameof(end), end, "Gantt end must be greater than or equal to start.");
        if (dependsOn != null) { ValidateGanttEndpoint(dependsOn, nameof(dependsOn)); RequireGanttDependencyRows(); }
        var added = ChartSeries.CreateGantt(name, start, end, progress, milestone, color, verticalMarker, group, id);
        AppendSeries(added);
        if (dependsOn != null) AddGanttDependency(dependsOn, added);
        return this;
    }
}
