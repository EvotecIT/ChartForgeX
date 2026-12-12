using System;
using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Svg;
using static ChartForgeX.VisualBlocks.SvgVisualBlockRenderer;

namespace ChartForgeX.VisualBlocks;

internal sealed partial class SvgFactBlockRenderer {
    private static void RenderWeekCalendar(SvgMarkupWriter writer, WeekCalendarBlock block, WeekCalendarLayout layout) {
        var options = block.Options;
        var theme = options.ResolvedTheme;
        var content = VisualBlockRendering.ContentRect(options);
        var days = block.Days;
        double y = content.Y;
        RenderBlockHeading(writer, block, ref y, content.X, content.Width);
        double font = Math.Max(10, theme.DataLabelFontSize);
        double gutter = font * 4;
        double left = content.X + gutter;
        double width = (content.Width - gutter) / days.Count;
        double row = font + 12;
        double strip = y + row + 4;
        double top = strip + layout.Rows * row + 5;
        double bottom = options.Size.Height - options.Padding.Bottom - font / 2;
        double scale = (bottom - top) / (block.EndHour - block.StartHour);
        if (width < 24 || bottom - top < font * 3)
            throw new InvalidOperationException("Increase the calendar size or show fewer days or all-day rows.");
        double Y(double hour) => top + (hour - block.StartHour) * scale;

        void Rect(double x, double y0, double w, double h, ChartColor fill, string role, double radius = 0) {
            if (w <= 0 || h <= 0) return;
            writer.StartElement("rect").Attribute("data-cfx-role", role).Attribute("x", x).Attribute("y", y0)
                .Attribute("width", w).Attribute("height", h).Attribute("rx", Math.Min(radius, Math.Min(w, h) / 2))
                .Attribute("fill", fill.ToCss()).EndEmptyElement().Line();
        }

        for (int i = 0; i < days.Count; i++) {
            double x = left + i * width;
            bool today = block.CurrentTime?.Date == days[i];
            if (today) Rect(x, y, width, bottom - y, theme.Warning.WithAlpha(18), "week-today", 5);
            string label = days[i].ToString(width < font * 4 ? "dd" : "ddd d", block.Culture);
            WriteText(writer, label, x + 2, y + font + 3, width - 4, TextAlignment.Center, theme.Text, theme.FontFamily, font, "700");
            if (block.Work is { } hours && Array.IndexOf(hours.Days, days[i].DayOfWeek) < 0) {
                Rect(x, top, width, bottom - top, theme.MutedText.WithAlpha(18), "week-off-hours");
            } else if (block.Work is { } work) {
                Rect(x, top, width, Math.Min(bottom, Y(work.Start)) - top, theme.MutedText.WithAlpha(18), "week-off-hours");
                double after = Math.Max(top, Y(work.End));
                Rect(x, after, width, bottom - after, theme.MutedText.WithAlpha(18), "week-off-hours");
            }
            Rect(x, top, 1, bottom - top, theme.Grid, "week-divider");
        }
        int step = (int)Math.Ceiling((font + 4) / scale);
        for (int tick = 0; tick <= block.EndHour - block.StartHour; tick++) {
            double hour = block.StartHour + tick;
            Rect(left, Y(hour), content.Width - gutter, 1, theme.Grid, "week-hour");
            if (tick % step == 0)
                WriteText(writer, hour == 24 ? "24:00" : TimeSpan.FromMinutes(Math.Round(hour * 60)).ToString(@"hh\:mm", CultureInfo.InvariantCulture), content.X, Y(hour) + font * .34,
                    gutter - 7, TextAlignment.Right, theme.MutedText, theme.FontFamily, font * .9, "500");
        }

        void Event(WeekCalendarLayout.Span span, DateTime day, double x, double y0, double w, double h) {
            var item = span.Event;
            var color = item.Color ?? VisualBlockRendering.StatusColor(theme, item.Tone);
            writer.StartElement("g").Attribute("data-cfx-role", item.AllDay ? "week-all-day" : "week-event")
                .Attribute("data-cfx-title", item.Title).Attribute("data-cfx-lane", span.Lane)
                .Attribute("data-cfx-lanes", span.Count).Attribute("aria-label", item.Description).EndStartElement().Line();
            double gap = Math.Min(2, w * .08);
            x += gap;
            w -= 2 * gap;
            h -= Math.Min(2, h * .08);
            Rect(x, y0, w, h, color.WithAlpha(38), "week-event-body", 5);
            double stripe = Math.Min(w, 4);
            Rect(x, y0, stripe, h, color, "week-stripe", 2);
            if (item.Outlined && stripe > 2 && h > 4)
                Rect(x + 1, y0 + 1, stripe - 2, h - 2, theme.CardBackground, "week-outline", 1);
            if (w > 16 + font && h >= font + 4) {
                WriteText(writer, item.Title, x + 9, y0 + font + 2, w - 13, TextAlignment.Left, theme.Text, theme.FontFamily, font, "600");
                if (!item.AllDay && h >= font * 2 + 11) {
                    var start = item.Start < day.AddHours(block.StartHour) ? "…" : item.Start.ToString("HH:mm", CultureInfo.InvariantCulture);
                    var end = item.End > day.AddHours(block.EndHour) ? "…" :
                        item.End == day.AddDays(1) ? "24:00" : item.End.ToString("HH:mm", CultureInfo.InvariantCulture);
                    var time = start + " – " + end;
                    if ((start != "…" || end != "…") && VisualBlockRendering.FitMeasuredText(time, font * .9, w - 13, theme.FontFamily, 500) == time)
                        WriteText(writer, time, x + 9, y0 + font * 2 + 6, w - 13, TextAlignment.Left, theme.MutedText, theme.FontFamily, font * .9, "500");
                }
            }
            writer.EndElement().Line();
        }

        foreach (var span in layout.Strip)
            Event(span, default, left + span.Start * width, strip + span.Lane * row, (span.End - span.Start) * width, row);
        for (int i = 0; i < days.Count; i++) {
            var x = left + i * width;
            foreach (var span in layout.Columns[i]) {
                var lane = width / span.Count;
                Event(span, days[i], x + span.Lane * lane, Y(span.Start), lane, (span.End - span.Start) * scale);
            }
            if (block.CurrentTime is DateTime now && now.Date == days[i] && now.TimeOfDay.TotalHours >= block.StartHour && now.TimeOfDay.TotalHours < block.EndHour)
                Rect(x, Y(now.TimeOfDay.TotalHours), width, 2, theme.Warning, "week-now");
        }
    }
}
