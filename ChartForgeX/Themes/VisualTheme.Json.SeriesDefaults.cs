using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Rendering;
using ChartForgeX.Typography;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Themes;

public sealed partial class VisualTheme {
    /// <summary>Reads the optional <c>series</c> object: one entry per camel-case series kind, such as <c>line</c> or <c>horizontalBar</c>.</summary>
    /// <remarks>Unknown kinds, curves and marker shapes fail so a misspelled theme does not silently restyle nothing.</remarks>
    private static IEnumerable<KeyValuePair<ChartSeriesKind, VisualSeriesDefaults>> ReadSeriesDefaults(Dictionary<string, GeoJsonValue> root) {
        if (!root.TryGetValue("series", out var value) || value.IsNull) yield break;
        foreach (var entry in value.AsObject("series")) {
            var kind = ParseName<ChartSeriesKind>(entry.Key, "series kind");
            var path = "series." + entry.Key;
            var source = entry.Value.AsObject(path);
            var defaults = new VisualSeriesDefaults();
            if (source.TryGetValue("strokeWidth", out var width)) defaults.StrokeWidth = width.AsNumber(path + ".strokeWidth");
            if (source.TryGetValue("dash", out var dash)) defaults.Dash = dash.AsArray(path + ".dash").Select(item => item.AsNumber(path + ".dash")).ToArray();
            if (source.TryGetValue("curve", out var curve)) defaults.Interpolation = ParseName<ChartInterpolation>(curve.AsString(path + ".curve"), "curve");
            if (source.TryGetValue("cornerRadius", out var radius)) defaults.CornerRadius = radius.AsNumber(path + ".cornerRadius");
            if (source.TryGetValue("marker", out var marker)) defaults.Markers(markers => ReadMarker(markers, marker.AsObject(path + ".marker"), path + ".marker"));
            if (source.TryGetValue("dataLabel", out var label)) defaults.DataLabelStyle(style => ReadLabel(style, label.AsObject(path + ".dataLabel"), path + ".dataLabel"));
            yield return new KeyValuePair<ChartSeriesKind, VisualSeriesDefaults>(kind, defaults);
        }
    }

    private static void ReadMarker(ChartMarkerOptions markers, Dictionary<string, GeoJsonValue> source, string path) {
        if (source.TryGetValue("shape", out var shape)) markers.Shape = ParseName<ChartMarkerShape>(shape.AsString(path + ".shape"), "marker shape");
        if (source.TryGetValue("radius", out var radius)) markers.Radius = radius.AsNumber(path + ".radius");
        if (source.TryGetValue("enabled", out var enabled)) markers.Enabled = enabled.AsBoolean(path + ".enabled");
        if (source.TryGetValue("strokeWidth", out var width)) markers.StrokeWidth = width.AsNumber(path + ".strokeWidth");
        if (source.TryGetValue("fill", out var fill)) markers.Fill = Hex(fill.AsString(path + ".fill"), "marker.fill");
        if (source.TryGetValue("stroke", out var stroke)) markers.Stroke = Hex(stroke.AsString(path + ".stroke"), "marker.stroke");
        if (source.TryGetValue("strokeDashOffset", out var offset)) markers.StrokeDashOffset = offset.AsNumber(path + ".strokeDashOffset");
        if (source.TryGetValue("outline", out var outline)) markers.OutlineStroke = ReadStroke(outline.AsObject(path + ".outline"), path + ".outline");
        if (source.TryGetValue("path", out var custom)) markers.CustomPath = ReadMarkerPath(custom.AsArray(path + ".path"), path + ".path");
    }

    private static ChartStrokeStyle ReadStroke(Dictionary<string, GeoJsonValue> source, string path) => new(
        source.TryGetValue("color", out var color) ? Hex(color.AsString(path + ".color"), "outline.color") : null,
        source.TryGetValue("width", out var width) ? width.AsNumber(path + ".width") : null,
        source.TryGetValue("opacity", out var opacity) ? opacity.AsNumber(path + ".opacity") : 1,
        source.TryGetValue("dash", out var dash) ? dash.AsArray(path + ".dash").Select(length => length.AsNumber(path + ".dash")).ToArray() : null);

    // Each command is its name and coordinates: ["moveTo", x, y], ["lineTo", x, y] or ["cubicTo", x1, y1, x2, y2, x, y].
    private static ChartMarkerPath ReadMarkerPath(IEnumerable<GeoJsonValue> commands, string path) {
        ChartMarkerPath? result = null;
        foreach (var command in commands) {
            var parts = command.AsArray(path).ToArray();
            var name = parts.Length == 0 ? string.Empty : parts[0].AsString(path);
            var at = parts.Skip(1).Select(value => value.AsNumber(path)).ToArray();
            result = (name, at.Length, result) switch {
                ("moveTo", 2, null) => ChartMarkerPath.Start(at[0], at[1]),
                ("moveTo", 2, _) => result!.MoveTo(at[0], at[1]),
                ("lineTo", 2, not null) => result.LineTo(at[0], at[1]),
                ("cubicTo", 6, not null) => result.CubicTo(at[0], at[1], at[2], at[3], at[4], at[5]),
                _ => throw new ArgumentException(path + " starts with moveTo and holds moveTo, lineTo and cubicTo commands with their coordinates.")
            };
        }
        return result ?? throw new ArgumentException(path + " needs at least one command.");
    }

    private static void ReadLabel(TextStyleOverride style, Dictionary<string, GeoJsonValue> source, string path) {
        if (source.TryGetValue("fontFamily", out var family)) style.FontFamily = family.AsString(path + ".fontFamily");
        if (source.TryGetValue("fontSize", out var size)) style.FontSize = size.AsNumber(path + ".fontSize");
        if (source.TryGetValue("fontWeight", out var weight)) style.FontWeight = TextStyleOverride.ParseFontWeight(weight.AsString(path + ".fontWeight")) ?? throw new FormatException(path + ".fontWeight must be a font weight.");
        if (source.TryGetValue("color", out var color)) style.Color = Hex(color.AsString(path + ".color"), "dataLabel.color");
        if (source.TryGetValue("letterSpacing", out var spacing)) style.LetterSpacing = spacing.AsNumber(path + ".letterSpacing");
        if (source.TryGetValue("italic", out var italic)) style.Italic = italic.AsBoolean(path + ".italic");
        if (source.TryGetValue("underline", out var underline)) style.UnderlineStyle = ParseName<TextDecorationStyle>(underline.AsString(path + ".underline"), "underline style");
        if (source.TryGetValue("strikethrough", out var strike)) style.StrikethroughStyle = ParseName<TextDecorationStyle>(strike.AsString(path + ".strikethrough"), "strikethrough style");
        if (source.TryGetValue("baseline", out var baseline)) style.Baseline = ParseName<TextBaseline>(baseline.AsString(path + ".baseline"), "text baseline");
        if (source.TryGetValue("textCase", out var textCase)) style.TextCase = ParseName<TextCaseTransform>(textCase.AsString(path + ".textCase"), "text case");
        if (source.TryGetValue("language", out var language)) style.OpenTypeLanguageTag = language.AsString(path + ".language");
        if (source.TryGetValue("colorPalette", out var palette)) style.ColorPaletteIndex = WholeNumber(palette.AsNumber(path + ".colorPalette"), path + ".colorPalette");
        if (source.TryGetValue("variations", out var variations))
            style.Variations = new FontVariationSettings(variations.AsObject(path + ".variations").Select(axis => new KeyValuePair<string, double>(axis.Key, axis.Value.AsNumber(path + ".variations"))));
    }

    private static int WholeNumber(double value, string path) =>
        value >= 0 && value <= int.MaxValue && Math.Floor(value) == value ? (int)value : throw new ArgumentException(path + " must be a whole number.");

    private void WriteSeriesDefaults(VisualArtifactInterchangeJsonWriter writer) {
        if (_seriesDefaults.Count == 0) return;
        writer.Property("series"); writer.StartObject();
        foreach (var kind in _seriesDefaults.Keys.OrderBy(kind => kind)) {
            var defaults = _seriesDefaults[kind];
            writer.Property(CamelCase(kind.ToString())); writer.StartObject();
            if (defaults.StrokeWidth is { } width) WriteNumber(writer, "strokeWidth", width);
            if (defaults.Dash is { } dash) { writer.Property("dash"); writer.StartArray(); foreach (var length in dash) writer.Number(length); writer.EndArray(); }
            if (defaults.Interpolation is { } curve) { writer.Property("curve"); writer.String(CamelCase(curve.ToString())); }
            if (defaults.CornerRadius is { } radius) WriteNumber(writer, "cornerRadius", radius);
            if (defaults.Markers.IsConfigured) WriteMarker(writer, defaults.Markers);
            if (defaults.DataLabelStyle.HasOverrides) WriteLabel(writer, defaults.DataLabelStyle);
            writer.EndObject();
        }
        writer.EndObject();
    }

    private static void WriteMarker(VisualArtifactInterchangeJsonWriter writer, ChartMarkerOptions markers) {
        writer.Property("marker"); writer.StartObject();
        if (markers.HasShape) { writer.Property("shape"); writer.String(CamelCase(markers.Shape.ToString())); }
        if (markers.Radius is { } radius) WriteNumber(writer, "radius", radius);
        if (markers.Enabled is { } enabled) { writer.Property("enabled"); writer.Boolean(enabled); }
        if (markers.StrokeWidth is { } width) WriteNumber(writer, "strokeWidth", width);
        if (markers.Fill is { } fill) WriteColor(writer, "fill", fill);
        if (markers.Stroke is { } stroke) WriteColor(writer, "stroke", stroke);
        if (markers.HasStrokeDashOffset) WriteNumber(writer, "strokeDashOffset", markers.StrokeDashOffset);
        if (markers.OutlineStroke is { } outline) {
            writer.Property("outline"); writer.StartObject();
            if (outline.Color is { } color) WriteColor(writer, "color", color);
            if (outline.Width is { } outlineWidth) WriteNumber(writer, "width", outlineWidth);
            if (outline.Opacity != 1) WriteNumber(writer, "opacity", outline.Opacity);
            if (outline.Dash is { } dash) { writer.Property("dash"); writer.StartArray(); foreach (var length in dash) writer.Number(length); writer.EndArray(); }
            writer.EndObject();
        }
        if (markers.CustomPath is { } path) {
            writer.Property("path"); writer.StartArray();
            foreach (var command in path.Commands) {
                writer.StartArray(); writer.String(CamelCase(command.Kind.ToString()));
                if (command.Kind == ChartPathCommandKind.CubicTo) {
                    writer.Number(command.Control1X); writer.Number(command.Control1Y); writer.Number(command.Control2X); writer.Number(command.Control2Y);
                }
                writer.Number(command.X); writer.Number(command.Y); writer.EndArray();
            }
            writer.EndArray();
        }
        writer.EndObject();
    }

    private static void WriteLabel(VisualArtifactInterchangeJsonWriter writer, TextStyleOverride style) {
        writer.Property("dataLabel"); writer.StartObject();
        if (style.FontFamily != null) { writer.Property("fontFamily"); writer.String(style.FontFamily); }
        if (style.FontSize is { } size) WriteNumber(writer, "fontSize", size);
        if (style.FontWeight != null) { writer.Property("fontWeight"); writer.String(style.FontWeight.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
        if (style.Color is { } color) WriteColor(writer, "color", color);
        if (style.LetterSpacing is { } spacing) WriteNumber(writer, "letterSpacing", spacing);
        if (style.ItalicOverride is { } italic) { writer.Property("italic"); writer.Boolean(italic); }
        // Turning a line on or off also sets its style, so the style alone carries both.
        if (style.UnderlineStyle is { } underline) { writer.Property("underline"); writer.String(CamelCase(underline.ToString())); }
        if (style.StrikethroughStyle is { } strike) { writer.Property("strikethrough"); writer.String(CamelCase(strike.ToString())); }
        if (style.Baseline is { } baseline) { writer.Property("baseline"); writer.String(CamelCase(baseline.ToString())); }
        if (style.TextCase is { } textCase) { writer.Property("textCase"); writer.String(CamelCase(textCase.ToString())); }
        if (style.OpenTypeLanguageTag is { } language) { writer.Property("language"); writer.String(language); }
        if (style.ColorPaletteIndex is { } palette) WriteNumber(writer, "colorPalette", palette);
        if (style.Variations is { } variations) {
            writer.Property("variations"); writer.StartObject();
            foreach (var axis in variations) WriteNumber(writer, axis.Key, axis.Value);
            writer.EndObject();
        }
        writer.EndObject();
    }

    private static T ParseName<T>(string text, string what) where T : struct, Enum {
        // Names only: Enum.TryParse would also accept numeric strings and comma lists.
        if (text.Length == 0 || !text.All(char.IsLetter) || !Enum.TryParse<T>(text, true, out var value))
            throw new ArgumentException("Theme uses an unknown " + what + " '" + text + "'.");
        return value;
    }

    private static string CamelCase(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);
}
