using System;

namespace ChartForgeX.Interactivity.Html;

/// <summary>The kinds of schedule items <see cref="HtmlChartScheduleEditingOptions"/> makes editable.</summary>
[Flags]
public enum HtmlChartScheduleEditingTargets {
    /// <summary>No items.</summary>
    None = 0,
    /// <summary>Gantt lane items (<c>GanttLane</c>).</summary>
    GanttLanes = 1,
    /// <summary>Classic Gantt tasks and milestones (<c>GanttTask</c>, <c>GanttMilestone</c>).</summary>
    GanttTasks = 2,
    /// <summary>State timeline segments (<c>StateTimelineLane</c>).</summary>
    StateTimelines = 4,
    /// <summary>Every editable kind.</summary>
    All = GanttLanes | GanttTasks | StateTimelines
}
