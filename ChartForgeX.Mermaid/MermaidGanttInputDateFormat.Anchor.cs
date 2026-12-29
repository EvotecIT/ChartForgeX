using System;
using System.Globalization;
using System.Text;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidGanttInputDateFormat {
    internal static bool OmitsYear(string format) {
        format = format.Trim();
        if (format == "X" || format == "x") return false;
        var fields = Parts(format);
        if (UsesMermaidFields(fields)) return !fields.Exists(part => part.Token == "YYYY" || part.Token == "YY" || part.Token == "X" || part.Token == "x");
        DateFields(ExpandNativeFormat(MermaidGanttParser.ToDotNetDateFormat(format)), out var year, out _, out _, out _);
        return !year;
    }

    /// <summary>Whether the format has clock fields only, so every value falls on the anchor's day.</summary>
    internal static bool OmitsDate(string format) {
        format = format.Trim();
        if (!OmitsYear(format)) return false;
        var fields = Parts(format);
        if (UsesMermaidFields(fields)) return !fields.Exists(part => part.Token != null && (part.Token[0] == 'M' || part.Token[0] == 'D' || part.Token == "Q"));
        DateFields(ExpandNativeFormat(MermaidGanttParser.ToDotNetDateFormat(format)), out _, out var month, out var day, out _);
        return !month && !day;
    }

    private static bool ApplyDateDefaults(StringBuilder input, StringBuilder format, DateTime? anchor) {
        DateFields(format.ToString(), out var year, out var month, out var day, out _);
        if (!year && !anchor.HasValue) return false;
        void Append(string token, int value) {
            input.Append('|').Append(value.ToString(token == "yyyy" ? "0000" : "0", CultureInfo.InvariantCulture));
            format.Append("\\|").Append(token);
        }
        if (!year) Append("yyyy", anchor!.Value.Year);
        if (!month) Append("M", !year ? anchor!.Value.Month : 1);
        if (!day) Append("d", !year && !month ? anchor!.Value.Day : 1);
        return true;
    }

    private static string ExpandNativeFormat(string format) {
        if (!IsNativeStandardFormat(format)) return format;
        var patterns = CultureInfo.InvariantCulture.DateTimeFormat.GetAllDateTimePatterns(format[0]);
        return patterns.Length > 0 ? patterns[0] : format;
    }

    // Scan only calendar fields: escaped and quoted literals never supply a year.
    private static bool IsNativeStandardFormat(string format) => format.Length == 1 && "dDfFgGmMoOrRstTuUyY".IndexOf(format[0]) >= 0;

    internal static bool CalendarDateContainsWhitespace(string format, string token) {
        // Numeric one-letter fields keep Mermaid precedence over textual native standards.
        if (format is "M" or "D" or "m" && token.Length is 1 or 2
            && token[0] >= '0' && token[0] <= '9' && (token.Length == 1 || token[1] >= '0' && token[1] <= '9')) return false;
        return format.IndexOfAny(new[] { ' ', '\t' }) >= 0 || IsNativeStandardFormat(format)
            && ExpandNativeFormat(format).IndexOfAny(new[] { ' ', '\t' }) >= 0;
    }

    private static void DateFields(string format, out bool year, out bool month, out bool day, out bool offset) {
        year = month = day = offset = false;
        for (var index = 0; index < format.Length; index++) {
            var token = format[index];
            if (token == '\\') { index++; continue; }
            if (token == '\'' || token == '"') {
                while (++index < format.Length && format[index] != token) if (format[index] == '\\') index++;
                continue;
            }
            if (token == '%') { if (++index >= format.Length) break; token = format[index]; }
            var end = index + 1;
            while (end < format.Length && format[end] == token) end++;
            if (token == 'y') year = true;
            else if (token == 'M') month = true;
            else if (token == 'd' && end - index < 3) day = true;
            else if (token == 'z' || token == 'K') offset = true;
            index = end - 1;
        }
    }
}
