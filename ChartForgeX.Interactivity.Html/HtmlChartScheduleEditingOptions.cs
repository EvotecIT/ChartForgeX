using System;
using System.Globalization;
using System.Text;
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
        if (!string.IsNullOrWhiteSpace(NewItemCategory)) json.Append(",\"category\":").Append(HtmlScheduleEditState.Quote(NewItemCategory!));
        return json.Append('}').ToString();
    }
}
