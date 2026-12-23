using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChartForgeX.Svg;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>
/// Expands packed mark runs into the literal markup and prepared regions they stand for. It decodes the columns
/// independently of the browser runtime, so tests can read a drawing as text and compare the runtime's elements with it.
/// </summary>
internal static class PackedMarks {
    private static readonly Regex Pack = new("<g data-cfx-marks=\"(\\d+)\"><metadata>(.*?)</metadata>", RegexOptions.Singleline);
    private static readonly Regex Prepared = new("data-cfx-prepared-chart=\"([^\"]*)\"");
    private static readonly Regex Region = new("\\{\"marks\":(\\d+)\\}");

    /// <summary>Expands every packed drawing in a page, fragment or SVG, with the layout of the section it belongs to.</summary>
    internal static string Expand(string html) {
        var sections = Prepared.Matches(html).Select(match => match.Index).Append(html.Length).ToArray();
        var output = new StringBuilder(ExpandDrawing(html[..sections[0]], out _));
        for (var index = 0; index + 1 < sections.Length; index++) {
            var section = ExpandDrawing(html[sections[index]..sections[index + 1]], out var regions);
            output.Append(Prepared.Replace(section, match => "data-cfx-prepared-chart=\"" + SvgMarkupWriter.EscapeAttribute(
                Region.Replace(WebUtility.HtmlDecode(match.Groups[1].Value), region => string.Join(",", regions[int.Parse(region.Groups[1].Value)]))) + "\"", 1));
        }
        return output.ToString();
    }

    private static string ExpandDrawing(string svg, out List<string[]> regions) {
        regions = new();
        var output = new StringBuilder();
        var position = 0;
        for (var match = Pack.Match(svg); match.Success; match = Pack.Match(svg, position)) {
            output.Append(svg, position, match.Index - position);
            using var document = JsonDocument.Parse(WebUtility.HtmlDecode(match.Groups[2].Value));
            var spec = document.RootElement;
            var columns = new Columns(int.Parse(match.Groups[1].Value));
            var attributes = spec.GetProperty("a").EnumerateArray().Select(item => (Name: item[0].GetString()!, Values: columns.Text(item[1]))).ToArray();
            var children = spec.TryGetProperty("c", out var count) ? count.GetInt32() : 0;
            position = match.Index + match.Length;
            for (var row = 0; row < columns.Count; row++) {
                output.Append("<g");
                foreach (var (name, values) in attributes) output.Append(' ').Append(name).Append("=\"").Append(SvgMarkupWriter.EscapeAttribute(values[row])).Append('"');
                output.Append('>');
                for (var child = 0; child < children; child++) {
                    var end = ElementEnd(svg, position);
                    output.Append(svg, position, end - position);
                    position = end;
                }
                output.Append("</g>");
            }
            Assert.Equal("</g>", svg.Substring(position, 4));
            position += 4;
            regions.Add(Regions(spec, columns, attributes.FirstOrDefault(item => item.Name == "data-cfx-source-id").Values));
        }
        return output.Append(svg, position, svg.Length - position).ToString();
    }

    private static string[] Regions(JsonElement spec, Columns columns, string[]? ids) {
        if (!spec.TryGetProperty("r", out var region)) return [];
        var labels = columns.Text(region[0]);
        var bounds = Enumerable.Range(1, 4).Select(index => columns.Position(region[index])).ToArray();
        return Enumerable.Range(0, columns.Count).Select(row => {
            var interiors = spec.TryGetProperty("f", out var fills) && fills[row].ValueKind == JsonValueKind.Array ? ",\"fillInteriors\":" + fills[row].GetRawText() : string.Empty;
            return "{\"id\":" + JsonSerializer.Serialize(ids![row]) + ",\"role\":\"point\",\"label\":" + JsonSerializer.Serialize(labels[row])
                + string.Concat(new[] { "x", "y", "width", "height" }.Select((name, index) => ",\"" + name + "\":" + bounds[index][row].ToString("R", CultureInfo.InvariantCulture))) + interiors + "}";
        }).ToArray();
    }

    private static int ElementEnd(string svg, int position) {
        var depth = 0;
        do {
            var close = position;
            for (var quoted = false; quoted || svg[close] != '>'; close++) if (svg[close] == '"') quoted = !quoted;
            depth += svg[position + 1] == '/' ? -1 : svg[close - 1] == '/' ? 0 : 1;
            position = close + 1;
            if (depth > 0) position = svg.IndexOf('<', position);
        } while (depth > 0);
        return position;
    }

    private sealed class Columns(int count) {
        private readonly List<string[]> _texts = new();
        private readonly Dictionary<int, double[]> _numbers = new();

        internal int Count => count;

        internal string[] Text(JsonElement spec) {
            var values = Read(spec);
            _texts.Add(values);
            return values;
        }

        internal double[] Position(JsonElement spec) {
            if (spec.ValueKind == JsonValueKind.Object) return Whole(spec).Select(value => value / spec.GetProperty("q").GetDouble()).ToArray();
            if (spec.GetArrayLength() == 1) return Enumerable.Repeat(spec[0].GetDouble(), count).ToArray();
            return _numbers[spec[0].GetInt32()].Select(value => spec[2].GetDouble() + (value - spec[1].GetDouble()) * spec[3].GetDouble()).ToArray();
        }

        private string[] Read(JsonElement spec) {
            if (spec.ValueKind == JsonValueKind.String) return Enumerable.Repeat(spec.GetString()!, count).ToArray();
            if (spec.ValueKind == JsonValueKind.Number) return _texts[spec.GetInt32()];
            if (spec.ValueKind == JsonValueKind.Array)
                return Enumerable.Range(0, count).Select(row => string.Concat(spec.EnumerateArray().Select(part => part.ValueKind == JsonValueKind.Number ? _texts[part.GetInt32()][row] : part.GetString()))).ToArray();
            var suffix = spec.TryGetProperty("s", out var tail) ? tail.GetString() : string.Empty;
            if (spec.TryGetProperty("v", out var rows)) {
                if (rows.ValueKind == JsonValueKind.Array) return rows.EnumerateArray().Select(row => row.GetString()!).ToArray();
                var above = string.Empty;
                return rows.GetString()!.Split(spec.TryGetProperty("l", out _) ? '\n' : '|').Select(row =>
                    (above = above[.."0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz".IndexOf(row[0])] + row[1..]) + suffix).ToArray();
            }
            var numbers = _numbers[_texts.Count] = Whole(spec);
            var divisor = spec.TryGetProperty("q", out var q) ? q.GetDouble() : 1;
            var prefix = spec.TryGetProperty("p", out var head) ? head.GetString() : string.Empty;
            var format = !spec.TryGetProperty("e", out var decimals) ? "R" : decimals.GetInt32() < 0 ? "G17" : "F" + decimals.GetInt32();
            return numbers.Select(value => prefix + (value / divisor).ToString(format, CultureInfo.InvariantCulture) + suffix).ToArray();
        }

        private double[] Whole(JsonElement spec) {
            if (spec.TryGetProperty("n", out var column)) return _numbers[column.GetInt32()];
            if (spec.TryGetProperty("i", out var steady)) return Enumerable.Range(0, count).Select(row => steady[0].GetDouble() + row * steady[1].GetDouble()).ToArray();
            var value = 0d;
            return spec.GetProperty("d").EnumerateArray().Select(delta => value += delta.GetDouble()).ToArray();
        }
    }
}
