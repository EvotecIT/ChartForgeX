using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Svg;
using ChartForgeX.Topology;

namespace ChartForgeX.Drawio;

/// <summary>Interprets the supported stencil drawing commands into paths local to one topology node.</summary>
internal sealed partial class DrawioStencilDrawing {
    private const int MaximumInstructions = 4096;
    private const int MaximumParts = 256;
    private const int MaximumCommands = 4096;
    private const int MaximumSavedStates = 64;
    private const double MaximumCoordinate = 100_000_000;
    private readonly List<TopologyPathDecoration> _paths = new();
    private readonly Stack<PaintState> _states = new();
    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);
    private readonly Action<string> _unsupported;
    private readonly double _scaleX, _scaleY, _cellStrokeWidth;
    private double _offsetX, _offsetY;
    private sealed class Expansion {
        internal Func<string, XElement?> Resolve = _ => null;
        internal readonly HashSet<XElement> Active = new();
        internal int Remaining = MaximumInstructions;
    }
    private Expansion _expansion = new();
    private PaintState _paint;
    private StencilPath? _pending;
    private bool _hasPending;
    private int _commands;

    private DrawioStencilDrawing(XElement shape, double width, double height, ChartColor fill, ChartColor stroke,
        double strokeWidth, IReadOnlyList<double>? dashPattern, Action<string> unsupported) {
        _unsupported = unsupported;
        _cellStrokeWidth = strokeWidth;
        if (shape.Name != "shape") throw new FormatException("A stencil definition requires an unqualified shape element.");
        var sourceWidth = Number(shape, "w", 0.001, MaximumCoordinate, 100);
        var sourceHeight = Number(shape, "h", 0.001, MaximumCoordinate, 100);
        _scaleX = width / sourceWidth;
        _scaleY = height / sourceHeight;
        switch ((string?)shape.Attribute("aspect")) {
            case "fixed":
                _scaleX = _scaleY = MinimumScale;
                _offsetX = (width - sourceWidth * _scaleX) / 2;
                _offsetY = (height - sourceHeight * _scaleY) / 2;
                break;
            case null:
            case "variable":
                break;
            default:
                Report("The stencil has an unsupported aspect setting and was stretched to the cell bounds.");
                break;
        }
        var initialWidth = (string?)shape.Attribute("strokewidth") == "inherit"
            ? strokeWidth : Number(shape, "strokewidth", 0, 4096, 1) * MinimumScale;
        _paint = new PaintState {
            Fill = fill, Stroke = stroke, Width = initialWidth,
            Alpha = 1, FillAlpha = 1, StrokeAlpha = 1,
            Dashed = dashPattern is { Count: > 0 }, InheritedDashes = dashPattern,
            InheritedDashWidth = strokeWidth
        };
        CheckAttributes(shape, "name", "w", "h", "aspect", "strokewidth");
    }

    private double MinimumScale => Math.Min(_scaleX, _scaleY);

    internal static IReadOnlyList<TopologyPathDecoration> Render(XElement shape, double width, double height,
        ChartColor fill, ChartColor stroke, double strokeWidth, IReadOnlyList<double>? dashPattern, Action<string> unsupported, Func<string, XElement?> resolve) {
        if (shape.Descendants().Take(MaximumInstructions + 1).Count() > MaximumInstructions) {
            unsupported("The stencil was omitted because it exceeds the drawing instruction limit.");
            return Array.Empty<TopologyPathDecoration>();
        }
        try {
            var drawing = new DrawioStencilDrawing(shape, width, height, fill, stroke, strokeWidth, dashPattern, unsupported);
            drawing._expansion.Resolve = resolve;
            drawing.Replay(shape);
            return drawing._paths;
        } catch (FormatException error) {
            unsupported(error.Message);
        } catch (ArgumentException) {
            unsupported("The stencil was omitted because its path or paint exceeds the supported rendering limits.");
        }
        return Array.Empty<TopologyPathDecoration>();
    }

    private void Replay(XElement shape) {
        if (_expansion.Active.Count >= 16 || !_expansion.Active.Add(shape))
            throw new FormatException("Recursive or excessively nested stencil inclusion.");
        _expansion.Remaining -= (_expansion.Active.Count == 1 ? 0 : 1) + shape.Descendants().Take(MaximumInstructions + 1).Count();
        if (_expansion.Remaining < 0) throw new FormatException("Expanded stencil exceeds the drawing instruction limit.");
        // The first foreground paint commonly uses the path defined in the background.
        var background = shape.Element("background");
        var foreground = shape.Element("foreground");
        foreach (var section in shape.Elements()) {
            if (ReferenceEquals(section, background) || ReferenceEquals(section, foreground)) continue;
            if (section.Name == "connections") {
                if (section.HasElements) Report("Stencil connection constraints were omitted.");
            } else {
                UnsupportedElement(section);
            }
        }
        ReplaySection(background);
        ReplaySection(foreground);
        _expansion.Active.Remove(shape);
        if (_hasPending && _pending != null) Report("Stencil geometry without a fill or stroke instruction was omitted.");
        if (_states.Count != 0) Report("The stencil contains an unmatched save instruction.");
    }

    private void ReplaySection(XElement? section) {
        if (section == null) return;
        CheckAttributes(section);
        foreach (var instruction in section.Elements()) ReplayInstruction(instruction);
    }

    private void ReplayInstruction(XElement instruction) {
        if (instruction.Name.NamespaceName.Length != 0) {
            UnsupportedGeometry(instruction);
            return;
        }
        switch (instruction.Name.LocalName) {
            case "include-shape":
                IncludeShape(instruction);
                break;
            case "rect":
            case "roundrect":
            case "ellipse":
            case "path":
                if (_hasPending && _pending != null) Report("Stencil geometry without a fill or stroke instruction was omitted.");
                _hasPending = true;
                _pending = ReadGeometry(instruction);
                break;
            case "fill":
            case "stroke":
            case "fillstroke":
                CheckLeaf(instruction);
                PaintPath(instruction.Name.LocalName != "stroke", instruction.Name.LocalName != "fill");
                break;
            case "save":
                CheckLeaf(instruction);
                if (_states.Count == MaximumSavedStates) throw new FormatException("The stencil was omitted because its saved paint states exceed the nesting limit.");
                _states.Push(_paint);
                break;
            case "restore":
                CheckLeaf(instruction);
                if (_states.Count == 0) Report("An unmatched stencil restore instruction was omitted.");
                else _paint = _states.Pop();
                break;
            default:
                if (!ApplyPaint(instruction)) UnsupportedGeometry(instruction);
                break;
        }
    }

    private void IncludeShape(XElement item) {
        CheckLeaf(item, "name", "x", "y", "w", "h");
        var name = (string?)item.Attribute("name") ?? "";
        var definition = _expansion.Resolve(name);
        if (definition == null) {
            Report("The included shape was not found in the stencil libraries.");
            return;
        }
        var x = Number(item, "x", -MaximumCoordinate, MaximumCoordinate, 0);
        var y = Number(item, "y", -MaximumCoordinate, MaximumCoordinate, 0);
        var origin = Project(x, y);
        var width = Number(item, "w", .001, MaximumCoordinate) * _scaleX;
        var height = Number(item, "h", .001, MaximumCoordinate) * _scaleY;
        var child = new DrawioStencilDrawing(definition, width, height, _paint.Fill, _paint.Stroke,
            _cellStrokeWidth, null, _unsupported) { _expansion = _expansion };
        child._offsetX += origin.X;
        child._offsetY += origin.Y;
        var pen = child._paint.Width;
        child._paint = _paint;
        child._paint.Width = pen;
        child.Replay(definition);
        // Includes share the drawing canvas. Only an explicit restore rolls back the paint.
        _paint = child._paint;
        if (child._paths.Count > MaximumParts - _paths.Count || child._commands > MaximumCommands - _commands)
            throw new FormatException("Included shapes exceed the stencil drawing limit.");
        _commands += child._commands;
        foreach (var part in child._paths)
            _paths.Add(new TopologyPathDecoration("part-" + (_paths.Count + 1).ToString(CultureInfo.InvariantCulture),
                new SvgPathData(part.Commands), part.Fill, part.Stroke, part.StrokeWidth, part.Close, part.DashPattern));
    }

    private void PaintPath(bool fill, bool stroke) {
        if (!_hasPending) {
            Report("A stencil fill or stroke with no preceding geometry was omitted.");
            return;
        }
        _hasPending = false;
        var geometry = _pending;
        _pending = null;
        if (geometry == null) return;
        var fillColor = fill ? VisiblePaint(_paint.Fill, _paint.FillAlpha) : null;
        var strokeColor = stroke ? VisiblePaint(_paint.Stroke, _paint.StrokeAlpha) : null;
        if (fillColor == null && strokeColor == null) return;
        if (_paths.Count == MaximumParts || geometry.CommandCount > MaximumCommands - _commands)
            throw new FormatException("The stencil was omitted because its painted paths exceed the drawing limit.");
        _commands += geometry.CommandCount;
        if (fillColor != null && geometry.Subpaths > 1)
            Report("A compound stencil fill uses the native even-odd fill rule.");
        if (strokeColor != null && geometry.HasMixedClosure)
            Report("A mixed open and closed stencil path uses explicit closing segments.");
        _paths.Add(new TopologyPathDecoration("part-" + (_paths.Count + 1).ToString(CultureInfo.InvariantCulture),
            geometry.Data, fillColor, strokeColor, strokeColor == null ? 0 : Math.Max(.01, _paint.Width),
            geometry.AllClosed, strokeColor == null ? null : StrokeDashes()));
    }

    private ChartColor? VisiblePaint(ChartColor paint, double alpha) {
        var result = paint.WithOpacity(paint.A / 255d * _paint.Alpha * alpha);
        return result.A == 0 ? (ChartColor?)null : result;
    }

    private void UnsupportedGeometry(XElement element) {
        UnsupportedElement(element);
        // Some unimplemented commands create their own geometry. A subsequent paint
        // must never reuse the previous path after one of those commands.
        _hasPending = true;
        _pending = null;
    }

    private void UnsupportedElement(XElement element) =>
        Report("The stencil instruction '" + SafeName(element.Name.LocalName) + "' was omitted.");

    private void CheckLeaf(XElement element, params string[] allowedAttributes) {
        CheckAttributes(element, allowedAttributes);
        if (element.HasElements) Report("Nested instructions inside stencil '" + SafeName(element.Name.LocalName) + "' were omitted.");
    }

    private void CheckAttributes(XElement element, params string[] allowed) {
        foreach (var attribute in element.Attributes())
            if (attribute.Name.NamespaceName.Length != 0 || !allowed.Contains(attribute.Name.LocalName, StringComparer.Ordinal))
                Report("The stencil attribute '" + SafeName(attribute.Name.LocalName) + "' was omitted.");
    }

    private void Report(string message) {
        if (_reported.Count >= 12) {
            const string limit = "Additional unsupported stencil instructions were omitted.";
            if (_reported.Add(limit)) _unsupported(limit);
        } else if (_reported.Add(message)) _unsupported(message);
    }

    private static double Number(XElement element, string attribute, double minimum, double maximum, double? fallback = null) {
        var value = (string?)element.Attribute(attribute);
        if (value == null && fallback.HasValue) return fallback.Value;
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && number >= minimum && number <= maximum) return number;
        throw new FormatException("The stencil was omitted because its '" + attribute + "' value on '"
            + SafeName(element.Name.LocalName) + "' is missing or out of range.");
    }

    private static string SafeName(string name) => name.Length <= 40 ? name : name.Substring(0, 40);
}
