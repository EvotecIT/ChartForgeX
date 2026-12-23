using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChartForgeX.Mermaid;

/// <summary>Maps explicit Mermaid input-date fields to the platform calendar parser.</summary>
internal static partial class MermaidGanttInputDateFormat {
    private static readonly CultureInfo English = CreateEnglishCalendar();
    private static readonly string[] Tokens = { "YYYY", "MMMM", "DDDD", "MMM", "DDD", "SSS", "YY", "MM", "DD", "Do", "HH", "hh", "mm", "ss", "SS", "ZZ", "Q", "M", "D", "H", "h", "m", "s", "S", "A", "a", "Z", "X", "x" };

    internal static bool TryParseConfigured(string input, string format, out DateTime value, DateTime? dateAnchor = null) =>
        TryParseConfigured(input, format, out value, out _, dateAnchor);

    internal static bool TryParseConfigured(string input, string format, out DateTime value, out bool nativeFormat, DateTime? dateAnchor = null) {
        value = default; nativeFormat = false;
        if (format.Length > 256) return false;
        try {
            format = format.Trim();
            if (format == "X" || format == "x") return TryParseFields(input, format, out value, dateAnchor);
            if (UsesMermaidFields(Parts(format))) {
                if (TryParseFields(input, format, out value, dateAnchor)) return true;
                if (!IsNativeStandardFormat(format)) return false;
            }
            nativeFormat = true;
            return TryParseNative(input, MermaidGanttParser.ToDotNetDateFormat(format), out value, dateAnchor);
        } catch (FormatException) { return false; }
    }

    private static bool TryParseFields(string input, string format, out DateTime value, DateTime? dateAnchor) {
        value = default;
        input = input.Trim(); format = format.Trim();
        if (format == "X" || format == "x") return TryUnix(input, format == "X", out value);
        var fields = Parts(format);
        if (!UsesMermaidFields(fields)) return false;
        var texts = MatchFields(input, fields);
        if (texts == null) return false;
        // Unix fields determine the complete instant, including when surrounded by literals.
        // As in the source field grammar, the final Unix field supplies that instant.
        for (var i = fields.Count - 1; i >= 0; i--) {
            var token = fields[i].Token;
            if (token == "X" || token == "x") return TryUnix(texts[i], token == "X", out value);
        }
        var normalized = new StringBuilder(); var nativeFormat = new StringBuilder(); var offset = false;
        for (var i = 0; i < fields.Count; i++) {
            var part = fields[i];
            if (part.Token == null) { normalized.Append(part.Text); AppendLiteral(nativeFormat, part.Text); continue; }
            var text = texts[i];
            var token = part.Token;
            if (token == "Q") text = ((int.Parse(text, CultureInfo.InvariantCulture) - 1) * 3 + 1).ToString(CultureInfo.InvariantCulture);
            else if (token == "Do") {
                var day = int.Parse(text.Substring(0, text.Length - 2), CultureInfo.InvariantCulture);
                if (text.Substring(text.Length - 2) != Ordinal(day)) return false;
                text = day.ToString(CultureInfo.InvariantCulture);
            } else if (token == "Z" || token == "ZZ") {
                offset = true;
                if (text == "Z") text = "+00:00";
                else if (text.Length == 5) text = text.Insert(3, ":");
            } else if (token == "DDD" || token == "DDDD") {
                var year = Year(fields, texts, dateAnchor);
                var day = int.Parse(text, CultureInfo.InvariantCulture);
                if (year < 1 || day < 1 || day > (DateTime.IsLeapYear(year) ? 366 : 365)) return false;
                text = new DateTime(year, 1, 1).AddDays(day - 1).ToString("MM-dd", CultureInfo.InvariantCulture);
            }
            normalized.Append(text); nativeFormat.Append(Native(token));
        }
        if (!ApplyDateDefaults(normalized, nativeFormat, dateAnchor)) return false;
        // Configured fields never acquire a current date or machine-local offset.
        if (offset) {
            if (!DateTimeOffset.TryParseExact(normalized.ToString(), nativeFormat.ToString(), English, DateTimeStyles.None, out var instant)) return false;
            value = DateTime.SpecifyKind(instant.UtcDateTime, DateTimeKind.Unspecified);
            return true;
        }
        return DateTime.TryParseExact(normalized.ToString(), nativeFormat.ToString(), English, DateTimeStyles.NoCurrentDateDefault, out value);
    }

    internal static int CalendarCommaCount(string format) {
        var sample = new DateTime(2000, 2, 29);
        // Ambiguous standards retain both accepted interpretations. A native long date
        // must remain one date even when the Mermaid field emits no literal comma.
        return Math.Max(Count(FormatCalendarDate(sample, format)), Count(NativeCalendarKey(sample, format)));
        int Count(string? value) {
            var count = 0;
            if (value != null) foreach (var character in value) if (character == ',') count++;
            return count;
        }
    }

    internal static string FormatCalendarDate(DateTime value, string format, bool nativeFormat = false) {
        format = format.Trim();
        if (format == "X" || format == "x") return FormatUnix(value, format == "X");
        var fields = Parts(format);
        if (nativeFormat || !UsesMermaidFields(fields)) {
            var platformFormat = MermaidGanttParser.ToDotNetDateFormat(format);
            DateFields(ExpandNativeFormat(platformFormat), out _, out _, out _, out var offset);
            // Schedule dates already represent UTC when an offset was authored. A zero-offset
            // value also avoids the .NET Framework local-zone behavior of DateTime's z fields.
            if (offset) return new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Unspecified), TimeSpan.Zero)
                .ToString(platformFormat, CultureInfo.InvariantCulture);
            // Standard U converts to UTC; the schedule must never acquire the host timezone.
            return DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString(platformFormat, CultureInfo.InvariantCulture);
        }
        var result = new StringBuilder();
        foreach (var part in fields) {
            if (part.Token == null) result.Append(part.Text);
            else if (part.Token == "X" || part.Token == "x") result.Append(FormatUnix(value, part.Token == "X"));
            else if (part.Token == "Q") result.Append(((value.Month - 1) / 3 + 1).ToString(CultureInfo.InvariantCulture));
            else if (part.Token == "Do") result.Append(value.Day.ToString(CultureInfo.InvariantCulture)).Append(Ordinal(value.Day));
            else if (part.Token == "DDD" || part.Token == "DDDD") result.Append(value.DayOfYear.ToString(part.Token == "DDD" ? "0" : "000", CultureInfo.InvariantCulture));
            else if (part.Token == "Z" || part.Token == "ZZ") result.Append(part.Token == "Z" ? "+00:00" : "+0000");
            else {
                var text = value.ToString(Native(part.Token).Length == 1 ? "%" + Native(part.Token) : Native(part.Token), English);
                result.Append(part.Token == "a" ? text.ToLowerInvariant() : text);
            }
        }
        return result.ToString();
    }

    // Mermaid fields identify the native language. Retained .NET/percent
    // formats use the same fallback for parsing and calendar matching. Bracket contents
    // are authored literals and cannot switch the format language.
    private static bool UsesMermaidFields(FormatFields fields) => fields.UsesMermaid;

    private static readonly char[] NativeMarks = { '%', 'f', 'F', 'y', 'd', 't', 'z', 'g', 'K', '\\', '\'', '"' };

    private sealed class FormatFields : List<Part> {
        internal FormatFields(string format, List<Part> parts) : base(parts) {
            Format = format;
            UsesMermaid = parts.Exists(part => part.Token != null) &&
                !parts.Exists(part => part.Token == null && !part.Bracketed && part.Text.IndexOfAny(NativeMarks) >= 0);
        }
        internal string Format { get; }
        internal bool UsesMermaid { get; }
    }

    private static bool TryUnix(string text, bool seconds, out DateTime value) {
        value = default;
        if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)) return false;
        try {
            var ticks = decimal.Truncate(amount * (seconds ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMillisecond));
            value = new DateTime(1970, 1, 1).AddTicks(checked((long)ticks));
            return true;
        } catch (ArgumentOutOfRangeException) { return false; }
        catch (OverflowException) { return false; }
    }

    private static string FormatUnix(DateTime value, bool seconds) {
        var ticks = value.Ticks - new DateTime(1970, 1, 1).Ticks;
        return (ticks / (decimal)(seconds ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMillisecond))
            .ToString(seconds ? "0.#######" : "0.####", CultureInfo.InvariantCulture);
    }

    private static int Year(List<Part> fields, string[] texts, DateTime? dateAnchor) {
        for (var i = 0; i < fields.Count; i++) if (fields[i].Token == "YYYY" || fields[i].Token == "YY") {
            var year = int.Parse(texts[i], CultureInfo.InvariantCulture);
            return fields[i].Token == "YY" ? English.DateTimeFormat.Calendar.ToFourDigitYear(year) : year;
        }
        return dateAnchor?.Year ?? 0;
    }

    // One document reads the same format for every date, so the last split is kept. It is never changed after the split.
    private static FormatFields? _lastFields;

    private static FormatFields Parts(string format) {
        var last = _lastFields;
        if (last != null && last.Format == format) return last;
        var fields = new FormatFields(format, SplitParts(format));
        if (format.Length <= 256) _lastFields = fields;
        return fields;
    }

    private static List<Part> SplitParts(string format) {
        var parts = new List<Part>(); var literal = new StringBuilder();
        for (var i = 0; i < format.Length;) {
            if (format[i] == '[' && format.IndexOf(']', i + 1) is var end && end >= 0) {
                if (literal.Length > 0) { parts.Add(new Part(literal.ToString(), null)); literal.Clear(); }
                parts.Add(new Part(format.Substring(i + 1, end - i - 1), null, true)); i = end + 1; continue;
            }
            string? token = null;
            foreach (var candidate in Tokens) if (i + candidate.Length <= format.Length && string.CompareOrdinal(format, i, candidate, 0, candidate.Length) == 0) { token = candidate; break; }
            if (token == null) { literal.Append(format[i++]); continue; }
            if (literal.Length > 0) { parts.Add(new Part(literal.ToString(), null)); literal.Clear(); }
            parts.Add(new Part(token, token)); i += token.Length;
        }
        if (literal.Length > 0) parts.Add(new Part(literal.ToString(), null));
        return parts;
    }

    private static string Native(string token) => token switch {
        "YYYY" => "yyyy", "YY" => "yy", "D" or "Do" => "d", "DD" => "dd", "Q" => "M",
        "DDD" or "DDDD" => "MM-dd", "S" => "f", "SS" => "ff", "SSS" => "fff",
        "a" or "A" => "tt", "Z" or "ZZ" => "zzz", _ => token
    };

    private static void AppendLiteral(StringBuilder format, string text) {
        foreach (var character in text) format.Append('\\').Append(character);
    }

    private static string Ordinal(int day) => day % 100 is 11 or 12 or 13 ? "th" : day % 10 == 1 ? "st" : day % 10 == 2 ? "nd" : day % 10 == 3 ? "rd" : "th";

    private static CultureInfo CreateEnglishCalendar() {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.Calendar = new GregorianCalendar { TwoDigitYearMax = 2068 };
        return CultureInfo.ReadOnly(culture);
    }

    private sealed class Part {
        internal Part(string text, string? token, bool bracketed = false) { Text = text; Token = token; Bracketed = bracketed; }
        internal string Text { get; }
        internal string? Token { get; }
        internal bool Bracketed { get; }
    }
}
