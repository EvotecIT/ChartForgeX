using System;
using System.Globalization;
using System.Linq;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Rendering;
using PowerForge.Fluent;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Opts Gantt lane items into browser editing: add, move, resize, regroup and delete with the pointer or the keyboard.
/// Every proposed edit is offered to the host first (the cancelable <c>cfxscheduleedit</c> event and an optional validator),
/// and the accepted state is exported as JSON that <see cref="HtmlScheduleEditState"/> applies back to the chart for SVG, PNG
/// and HTML rendering. Off by default; static output never carries editing.
/// </summary>
[Fluent]
public sealed class HtmlChartScheduleEditingOptions {
    private double _snapMinutes = 15;
    private double _newItemMinutes = 60;

    /// <summary>Gets or sets whether Gantt lane items are editable. Default: false.</summary>
    public bool Enabled { get; set; }

    /// <summary>Gets or sets whether new items can be added (double-click an empty lane, or Insert on a focused item). Default: true.</summary>
    public bool AllowAdd { get; set; } = true;

    /// <summary>Gets or sets whether items can move in time. Default: true.</summary>
    public bool AllowMove { get; set; } = true;

    /// <summary>Gets or sets whether item starts and ends can be resized. Default: true.</summary>
    public bool AllowResize { get; set; } = true;

    /// <summary>Gets or sets whether items can move to another lane. Default: true.</summary>
    public bool AllowRegroup { get; set; } = true;

    /// <summary>Gets or sets whether items can be deleted. Default: true.</summary>
    public bool AllowDelete { get; set; } = true;

    /// <summary>Gets or sets the snapping and keyboard step, in minutes. Default: 15.</summary>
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
            axis.TimeSessions == null && axis.TimeSpacing == null && chart.Series.Any(series => series.Kind == ChartSeriesKind.GanttLane);
    }

    // SVG describes the drawing. Preserve exact source values and lanes even when their marks or captions aren't painted.
    internal static string SourceJson(Chart chart, PreparedVisual drawing, string? newItemCategory = null) {
        var lanes = chart.Series.Where(series => series.Kind == ChartSeriesKind.GanttLane).ToArray();
        // The categories the drawing uses, and the one new items take, so an item added in the editor looks like the drawn ones.
        var categories = ChartStateCategories.Effective(chart, chart.Options.ResolvedTheme.Colors, newItemCategory);
        var category = chart.Options.StateTimeline.Categories.FirstOrDefault()?.Key
            ?? lanes.SelectMany(lane => lane.GanttLaneItems).Select(item => item.Category).FirstOrDefault() ?? "planned";
        var json = new StringBuilder("{\"category\":").Append(HtmlJsonString.Encode(category))
            .Append(",\"zone\":").Append(HtmlJsonString.Encode(chart.Options.XAxis.TimeZone?.Id ?? "UTC"))
            .Append(",\"ongoing\":").Append(HtmlJsonString.Encode(chart.Options.Labels.Ongoing))
            .Append(",\"soFar\":").Append(HtmlJsonString.Encode(chart.Options.Labels.SoFar))
            .Append(",\"now\":").Append(FormatNumber(chart.Options.Gantt.Today))
            .Append(",\"fallback\":").Append(HtmlJsonString.Encode(chart.Options.ResolvedTheme.MutedText.ToCss()))
            .Append(",\"barRadius\":").Append(FormatNumber(ChartGanttLaneModel.BarRadius))
            .Append(",\"outlineWidth\":").Append(FormatNumber(ChartStateMark.OutlineWidth))
            .Append(",\"outlineDash\":").Append(HtmlJsonString.Encode(FormatNumber(ChartStateMark.OutlineDash) + " " + FormatNumber(ChartStateMark.OutlineGap)))
            .Append(",\"hatchSpacing\":").Append(FormatNumber(ChartStateCategoryLegend.HatchSpacing))
            .Append(",\"hatchWidth\":").Append(FormatNumber(ChartStateMark.PatternLineWidth))
            .Append(",\"categories\":[");
        var backdrop = ChartStateMark.Backdrop(chart);
        for (var index = 0; index < categories.Count; index++) {
            if (index > 0) json.Append(',');
            var state = categories[index];
            var mark = ChartStateMark.For(state, backdrop);
            json.Append("{\"key\":").Append(HtmlJsonString.Encode(state.Key)).Append(",\"label\":").Append(HtmlJsonString.Encode(state.Label))
                .Append(",\"fill\":").Append(HtmlJsonString.Encode(ChartColorMath.WithOpacity(mark.Color, mark.FillOpacity).ToCss()));
            if (mark.Outlined)
                json.Append(",\"outline\":").Append(HtmlJsonString.Encode(ChartColorMath.WithOpacity(mark.Color, mark.OutlineOpacity).ToCss()));
            if (mark.Lines != ChartFillPattern.None) {
                json.Append(",\"hatch\":").Append(HtmlJsonString.Encode(ChartColorMath.WithOpacity(mark.LineColor, ChartStateCategoryLegend.HatchOpacity).ToCss()));
                if (mark.Lines == ChartFillPattern.Crosshatch) json.Append(",\"crossHatch\":true");
            }
            json.Append('}');
        }
        json.Append("],\"lanes\":[");
        for (var i = 0; i < lanes.Length; i++) {
            if (i > 0) json.Append(',');
            var lane = lanes[i];
            json.Append("{\"id\":").Append(HtmlJsonString.Encode(lane.Id.Value))
                .Append(",\"label\":").Append(HtmlJsonString.Encode(lane.Name)).Append(",\"items\":[");
            for (var j = 0; j < lane.GanttLaneItems.Count; j++) {
                if (j > 0) json.Append(',');
                var item = lane.GanttLaneItems[j];
                json.Append("{\"start\":").Append(FormatNumber(item.Start)).Append(",\"end\":").Append(FormatNumber(item.End))
                    .Append(",\"category\":").Append(HtmlJsonString.Encode(item.Category));
                if (item.Label != null) json.Append(",\"label\":").Append(HtmlJsonString.Encode(item.Label));
                json.Append('}');
            }
            json.Append("]}");
        }
        json.Append("],\"rows\":[");
        // Retain allocated rows even when the labels or marks are hidden.
        var rowBounds = drawing.Scene.Regions.Where(region => region.Role == "schedule-lane")
            .ToDictionary(region => region.Id, region => region.Bounds);
        var hasRow = false;
        for (var index = 0; index < chart.Series.Count; index++) {
            if (!rowBounds.TryGetValue("schedule-lane-" + index.ToString(CultureInfo.InvariantCulture), out var row)) continue;
            if (hasRow) json.Append(',');
            hasRow = true;
            json.Append("{\"id\":").Append(HtmlJsonString.Encode(chart.Series[index].Id.Value))
                .Append(",\"top\":").Append(FormatNumber(row.Top)).Append(",\"bottom\":").Append(FormatNumber(row.Bottom)).Append('}');
        }
        return json.Append("]}").ToString();
    }

    private static string FormatNumber(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "null";
}
