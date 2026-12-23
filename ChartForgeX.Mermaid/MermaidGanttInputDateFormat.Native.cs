using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidGanttInputDateFormat {
    private static readonly string[] CompleteDateFallbacks = {
        "yyyy-MM-dd", "yyyy-MM-dd HH:mm", "yyyy-MM-dd H:mm", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTH:mm",
        "yyyy-MM-dd HH:mmK", "yyyy-MM-dd H:mmK", "yyyy-MM-ddTHH:mmK", "yyyy-MM-ddTH:mmK",
        "yyyy-MM-dd HH:mm:ss.FFFFFFFK", "yyyy-MM-dd H:mm:ss.FFFFFFFK",
        "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK", "yyyy-MM-ddTH:mm:ss.FFFFFFFK", "yyyy-M-d", "yyyy-M-d H:mm", "yyyy-M-d H:mm:ss",
        "yyyy-M-dTH:mm", "yyyy-M-dTH:mmK", "yyyy-M-dTH:mm:ss", "yyyy-M-dTH:mm:ss.FFFFFFFK",
        "yyyy-M-d H:mmK", "yyyy-M-d H:mm:ss.FFFFFFFK",
        "MMMM d yyyy", "MMM d yyyy", "MMMM d, yyyy", "MMM d, yyyy", "d MMMM yyyy", "d MMM yyyy",
        "M/d/yyyy", "M-d-yyyy", "yyyy/M/d", "o", "r"
    };

    private static readonly string[] CompleteNonIsoDates = {
        "MMMM d yyyy", "MMM d yyyy", "MMMM d, yyyy", "MMM d, yyyy", "d MMMM yyyy", "d MMM yyyy",
        "M/d/yyyy", "M-d-yyyy", "yyyy/M/d",
        "dddd, d MMMM yyyy", "dddd, d MMM yyyy", "ddd, d MMMM yyyy", "ddd, d MMM yyyy",
        "dddd, MMMM d, yyyy", "dddd, MMM d, yyyy", "ddd, MMMM d, yyyy", "ddd, MMM d, yyyy",
        "dddd d MMMM yyyy", "dddd d MMM yyyy", "ddd d MMMM yyyy", "ddd d MMM yyyy",
        "dddd MMMM d yyyy", "dddd MMM d yyyy", "ddd MMMM d yyyy", "ddd MMM d yyyy"
    };
    private static readonly string[] CompleteTimeSuffixes = {
        " H:mm", " H:mm:ss", " H:mm:ss.FFFFFFF", " h:mm tt", " h:mm:ss tt", " h:mm:ss.FFFFFFF tt",
        " H:mmK", " H:mm:ss.FFFFFFFK", " H:mm zzz", " H:mm:ss.FFFFFFF zzz",
        " h:mm ttK", " h:mm:ss ttK", " h:mm:ss.FFFFFFF ttK",
        " h:mm tt zzz", " h:mm:ss tt zzz", " h:mm:ss.FFFFFFF tt zzz"
    };

    // Every fallback in the order it is tried, with its offset fields already known.
    private static readonly Lazy<(string Format, bool Offset)[]> CompleteFallbacks = new(ExpandCompleteFallbacks);

    internal static bool TryParseCompleteFallback(string input, out DateTime value) {
        value = default;
        // Task IDs and references reach this point too. Every fallback spells a four-digit year.
        if (!ContainsFourDigits(input)) return false;
        input = input.Trim();
        foreach (var (format, offset) in CompleteFallbacks.Value)
            if (TryParseExact(input, format, offset, DateTimeStyles.AllowWhiteSpaces, out value)) return true;
        return false;
    }

    private static bool ContainsFourDigits(string input) {
        var run = 0;
        foreach (var character in input) {
            run = character is >= '0' and <= '9' ? run + 1 : 0;
            if (run == 4) return true;
        }
        return false;
    }

    private static (string Format, bool Offset)[] ExpandCompleteFallbacks() {
        var formats = new List<string>(CompleteDateFallbacks);
        foreach (var date in CompleteNonIsoDates) {
            formats.Add(date);
            foreach (var time in CompleteTimeSuffixes) { formats.Add(date + time); formats.Add(date + "," + time); }
        }
        var expanded = new List<(string Format, bool Offset)>();
        foreach (var format in formats) foreach (var candidate in NativePatterns(format)) {
            DateFields(candidate, out _, out _, out _, out var offset);
            expanded.Add((candidate, offset));
        }
        return expanded.ToArray();
    }

    private static string[] NativePatterns(string format) => IsNativeStandardFormat(format)
        ? CultureInfo.InvariantCulture.DateTimeFormat.GetAllDateTimePatterns(format[0]) : new[] { format };

    internal static bool IsWeekdayName(string input) {
        var format = CultureInfo.InvariantCulture.DateTimeFormat;
        for (var day = 0; day < 7; day++)
            if (string.Equals(input, format.GetDayName((DayOfWeek)day), StringComparison.OrdinalIgnoreCase)
                || string.Equals(input, format.GetAbbreviatedDayName((DayOfWeek)day), StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static bool TryParseNative(string input, string format, out DateTime value, DateTime? anchor) {
        foreach (var candidate in NativePatterns(format)) {
            var normalized = new StringBuilder(input.Trim()); var nativeFormat = new StringBuilder(candidate);
            DateFields(candidate, out _, out _, out _, out var offset);
            if (!ApplyDateDefaults(normalized, nativeFormat, anchor)) continue;
            if (TryParseExact(normalized.ToString(), nativeFormat.ToString(), offset, DateTimeStyles.None, out value)) return true;
        }
        value = default;
        return false;
    }

    private static bool TryParseExact(string input, string format, bool offset, DateTimeStyles whiteSpaces, out DateTime value) {
        if (offset) {
            // Optional K fields without an authored offset also remain independent of the host.
            var parsed = DateTimeOffset.TryParseExact(input, format, CultureInfo.InvariantCulture,
                whiteSpaces | DateTimeStyles.AssumeUniversal, out var instant);
            value = parsed ? DateTime.SpecifyKind(instant.UtcDateTime, DateTimeKind.Unspecified) : default;
            return parsed;
        }
        if (!DateTime.TryParseExact(input, format, CultureInfo.InvariantCulture, whiteSpaces | DateTimeStyles.NoCurrentDateDefault, out value)) return false;
        value = DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
        return true;
    }
}
