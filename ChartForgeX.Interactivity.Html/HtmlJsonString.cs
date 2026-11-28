using System;
using System.Globalization;
using System.Text;

namespace ChartForgeX.Interactivity.Html;

internal static class HtmlJsonString {
    internal static string Encode(string value) {
        var writer = new StringBuilder(value.Length + 2);
        writer.Append('"');
        foreach (var ch in value) {
            switch (ch) {
                case '\\':
                    writer.Append("\\\\");
                    break;
                case '"':
                    writer.Append("\\\"");
                    break;
                case '\b':
                    writer.Append("\\b");
                    break;
                case '\f':
                    writer.Append("\\f");
                    break;
                case '\n':
                    writer.Append("\\n");
                    break;
                case '\r':
                    writer.Append("\\r");
                    break;
                case '\t':
                    writer.Append("\\t");
                    break;
                case '<':
                    writer.Append("\\u003c");
                    break;
                case '>':
                    writer.Append("\\u003e");
                    break;
                case '&':
                    writer.Append("\\u0026");
                    break;
                default:
                    if (char.IsControl(ch)) writer.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                    else writer.Append(ch);
                    break;
            }
        }

        writer.Append('"');
        return writer.ToString();
    }

    internal static string Decode(string value) {
        if (value.Length < 2 || value[0] != '"' || value[value.Length - 1] != '"')
            throw new FormatException("Expected a JSON string for the report page.");
        var result = new StringBuilder(value.Length - 2);
        var end = value.Length - 1;
        for (var i = 1; i < end; i++) {
            var ch = value[i];
            if (ch != '\\') { result.Append(ch); continue; }
            if (++i == end) throw new FormatException("Incomplete report page JSON escape.");
            if (value[i] == 'u' && end - i > 4) {
                result.Append((char)ushort.Parse(value.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                i += 4;
                continue;
            }
            result.Append(value[i] switch {
                '\\' => '\\', '"' => '"', '/' => '/', 'b' => '\b', 'f' => '\f', 'n' => '\n', 'r' => '\r', 't' => '\t',
                _ => throw new FormatException("Invalid report page JSON escape.")
            });
        }
        return result.ToString();
    }
}
