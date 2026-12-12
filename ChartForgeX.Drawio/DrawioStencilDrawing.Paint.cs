using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioStencilDrawing {
    private struct PaintState {
        internal ChartColor Fill, Stroke;
        internal double Width, Alpha, FillAlpha, StrokeAlpha;
        internal bool Dashed;
        internal IReadOnlyList<double>? InheritedDashes, StencilDashes;
        internal double InheritedDashWidth;
    }

    private bool ApplyPaint(XElement instruction) {
        switch (instruction.Name.LocalName) {
            case "strokecolor":
                _paint.Stroke = Color(instruction, _paint.Stroke);
                break;
            case "fillcolor":
                _paint.Fill = Color(instruction, _paint.Fill);
                break;
            case "alpha":
                _paint.Alpha = Alpha(instruction);
                break;
            case "fillalpha":
                _paint.FillAlpha = Alpha(instruction);
                break;
            case "strokealpha":
                _paint.StrokeAlpha = Alpha(instruction);
                break;
            case "strokewidth":
                CheckLeaf(instruction, "width", "fixed");
                var fixedWidth = (string?)instruction.Attribute("fixed");
                if (fixedWidth is not (null or "0" or "1"))
                    Report("An unsupported stencil fixed stroke width setting was ignored.");
                _paint.Width = Number(instruction, "width", 0, 4096) * (fixedWidth == "1" ? 1 : MinimumScale);
                break;
            case "dashed":
                CheckLeaf(instruction, "dashed");
                var dashed = (string?)instruction.Attribute("dashed");
                if (dashed is "0" or "1") _paint.Dashed = dashed == "1";
                else Report("An invalid stencil dashed stroke setting was ignored.");
                break;
            case "dashpattern":
                CheckLeaf(instruction, "pattern");
                var dashes = ParseDashPattern((string?)instruction.Attribute("pattern"));
                if (dashes == null) Report("An invalid stencil dash pattern was ignored.");
                else _paint.StencilDashes = dashes.Select(length => length * MinimumScale).ToArray();
                break;
            case "linecap":
                CheckLeaf(instruction, "cap");
                if ((string?)instruction.Attribute("cap") is not ("flat" or "butt"))
                    Report("A stencil line cap was approximated by a flat cap.");
                break;
            case "linejoin":
                CheckLeaf(instruction, "join");
                if ((string?)instruction.Attribute("join") != "miter")
                    Report("A stencil line join was approximated by a miter join.");
                break;
            case "miterlimit":
                CheckLeaf(instruction, "limit");
                if (Number(instruction, "limit", 1, 4096) != 4)
                    Report("A stencil miter limit was approximated by the native limit.");
                break;
            case "fontcolor":
            case "fontstyle":
            case "fontfamily":
            case "fontsize":
                UnsupportedElement(instruction);
                break;
            default:
                return false;
        }
        return true;
    }

    private ChartColor Color(XElement instruction, ChartColor previous) {
        CheckLeaf(instruction, "color");
        var color = (string?)instruction.Attribute("color");
        if (color == "none") return ChartColor.Transparent;
        if (color == "fill") return _paint.Fill;
        if (color == "stroke") return _paint.Stroke;
        if (ChartColor.TryParse(color, out var literal) && literal.CssVariable == null) return literal;
        Report("An unsupported stencil color was omitted.");
        return previous;
    }

    private double Alpha(XElement instruction) {
        CheckLeaf(instruction, "alpha");
        return Number(instruction, "alpha", 0, 1);
    }

    private static double[]? ParseDashPattern(string? value) {
        if (string.IsNullOrWhiteSpace(value) || value!.Length > 512) return null;
        var parts = value.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 1 || parts.Length > 32) return null;
        var dashes = new double[parts.Length];
        for (var index = 0; index < dashes.Length; index++) {
            if (!double.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out var length)
                || !(length > 0 && length <= 4096)) return null;
            dashes[index] = length;
        }
        return dashes;
    }

    private IReadOnlyList<double>? StrokeDashes() {
        if (!_paint.Dashed) return null;
        if (_paint.StencilDashes != null) {
            var scale = Math.Max(.01, _paint.Width);
            return _paint.StencilDashes.Select(length => length * scale).ToArray();
        }
        if (_paint.InheritedDashes == null) {
            var length = 3 * Math.Max(.01, _paint.Width);
            return new[] { length, length };
        }
        // The adapter provides already sized cell dashes. Fixed dash style is not
        // distinguishable from ordinary dash style after a stencil changes the width.
        if (_paint.Width != _paint.InheritedDashWidth)
            Report("The stencil overrides a cell stroke width and retains its resolved cell dash pattern.");
        return _paint.InheritedDashes;
    }
}
