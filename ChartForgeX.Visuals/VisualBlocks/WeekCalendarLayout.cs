using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.VisualBlocks;

// All-day coordinates count visible columns. Timed coordinates count wall hours within one column.
internal sealed class WeekCalendarLayout {
    internal sealed class Span {
        internal readonly WeekCalendarEvent Event;
        internal readonly double Start;
        internal readonly double End;
        internal int Lane;
        internal int Count;
        internal Span(WeekCalendarEvent item, double start, double end) {
            Event = item;
            Start = start;
            End = end;
        }
    }

    internal readonly List<Span> Strip = new();
    internal readonly List<Span>[] Columns;
    internal readonly int Rows;
    internal string Description => string.Join(". ", Strip.Concat(Columns.SelectMany(column => column))
        .Select(span => span.Event).Distinct().Select(item => item.Description));

    internal WeekCalendarLayout(WeekCalendarBlock block) {
        var days = block.Days;
        Columns = days.Select(_ => new List<Span>()).ToArray();
        foreach (var item in block.Events) {
            int first = -1, last = -1;
            for (int i = 0; i < days.Count; i++) {
                var day = days[i];
                if (item.End <= day || item.Start >= day.AddDays(1)) continue;
                if (item.AllDay) {
                    if (first < 0) first = i;
                    last = i;
                } else {
                    var start = Math.Max(block.StartHour, (item.Start - day).TotalHours);
                    var end = Math.Min(block.EndHour, (item.End - day).TotalHours);
                    if (end > start) Columns[i].Add(new Span(item, start, end));
                }
            }
            if (first >= 0) Strip.Add(new Span(item, first, last + 1));
        }
        Rows = Pack(Strip);
        foreach (var column in Columns) Pack(column);
    }

    // Equal starts retain input order. Close a group only once every active lane has ended.
    private static int Pack(List<Span> spans) {
        var ends = new List<double>();
        var ordered = spans.OrderBy(s => s.Start).ToArray();
        int group = 0, maximum = 0;
        double latest = 0;
        for (int i = 0; i < ordered.Length; i++) {
            var span = ordered[i];
            if (span.Start >= latest) {
                for (; group < i; group++) ordered[group].Count = ends.Count;
                ends.Clear();
            }
            latest = Math.Max(latest, span.End);
            int lane = ends.FindIndex(end => end <= span.Start);
            if (lane < 0) {
                lane = ends.Count;
                ends.Add(span.End);
                maximum = Math.Max(maximum, ends.Count);
            } else ends[lane] = span.End;
            span.Lane = lane;
        }
        for (; group < ordered.Length; group++) ordered[group].Count = ends.Count;
        return maximum;
    }
}
