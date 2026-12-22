using System;
using System.Globalization;
using System.Linq;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Rendering;
using PowerForge.Fluent;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Opts schedule items into browser editing with the pointer or the keyboard. Gantt lane items and state timeline segments can
/// be added, moved, resized, regrouped and deleted; classic Gantt tasks and milestones can be moved, resized and deleted.
/// Every proposed edit is offered to the host first (the cancelable <c>cfxscheduleedit</c> event and an optional validator),
/// and the accepted state is exported as JSON that <see cref="HtmlScheduleEditState"/> applies back to the chart for SVG, PNG
/// and HTML rendering. Off by default; static output never carries editing.
/// </summary>
[Fluent]
public sealed partial class HtmlChartScheduleEditingOptions {
    private HtmlChartScheduleEditingTargets _targets = HtmlChartScheduleEditingTargets.All;
    private double _snapMinutes = 15;
    private double _newItemMinutes = 60;

    /// <summary>Gets or sets whether schedule items are editable. Default: false.</summary>
    public bool Enabled { get; set; }

    /// <summary>Gets or sets which kinds of schedule items are editable. Default: all of them. Other items stay read-only.</summary>
    public HtmlChartScheduleEditingTargets Targets {
        get => _targets;
        set { if ((value & ~HtmlChartScheduleEditingTargets.All) != 0) throw new ArgumentOutOfRangeException(nameof(value)); _targets = value; }
    }

    /// <summary>Gets or sets whether new items can be added (double-click an empty lane, or Insert on a focused item).
    /// Classic Gantt tasks own their row, so tasks are never added in the browser. Default: true.</summary>
    public bool AllowAdd { get; set; } = true;

    /// <summary>Gets or sets whether items can move in time. Default: true.</summary>
    public bool AllowMove { get; set; } = true;

    /// <summary>Gets or sets whether item starts and ends can be resized. Default: true.</summary>
    public bool AllowResize { get; set; } = true;

    /// <summary>Gets or sets whether items can move to another lane of the same kind. Classic Gantt tasks keep their row. Default: true.</summary>
    public bool AllowRegroup { get; set; } = true;

    /// <summary>Gets or sets whether items can be deleted. Default: true.</summary>
    public bool AllowDelete { get; set; } = true;

    /// <summary>Gets or sets the snapping and keyboard step, in minutes. Default: 15. On a numeric Gantt axis one unit counts as one day, so 1440 steps by one unit.</summary>
    public double SnapMinutes {
        get => _snapMinutes;
        set { if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0 || value > 525600) throw new ArgumentOutOfRangeException(nameof(value)); _snapMinutes = value; }
    }

    /// <summary>Gets or sets the length of an added item, in minutes. Default: 60.</summary>
    public double NewItemMinutes {
        get => _newItemMinutes;
        set { if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0 || value > 525600) throw new ArgumentOutOfRangeException(nameof(value)); _newItemMinutes = value; }
    }

    /// <summary>Gets or sets the category key of added items, or null to use the first registered state category.</summary>
    public string? NewItemCategory { get; set; }

    /// <summary>Whether a chart has rows that some editing options would accept.</summary>
    internal static bool HasEditableRows(Chart chart) => chart.Series.Any(series => Target(series) != HtmlChartScheduleEditingTargets.None);

    private bool Edits(ChartSeries series) => (Targets & Target(series)) != 0;

    private static HtmlChartScheduleEditingTargets Target(ChartSeries series) => series.Kind switch {
        ChartSeriesKind.GanttLane => HtmlChartScheduleEditingTargets.GanttLanes,
        ChartSeriesKind.StateTimeline => HtmlChartScheduleEditingTargets.StateTimelines,
        ChartSeriesKind.Gantt when series.GanttItems.Count == 1 && !series.GanttItems[0].IsVerticalMarker => HtmlChartScheduleEditingTargets.GanttTasks,
        _ => HtmlChartScheduleEditingTargets.None
    };

    /// <summary>The editable kinds as attribute tokens; the stylesheet shows the grab cursor on these only.</summary>
    internal string? TargetTokens => !Enabled ? null : string.Join(" ", new[] { HtmlChartScheduleEditingTargets.GanttLanes,
        HtmlChartScheduleEditingTargets.GanttTasks, HtmlChartScheduleEditingTargets.StateTimelines }.Where(target => (Targets & target) != 0));

    internal string? ToJson() {
        if (!Enabled) return null;
        var json = new StringBuilder("{");
        void Flag(string name, bool value) => json.Append('"').Append(name).Append("\":").Append(value ? "true" : "false").Append(',');
        Flag("add", AllowAdd); Flag("move", AllowMove); Flag("resize", AllowResize); Flag("regroup", AllowRegroup); Flag("delete", AllowDelete);
        json.Append("\"snapMinutes\":").Append(SnapMinutes.ToString("R", CultureInfo.InvariantCulture))
            .Append(",\"newItemMinutes\":").Append(NewItemMinutes.ToString("R", CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(NewItemCategory)) json.Append(",\"category\":").Append(HtmlJsonString.Encode(NewItemCategory!));
        return json.Append('}').ToString();
    }

    internal bool Supports(Chart chart) {
        var axis = chart.Options.XAxis;
        return Enabled && !axis.Reversed && axis.Scale is ChartScaleKind.Linear or ChartScaleKind.Time &&
            axis.TimeSessions == null && axis.TimeSpacing == null && chart.Series.Any(Edits);
    }
}
