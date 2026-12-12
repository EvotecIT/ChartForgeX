using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Primitives;
using PowerForge.Fluent;

namespace ChartForgeX.VisualBlocks;

/// <summary>A static week in caller-supplied wall time. The first date determines the weekday order.</summary>
[Fluent]
public sealed class WeekCalendarBlock : FactualVisualBlock<WeekCalendarBlock> {
    private readonly List<WeekCalendarEvent> _events = new();
    private DateTime[] _days;
    private WeekCalendarBlock(DateTime firstDay) {
        if (firstDay.Date > DateTime.MaxValue.Date.AddDays(-7)) throw new ArgumentOutOfRangeException(nameof(firstDay));
        FirstDay = firstDay.Date;
        _days = Week().ToArray();
        Options.Size = new ChartSize(960, 540);
    }

    /// <summary>Starts a seven-day view on the supplied date. No machine clock or time zone is consulted.</summary>
    public static WeekCalendarBlock Create(DateTime firstDay) => new(firstDay);
    /// <summary>First date of the week, including when that weekday is hidden.</summary>
    public DateTime FirstDay { get; }
    /// <summary>Visible dates in chronological order.</summary>
    public IReadOnlyList<DateTime> Days => Array.AsReadOnly(_days);
    /// <summary>Events in input order.</summary>
    public IReadOnlyList<WeekCalendarEvent> Events => _events.AsReadOnly();
    /// <summary>Culture for weekday labels. Defaults to the invariant culture.</summary>
    public CultureInfo Culture { get; set; } = CultureInfo.InvariantCulture;
    /// <summary>Draw a marker only if the supplied wall time is visible.</summary>
    public DateTime? CurrentTime { get; set; }
    internal double StartHour { get; private set; } = 8;
    internal double EndHour { get; private set; } = 18;
    internal (double Start, double End, DayOfWeek[] Days)? Work { get; private set; }

    private IEnumerable<DateTime> Week() => Enumerable.Range(0, 7).Select(i => FirstDay.AddDays(i));

    /// <summary>Show only the selected weekdays, in week order.</summary>
    public WeekCalendarBlock VisibleDays(params DayOfWeek[] days) {
        if (days == null) throw new ArgumentNullException(nameof(days));
        var dates = Week().Where(day => days.Contains(day.DayOfWeek)).ToArray();
        if (dates.Length == 0 || dates.Length != days.Length) throw new ArgumentException("Select distinct weekdays.", nameof(days));
        _days = dates;
        return this;
    }

    /// <summary>Set the visible daily interval in whole minutes, ending at or before 24:00.</summary>
    public WeekCalendarBlock VisibleHours(TimeSpan start, TimeSpan end) {
        CheckHours(start, end);
        StartHour = start.TotalHours;
        EndHour = end.TotalHours;
        return this;
    }

    /// <summary>Shade hours outside the working interval. The default work week runs Monday through Friday.</summary>
    public WeekCalendarBlock WorkingHours(TimeSpan start, TimeSpan end, params DayOfWeek[] days) {
        CheckHours(start, end);
        if (days == null) throw new ArgumentNullException(nameof(days));
        if (days.Length == 0) days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        if (days.Any(day => (uint)day > 6) || days.Distinct().Count() != days.Length)
            throw new ArgumentException("Select distinct weekdays.", nameof(days));
        Work = (start.TotalHours, end.TotalHours, days.ToArray());
        return this;
    }

    private static void CheckHours(TimeSpan start, TimeSpan end) {
        if (start < TimeSpan.Zero || start >= TimeSpan.FromDays(1) || start.Ticks % TimeSpan.TicksPerMinute != 0)
            throw new ArgumentOutOfRangeException(nameof(start));
        if (end <= start || end > TimeSpan.FromDays(1) || end.Ticks % TimeSpan.TicksPerMinute != 0)
            throw new ArgumentOutOfRangeException(nameof(end));
    }

    /// <summary>Add a timed event. Convert both endpoints to the display zone before calling.</summary>
    public WeekCalendarBlock AddEvent(string title, DateTime start, DateTime end, Tone? tone = null, ChartColor? color = null, bool outlined = false) =>
        Add(new WeekCalendarEvent(title, start, end, false, tone ?? Tone.Info, color, outlined));

    /// <summary>Add a date span. The end date is exclusive and defaults to the following day.</summary>
    public WeekCalendarBlock AddAllDayEvent(string title, DateTime start, DateTime? endExclusive = null, Tone? tone = null, ChartColor? color = null, bool outlined = false) =>
        Add(new WeekCalendarEvent(title, start.Date, endExclusive?.Date ?? start.Date.AddDays(1), true, tone ?? Tone.Info, color, outlined));

    private WeekCalendarBlock Add(WeekCalendarEvent item) {
        _events.Add(item);
        return this;
    }
}

/// <summary>One event before clipping to the selected dates and hours.</summary>
public sealed class WeekCalendarEvent {
    internal WeekCalendarEvent(string title, DateTime start, DateTime end, bool allDay, Tone tone, ChartColor? color, bool outlined) {
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Give the event a title.", nameof(title));
        if (end <= start) throw new ArgumentOutOfRangeException(nameof(end), "End must follow start.");
        Title = title;
        Start = start;
        End = end;
        AllDay = allDay;
        Tone = tone;
        Color = color;
        Outlined = outlined;
    }
    internal string Description {
        get {
            var format = AllDay ? "yyyy-MM-dd" :
                Start.Ticks % TimeSpan.TicksPerMinute == 0 && End.Ticks % TimeSpan.TicksPerMinute == 0
                    ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd HH:mm:ss.FFFFFFF";
            var last = AllDay ? End.AddDays(-1) : End;
            return Title + " · " + Start.ToString(format, CultureInfo.InvariantCulture)
                + (last == Start ? "" : " – " + last.ToString(format, CultureInfo.InvariantCulture));
        }
    }

    /// <summary>Full event label.</summary>
    public string Title { get; }
    /// <summary>Inclusive start.</summary>
    public DateTime Start { get; }
    /// <summary>Exclusive end.</summary>
    public DateTime End { get; }
    /// <summary>Whether the event occupies the date strip.</summary>
    public bool AllDay { get; }
    /// <summary>Semantic colour role.</summary>
    public Tone Tone { get; }
    /// <summary>Optional explicit stripe colour.</summary>
    public ChartColor? Color { get; }
    /// <summary>Use an outline instead of a solid stripe.</summary>
    public bool Outlined { get; }
}
