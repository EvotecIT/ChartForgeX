using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidGanttParser {
    private static bool ValidateCalendarAnchor(MermaidGanttDocument document, MermaidParseResult<MermaidDocument> result) {
        if (document.DateAnchor.HasValue || !MermaidGanttInputDateFormat.OmitsYear(document.DateFormat)) return true;
        var valid = true;
        foreach (var statement in document.Statements) {
            var offset = StartsWithKeyword(statement.Text, "excludes") || StartsWithKeyword(statement.Text, "includes") ? 8 : 0;
            if (offset == 0) continue;
            ReadCalendarRules(statement.Text.Substring(offset), document.DateFormat, null, (token, tokenOffset) => {
                Add(result, statement.Span.Line, statement.Span.Column + offset + tokenOffset, token.Length, MermaidDiagnosticSeverity.Error,
                    "Gantt calendar dates using '" + document.DateFormat + "' require MermaidParseOptions.GanttDateAnchor or complete ISO dates.");
                valid = false;
            });
        }
        return valid;
    }

    // Duration-based ends advance past excluded calendar dates. Explicit ends remain authored dates.
    private static bool TryResolveDurationEnd(DateTime start, double amount, string unit, MermaidGanttDocument document, out DateTime end, out DateTime renderEnd) {
        end = renderEnd = start;
        try {
            return TryResolveCalendarEnd(start, AddDuration(start, amount, unit), document, out end, out renderEnd);
        } catch (ArgumentOutOfRangeException) { return false; }
        catch (OverflowException) { return false; }
    }

    private static bool TryResolveCalendarEnd(DateTime start, DateTime authoredEnd, MermaidGanttDocument document, out DateTime end, out DateTime renderEnd) {
        end = authoredEnd;
        renderEnd = authoredEnd;
        try {
            var excluded = ReadCalendarRules(document.Excludes, document.DateFormat, document.DateAnchor);
            if (excluded.IsEmpty || end - start < TimeSpan.FromDays(1)) return true;
            var isExcluded = ExcludedDays(document, excluded);
            var cursor = start.AddDays(1);
            var extension = 0;
            var previousExcluded = false;
            while (cursor <= end) {
                // Mermaid keeps trailing excluded days for scheduling while the bar
                // ends before that trailing run. Interior exclusions still extend it.
                if (!previousExcluded) renderEnd = end;
                previousExcluded = isExcluded(cursor);
                if (previousExcluded) {
                    if (++extension > 10000) return false;
                    end = end.AddDays(1);
                }
                if (end - cursor < TimeSpan.FromDays(1)) break;
                cursor = cursor.AddDays(1);
            }
            return true;
        } catch (ArgumentOutOfRangeException) { return false; }
        catch (OverflowException) { return false; }
    }

    // Rules name whole days: a time written in one doesn't narrow it.
    private sealed class CalendarRules {
        internal HashSet<DateTime> Days { get; } = new();
        internal HashSet<string> Keywords { get; } = new(StringComparer.OrdinalIgnoreCase);
        internal bool IsEmpty => Days.Count == 0 && Keywords.Count == 0;
    }

    private static Func<DateTime, bool> ExcludedDays(MermaidGanttDocument document, CalendarRules excluded) {
        var included = ReadCalendarRules(document.Includes, document.DateFormat, document.DateAnchor);
        return day => {
            var weekend = document.Weekend == "friday"
                ? day.DayOfWeek == DayOfWeek.Friday || day.DayOfWeek == DayOfWeek.Saturday
                : day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday;
            return !included.Days.Contains(day.Date) && (excluded.Days.Contains(day.Date) || excluded.Keywords.Contains(day.DayOfWeek.ToString())
                || weekend && excluded.Keywords.Contains("weekends"));
        };
    }

    /// <summary>Runs of excluded whole days between two dates. Like Mermaid, schedules longer than five years have none.</summary>
    internal static List<(DateTime Start, DateTime End)> ExcludedRanges(MermaidGanttDocument document, DateTime first, DateTime last) {
        var ranges = new List<(DateTime Start, DateTime End)>();
        var excluded = ReadCalendarRules(document.Excludes, document.DateFormat, document.DateAnchor);
        if (excluded.IsEmpty || first.Year < 9990 && first.AddYears(6) <= last) return ranges;
        var isExcluded = ExcludedDays(document, excluded); DateTime? start = null; var end = first.Date;
        for (var day = first.Date; day < last; day = day.AddDays(1)) {
            MermaidResourceGuard.Checkpoint();
            var lastDay = day == DateTime.MaxValue.Date;
            end = lastDay ? DateTime.MaxValue : day.AddDays(1);
            if (isExcluded(day)) start ??= day;
            else {
                if (start.HasValue) ranges.Add((start.Value, day));
                start = null;
            }
            if (lastDay) break;
        }
        if (start.HasValue) ranges.Add((start.Value, end));
        return ranges;
    }

    private static CalendarRules ReadCalendarRules(string? value, string format, DateTime? dateAnchor, Action<string, int>? unrecognized = null) {
        var rules = new CalendarRules();
        if (string.IsNullOrWhiteSpace(value)) return rules;
        var chunkOffset = 0;
        var chunks = (value ?? string.Empty).Split(',');
        var timeOnly = MermaidGanttInputDateFormat.OmitsDate(format);
        var literalCommas = MermaidGanttInputDateFormat.CalendarCommaCount(format);
        for (var index = 0; index < chunks.Length; index++) {
            var chunk = chunks[index];
            // A configured date can itself contain commas. Join only the bounded number
            // emitted by that format, and consume them only when the complete date parses.
            var candidate = chunk;
            for (var end = index + 1; end < chunks.Length && end <= index + literalCommas; end++) {
                candidate += "," + chunks[end];
                if (!TryReadCalendarDay(candidate.Trim(), format, dateAnchor, out _)) continue;
                chunk = candidate; index = end; break;
            }
            var trimmed = chunk.Trim();
            var sourceOffset = chunkOffset + chunk.IndexOf(trimmed, StringComparison.Ordinal);
            chunkOffset += chunk.Length + 1;
            if (trimmed.Length == 0) continue;
            if (TryReadCalendarDay(trimmed, format, dateAnchor, out var day)) { rules.Days.Add(day); continue; }
            // Anything else is a list separated by spaces. Like Mermaid, words that name no day are passed over,
            // so the time after an ISO date still leaves that day in the list.
            var tokenOffset = 0; var unknownStart = -1; var unknownEnd = 0; var afterDay = false;
            void ReportUnknown() {
                if (unknownStart >= 0) unrecognized?.Invoke(trimmed.Substring(unknownStart, unknownEnd - unknownStart), sourceOffset + unknownStart);
                unknownStart = -1;
            }
            foreach (var token in trimmed.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)) {
                tokenOffset = trimmed.IndexOf(token, tokenOffset, StringComparison.Ordinal);
                var isDay = TryReadCalendarDay(token, format, dateAnchor, out day);
                // The time after a date. A format of only clock fields would read it as the anchor's day.
                if (afterDay && (isDay ? timeOnly && !StartsWithIsoDay(token) : StartsWithClock(token))) { tokenOffset += token.Length; continue; }
                afterDay = isDay;
                if (afterDay) { ReportUnknown(); rules.Days.Add(day); }
                else if (IsCalendarKeyword(token)) { ReportUnknown(); rules.Keywords.Add(token); }
                else {
                    if (unknownStart < 0) unknownStart = tokenOffset;
                    unknownEnd = tokenOffset + token.Length;
                    if (!MermaidGanttInputDateFormat.CalendarDateContainsWhitespace(format, token)) ReportUnknown();
                }
                tokenOffset += token.Length;
            }
            ReportUnknown();
        }
        return rules;
    }

    private static bool TryReadCalendarDay(string text, string format, DateTime? dateAnchor, out DateTime day) {
        var configured = MermaidGanttInputDateFormat.TryParseConfigured(text, format, out day, dateAnchor);
        day = day.Date;
        // In a format that starts with an ISO date, the written day counts even when the fields after it move the instant to another one.
        var timed = configured && text.Length > 10 && !char.IsDigit(text[10]) && StartsWithIsoDate(format);
        if (configured && !timed) return true;
        if (!DateTime.TryParseExact(timed ? text.Substring(0, 10) : text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var iso)) return configured;
        day = iso;
        return true;
    }

    private static bool StartsWithIsoDay(string token) => token.Length >= 10
        && DateTime.TryParseExact(token.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    // A time or an offset, such as 9:00, 12:00:30Z or +02:00.
    private static bool StartsWithClock(string token) {
        var start = token[0] == '+' || token[0] == '-' ? 1 : 0;
        var end = start;
        while (end < token.Length && token[end] >= '0' && token[end] <= '9') end++;
        return end > start && end - start <= 2 && end < token.Length && token[end] == ':';
    }

    private static bool StartsWithIsoDate(string format) => ToDotNetDateFormat(format.Trim()).StartsWith("yyyy-MM-dd", StringComparison.Ordinal);

    private static bool IsCalendarKeyword(string token) => string.Equals(token, "weekends", StringComparison.OrdinalIgnoreCase)
        || Enum.TryParse<DayOfWeek>(token, true, out var day) && Enum.IsDefined(typeof(DayOfWeek), day)
            && string.Equals(token, day.ToString(), StringComparison.OrdinalIgnoreCase);

    private static string MergeCalendarTokens(string? existing, string added) {
        // Keep complete declarations until all directives establish the final format.
        var declaration = added.Trim();
        if (string.IsNullOrWhiteSpace(existing)) return declaration;
        return declaration.Length == 0 ? existing! : existing + ", " + declaration;
    }
}
