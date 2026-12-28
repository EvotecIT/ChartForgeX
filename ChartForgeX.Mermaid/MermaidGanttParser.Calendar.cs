using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidGanttParser {
    private static bool ValidateCalendarAnchor(MermaidGanttDocument document, MermaidParseResult<MermaidDocument> result) {
        if (document.DateAnchor.HasValue || !MermaidGanttInputDateFormat.OmitsYear(document.DateFormat)) return true;
        var valid = true;
        foreach (var statement in document.Statements) {
            var offset = StartsWithKeyword(statement.Text, "excludes") || StartsWithKeyword(statement.Text, "includes") ? 8 : 0;
            if (offset == 0) continue;
            CalendarTokens(statement.Text.Substring(offset), document.DateFormat, null, (token, tokenOffset) => {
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
            var excluded = CalendarTokens(document.Excludes, document.DateFormat, document.DateAnchor);
            if (excluded.Count == 0 || end - start < TimeSpan.FromDays(1)) return true;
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

    private static Func<DateTime, bool> ExcludedDays(MermaidGanttDocument document, HashSet<string> excluded) {
        var included = CalendarTokens(document.Includes, document.DateFormat, document.DateAnchor);
        return day => {
            var date = "iso:" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var formatted = MermaidGanttInputDateFormat.CalendarKey(day, document.DateFormat);
            var nativeFormatted = MermaidGanttInputDateFormat.NativeCalendarKey(day, document.DateFormat);
            var weekday = day.DayOfWeek.ToString().ToLowerInvariant();
            var weekend = document.Weekend == "friday"
                ? day.DayOfWeek == DayOfWeek.Friday || day.DayOfWeek == DayOfWeek.Saturday
                : day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday;
            return !ContainsDate(included) && (ContainsDate(excluded) || excluded.Contains(weekday) || (weekend && excluded.Contains("weekends")));
            bool ContainsDate(HashSet<string> tokens) => tokens.Contains(date) || tokens.Contains(formatted)
                || nativeFormatted != null && tokens.Contains(nativeFormatted);
        };
    }

    /// <summary>Runs of excluded whole days between two dates. Like Mermaid, schedules longer than five years have none.</summary>
    internal static List<(DateTime Start, DateTime End)> ExcludedRanges(MermaidGanttDocument document, DateTime first, DateTime last) {
        var ranges = new List<(DateTime Start, DateTime End)>();
        var excluded = CalendarTokens(document.Excludes, document.DateFormat, document.DateAnchor);
        if (excluded.Count == 0 || first.Year < 9990 && first.AddYears(6) <= last) return ranges;
        var isExcluded = ExcludedDays(document, excluded); DateTime? start = null; var end = first.Date;
        // A task meets every day at its own time, so an exclusion that names a time shades the day when it can move any task.
        var times = new HashSet<TimeSpan> { first.TimeOfDay };
        if (excluded.Any(token => !token.StartsWith("iso:", StringComparison.Ordinal) && !IsCalendarKeyword(token)))
            foreach (var task in document.Tasks) times.Add(task.Start.TimeOfDay);
        for (var day = first.Date; day < last; day = day.AddDays(1)) {
            MermaidResourceGuard.Checkpoint();
            var lastDay = day.Date == DateTime.MaxValue.Date;
            end = lastDay ? DateTime.MaxValue : day.Date.AddDays(1);
            if (times.Any(time => isExcluded(day + time))) start ??= day.Date;
            else {
                if (start.HasValue) ranges.Add((start.Value, day.Date));
                start = null;
            }
            if (lastDay) break;
        }
        if (start.HasValue) ranges.Add((start.Value, end));
        return ranges;
    }

    private static HashSet<string> CalendarTokens(string? value, string format, DateTime? dateAnchor, Action<string, int>? unrecognized = null) {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(value)) return tokens;
        var chunkOffset = 0;
        var chunks = (value ?? string.Empty).Split(',');
        var literalCommas = MermaidGanttInputDateFormat.CalendarCommaCount(format);
        for (var index = 0; index < chunks.Length; index++) {
            var chunk = chunks[index];
            // A configured date can itself contain commas. Join only the bounded number
            // emitted by that format, and consume them only when the complete date parses.
            var candidate = chunk;
            for (var end = index + 1; end < chunks.Length && end <= index + literalCommas; end++) {
                candidate += "," + chunks[end];
                if (!TryNormalizeCalendarDate(candidate.Trim(), format, out _, dateAnchor)) continue;
                chunk = candidate; index = end; break;
            }
            var trimmed = chunk.Trim();
            var sourceOffset = chunkOffset + chunk.IndexOf(trimmed, StringComparison.Ordinal);
            chunkOffset += chunk.Length + 1;
            if (trimmed.Length == 0) continue;
            // Only complete lists of standalone dates/weekdays use whitespace shorthand.
            // An unrecognized timestamp must not lose its time through partial splitting.
            if (TryNormalizeCalendarDate(trimmed, format, out var date, dateAnchor)) tokens.Add(date);
            else {
                var list = new List<string>(); var standalone = true; var tokenOffset = 0;
                var unknownStart = -1; var unknownEnd = 0;
                void ReportUnknown() {
                    if (unknownStart < 0) return;
                    unrecognized?.Invoke(trimmed.Substring(unknownStart, unknownEnd - unknownStart), sourceOffset + unknownStart);
                    unknownStart = -1;
                }
                foreach (var token in trimmed.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)) {
                    tokenOffset = trimmed.IndexOf(token, tokenOffset, StringComparison.Ordinal);
                    if (TryNormalizeCalendarDate(token, format, out date, dateAnchor)) { ReportUnknown(); list.Add(date); }
                    else if (IsCalendarKeyword(token)) { ReportUnknown(); list.Add(token); }
                    else {
                        standalone = false;
                        if (unknownStart < 0) unknownStart = tokenOffset;
                        unknownEnd = tokenOffset + token.Length;
                        if (!MermaidGanttInputDateFormat.CalendarDateContainsWhitespace(format, token)) ReportUnknown();
                    }
                    tokenOffset += token.Length;
                }
                ReportUnknown();
                if (standalone) tokens.UnionWith(list);
                else tokens.Add(trimmed);
            }
        }
        return tokens;
    }

    private static bool TryNormalizeCalendarDate(string token, string format, out string date, DateTime? dateAnchor) {
        date = string.Empty;
        if (token.Length == 0) return false;
        if (MermaidGanttInputDateFormat.TryParseConfigured(token, format, out var value, out var nativeFormat, dateAnchor)) {
            date = MermaidGanttInputDateFormat.CalendarKey(value, format, nativeFormat);
            return true;
        }
        if (!DateTime.TryParseExact(token, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value)) return false;
        date = "iso:" + value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return true;
    }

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
