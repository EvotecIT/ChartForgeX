using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Typography;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

/// <summary>Collects native geometry and already positioned text without an SVG intermediate.</summary>
internal sealed partial class VisualSceneBuilder {
    private readonly VisualSize _size;
    private readonly FontSpec _font;
    private readonly List<VisualSceneNode> _nodes = new();
    private readonly Stack<GroupScope> _groups = new();
    private readonly Dictionary<int, VisualSceneTextFace> _faces = new();
    private readonly List<VisualDiagnostic> _diagnostics = new();
    private readonly List<VisualSemanticRegion> _regions = new();
    internal ChartDataProjection? DataProjection { get; set; }
    /// <summary>Gets or sets the axis breaks this drawing shows, for its description.</summary>
    internal IReadOnlyList<ChartAxisBreakFacts>? AxisBreaks { get; set; }
    // Chart preparation sets this logical-size floor; document/diagram scenes retain their authored text sizes.
    internal double MinimumTextSize { get; set; }
    /// <summary>Whether only pixels leave this scene; see <see cref="VisualRenderContext.PixelsOnly"/>. Facts that decide paint are still captured.</summary>
    internal bool PixelsOnly { get; set; }

    private readonly VisualSceneTextCapture? _textCapture;
    internal VisualSceneBuilder(VisualSize size, FontSpec font) : this(size, font, null) { }
    internal VisualSceneBuilder(VisualSize size, FontSpec font, VisualSceneTextCapture? textCapture) {
        _textCapture = textCapture;
        VisualSize.Positive(size.Width, nameof(size)); VisualSize.Positive(size.Height, nameof(size));
        _size = size;
        _font = (font ?? throw new ArgumentNullException(nameof(font))).Clone();
    }
    internal VisualSize Size => _size;

    internal void Rect(ChartRect bounds, ChartColor? fill, ChartColor? stroke = null, double strokeWidth = 1,
        double radius = 0, string? role = null, string? id = null, VisualScenePaintBinding? paint = null, double opacity = 1, VisualCorners corners = VisualCorners.All) {
        ValidateRect(bounds); NonNegative(radius, nameof(radius)); NonNegative(strokeWidth, nameof(strokeWidth));
        _nodes.Add(new VisualSceneRectangle(bounds, Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2), fill, stroke, strokeWidth, role, id, paint, opacity, corners));
    }

    internal void Line(double x1, double y1, double x2, double y2, ChartColor color, double width = 1,
        string? role = null, string? id = null, double[]? dash = null, VisualScenePaintBinding? paint = null, double dashOffset = 0, double opacity = 1) {
        NonNegative(width, nameof(width));
        ChartGuards.Finite(dashOffset, nameof(dashOffset));
        if (dash != null) foreach (var length in dash) {
            ChartGuards.Finite(length, nameof(dash));
            if (length <= 0) throw new ArgumentOutOfRangeException(nameof(dash), "Dash lengths must be positive.");
        }
        _nodes.Add(new VisualSceneLine(new ChartPoint(x1, y1), new ChartPoint(x2, y2), color, width, role, id, dash, paint, dashOffset, opacity));
    }

    internal void Ellipse(double cx, double cy, double rx, double ry, ChartColor? fill, ChartColor? stroke = null,
        double strokeWidth = 1, string? role = null, string? id = null, VisualScenePaintBinding? paint = null, double opacity = 1) {
        ChartGuards.Finite(cx, nameof(cx)); ChartGuards.Finite(cy, nameof(cy));
        NonNegative(rx, nameof(rx)); NonNegative(ry, nameof(ry)); NonNegative(strokeWidth, nameof(strokeWidth));
        _nodes.Add(new VisualSceneEllipse(cx, cy, rx, ry, fill, stroke, strokeWidth, role, id, paint, opacity));
    }

    internal void Path(ChartPath path, ChartColor? fill = null, ChartColor? stroke = null, double strokeWidth = 1,
        string? role = null, string? id = null, bool close = false, double[]? dash = null,
        VisualStrokeCap cap = VisualStrokeCap.Round, VisualStrokeJoin join = VisualStrokeJoin.Round, VisualScenePaintBinding? paint = null, double dashOffset = 0, double opacity = 1) {
        if (path == null) throw new ArgumentNullException(nameof(path));
        NonNegative(strokeWidth, nameof(strokeWidth));
        ChartGuards.Finite(dashOffset, nameof(dashOffset));
        if (!Enum.IsDefined(typeof(VisualStrokeCap), cap)) throw new ArgumentOutOfRangeException(nameof(cap));
        if (!Enum.IsDefined(typeof(VisualStrokeJoin), join)) throw new ArgumentOutOfRangeException(nameof(join));
        if (dash != null) foreach (var length in dash) VisualSize.Positive(length, nameof(dash));
        // Points are finite already.
        if (path.Commands is not PolylineCommands) foreach (var command in path.Commands) {
            if (command.Kind is not (ChartPathCommandKind.MoveTo or ChartPathCommandKind.LineTo or ChartPathCommandKind.CubicTo)) throw new ArgumentException("Unknown path command.", nameof(path));
            ChartGuards.Finite(command.X, nameof(path)); ChartGuards.Finite(command.Y, nameof(path));
            ChartGuards.Finite(command.Control1X, nameof(path)); ChartGuards.Finite(command.Control1Y, nameof(path));
            ChartGuards.Finite(command.Control2X, nameof(path)); ChartGuards.Finite(command.Control2Y, nameof(path));
        }
        _nodes.Add(new VisualScenePath(path, close, fill, stroke, strokeWidth, role, id, dash, cap, join, paint, dashOffset, opacity));
    }

    /// <summary>Adds a clockwise slice in radians, including a full-ring case without a radial seam.</summary>
    internal void Slice(double cx, double cy, double outerRadius, double innerRadius, double start, double sweep,
        ChartColor fill, ChartColor? stroke = null, double strokeWidth = 1, string? role = null, string? id = null, VisualScenePaintBinding? paint = null, double cornerRadius = 0, double opacity = 1) {
        ChartGuards.Finite(cx, nameof(cx)); ChartGuards.Finite(cy, nameof(cy)); ChartGuards.Finite(start, nameof(start));
        NonNegative(outerRadius, nameof(outerRadius)); NonNegative(innerRadius, nameof(innerRadius));
        NonNegative(sweep, nameof(sweep)); NonNegative(strokeWidth, nameof(strokeWidth)); NonNegative(cornerRadius, nameof(cornerRadius));
        if (innerRadius > outerRadius) throw new ArgumentOutOfRangeException(nameof(innerRadius));
        if (sweep > Math.PI * 2 + 0.000001) throw new ArgumentOutOfRangeException(nameof(sweep));
        var rounded = ChartSlicePathGeometry.RoundedPath(cx, cy, outerRadius, innerRadius, start, sweep, cornerRadius);
        if (rounded != null) {
            Path(rounded, fill, stroke, strokeWidth, role, id, close: true, paint: paint, opacity: opacity);
            return;
        }
        _nodes.Add(new VisualSceneSlice(cx, cy, outerRadius, innerRadius, start, Math.Min(sweep, Math.PI * 2), fill, stroke, strokeWidth, role, id, paint, opacity));
    }

    internal void MarkerRun(VisualSceneMarkerRun run) => _nodes.Add(run ?? throw new ArgumentNullException(nameof(run)));

    /// <summary>The nodes a drawing step adds, without adding them.</summary>
    internal IReadOnlyList<VisualSceneNode> Capture(Action<VisualSceneBuilder> draw) {
        var first = _nodes.Count;
        draw(this);
        var captured = _nodes.GetRange(first, _nodes.Count - first);
        _nodes.RemoveRange(first, captured.Count);
        return captured;
    }

    internal TextMetrics MeasureText(string text, double size, int weight = 400) => Face(weight).Measure(text, size);
    internal TextMetrics MeasureText(string text, TextStyle style) => StyleFace(style).Measure(text, style.EffectiveFontSize);
    /// <summary>Measures many captions of one style, which must not change meanwhile, with its face resolved once.</summary>
    internal Func<string, TextMetrics> TextMeasurer(TextStyle style) {
        var face = StyleFace(style); var size = style.EffectiveFontSize;
        return text => face.Measure(text, size);
    }
    internal double TextAscent(double size, int weight = 400) => Face(weight).Ascent(size);
    internal double TextAscent(TextStyle style) => StyleFace(style).Ascent(style.EffectiveFontSize);
    internal double TextAscentEnvelope(TextStyle style) => StyleFace(style).AscentEnvelope(style.EffectiveFontSize);

    internal void AddDiagnostic(VisualDiagnostic diagnostic) => _diagnostics.Add(diagnostic ?? throw new ArgumentNullException(nameof(diagnostic)));
    internal void AddRegion(VisualSemanticRegion region) => _regions.Add(region ?? throw new ArgumentNullException(nameof(region)));

    internal void Text(string text, double x, double baseline, double size, ChartColor color, int weight = 400,
        string? role = null, string? id = null, TextAlignment alignment = TextAlignment.Left, SvgPaint? paint = null,
        ChartColor? stroke = null, double strokeWidth = 0, SvgPaint? strokePaint = null) {
        ChartGuards.Finite(x, nameof(x)); ChartGuards.Finite(baseline, nameof(baseline));
        ChartGuards.Finite(strokeWidth, nameof(strokeWidth));
        if (strokeWidth < 0) throw new ArgumentOutOfRangeException(nameof(strokeWidth));
        if (!Enum.IsDefined(typeof(TextAlignment), alignment)) throw new ArgumentOutOfRangeException(nameof(alignment));
        VisualSize.Positive(size, nameof(size));
        if (size < MinimumTextSize) return;
        _nodes.Add(new VisualSceneText(Face(weight).Prepare(text, size), x, baseline, color, alignment, role, id, paint, stroke, strokeWidth, strokePaint));
    }

    internal void Text(string text, double x, double baseline, TextStyle style, string? role = null, string? id = null, SvgPaint? paint = null,
        ChartColor? stroke = null, double strokeWidth = 0, SvgPaint? strokePaint = null,
        ChartColor? color = null, TextAlignment? alignment = null) {
        if (style == null) throw new ArgumentNullException(nameof(style));
        ChartGuards.Finite(x, nameof(x)); ChartGuards.Finite(baseline, nameof(baseline));
        ChartGuards.Finite(strokeWidth, nameof(strokeWidth));
        if (strokeWidth < 0) throw new ArgumentOutOfRangeException(nameof(strokeWidth));
        VisualSize.Positive(style.EffectiveFontSize, nameof(style));
        if (style.EffectiveFontSize < MinimumTextSize) return;
        var prepared = StyleFace(style).Prepare(text, style.EffectiveFontSize);
        baseline += VisualSceneTextFace.BaselineOffset(style);
        var actualColor = color ?? style.Color;
        var actualAlignment = alignment ?? style.Alignment;
        if (!Enum.IsDefined(typeof(TextAlignment), actualAlignment)) throw new ArgumentOutOfRangeException(nameof(alignment));
        _nodes.Add(new VisualSceneText(prepared, x, baseline, actualColor, actualAlignment, role, id, paint, stroke, strokeWidth, strokePaint));
        if (color.HasValue || alignment.HasValue) {
            var decorated = style.Clone();
            decorated.Color = actualColor; decorated.Alignment = actualAlignment;
            AddTextDecorations(prepared, x, baseline, decorated, paint);
        } else AddTextDecorations(prepared, x, baseline, style, paint);
    }

    internal IDisposable PushClip(ChartRect bounds) {
        ValidateRect(bounds);
        return OpenGroup(new VisualSceneGroup(null, null, bounds, null));
    }

    /// <summary>Names raw source eligibility without removing descriptive groups or regions.</summary>
    internal IDisposable PushSourceX(CartesianXSourceAdmission sourceX) => OpenGroup(new VisualSceneGroup(null, null, null, null, sourceX: sourceX));

    internal IDisposable PushGroup(string? id, string? role, IReadOnlyDictionary<string, string>? metadata = null, double opacity = 1) {
        if (metadata != null) foreach (var item in metadata) {
            // Native semantic attributes are data, never event handlers, style or markup.
            if (item.Key != "aria-label" && item.Key != "role" && item.Key != "class" && (!item.Key.StartsWith("data-", StringComparison.Ordinal) || item.Key.Length <= 5)
                || item.Key == "data-cfx-role")
                throw new ArgumentException("Scene metadata must use data- attributes, aria-label, role or class, without overriding the scene role.", nameof(metadata));
            foreach (var c in item.Key) if (!(char.IsLetterOrDigit(c) || c == '-' || c == '_'))
                throw new ArgumentException("Scene metadata has an invalid attribute name.", nameof(metadata));
        }
        return OpenGroup(new VisualSceneGroup(role, id, null, metadata, null, null, null, null, null, null, null, opacity));
    }

    internal VisualScene Build() {
        if (_groups.Count != 0) throw new InvalidOperationException("Close all scene group scopes before preparing the scene.");
        return new VisualScene(_size, _nodes, _diagnostics, _regions, DataProjection, _valueCapture);
    }

    private VisualSceneTextFace Face(int weight) {
        if (weight < 1 || weight > 1000) throw new ArgumentOutOfRangeException(nameof(weight));
        if (!_faces.TryGetValue(weight, out var face)) {
            if (_textCapture == null) face = new VisualSceneTextFace(_font, weight);
            else { var style = new TextStyle { Font = _font.Clone(), LineHeight = 1 }; style.Font.Weight = weight; face = _textCapture.Bind(style); }
            _faces.Add(weight, face);
        }
        return face;
    }

    private VisualSceneTextFace StyleFace(TextStyle style) => _textCapture?.Bind(style) ?? new VisualSceneTextFace(style);

    private IDisposable OpenGroup(VisualSceneGroup group) {
        var scope = new GroupScope(this); _nodes.Add(group); _groups.Push(scope); return scope;
    }

    private void AddTextDecorations(VisualScenePreparedText text, double x, double baseline, TextStyle style, SvgPaint? paint) {
        var thickness = Math.Max(1, text.Size / 13);
        for (var i = 0; i < text.Lines.Count; i++) {
            var line = text.Lines[i];
            var left = x - (style.Alignment == TextAlignment.Center ? line.Width / 2 : style.Alignment == TextAlignment.Right ? line.Width : 0);
            var y = baseline + i * text.Metrics.LineHeight;
            AddDecoration(left, left + line.Width, y + Math.Max(2, text.Size * 0.12), thickness, style.UnderlineStyle, style.Color, paint);
            AddDecoration(left, left + line.Width, y - text.Size * 0.3, thickness, style.StrikethroughStyle, style.Color, paint);
        }
    }

    private void AddDecoration(double left, double right, double y, double thickness, TextDecorationStyle style, ChartColor color, SvgPaint? paint) {
        if (style == TextDecorationStyle.None || right <= left) return;
        VisualScenePaintBinding? binding = paint.HasValue ? new VisualScenePaintBinding(stroke: paint) : null;
        if (style == TextDecorationStyle.Double) {
            Line(left, y - thickness, right, y - thickness, color, thickness, role: "text-decoration", paint: binding);
            Line(left, y + thickness, right, y + thickness, color, thickness, role: "text-decoration", paint: binding);
        } else if (style == TextDecorationStyle.Wavy) {
            var commands = new List<ChartPathCommand> { ChartPathCommand.MoveTo(left, y) };
            var step = Math.Max(2, thickness * 2.2); var index = 1;
            for (var x = Math.Min(right, left + step); x <= right; x = Math.Min(right, x + step)) {
                commands.Add(ChartPathCommand.LineTo(x, y + (index++ % 2 == 0 ? -1 : 1) * Math.Max(1, thickness * 1.4)));
                if (x >= right) break;
            }
            Path(new ChartPath(commands), stroke: color, strokeWidth: thickness, role: "text-decoration", paint: binding);
        } else {
            var dash = style == TextDecorationStyle.Dotted ? new[] { Math.Max(1, thickness), Math.Max(1, thickness * 1.8) }
                : style == TextDecorationStyle.Dashed ? new[] { Math.Max(2, thickness * 4), Math.Max(1, thickness * 2.5) } : null;
            Line(left, y, right, y, color, thickness, role: "text-decoration", dash: dash, paint: binding);
        }
    }

    private static void NonNegative(double value, string name) {
        ChartGuards.Finite(value, name);
        if (value < 0) throw new ArgumentOutOfRangeException(name);
    }

    private static void ValidateRect(ChartRect bounds) {
        ChartGuards.Finite(bounds.X, nameof(bounds)); ChartGuards.Finite(bounds.Y, nameof(bounds));
        NonNegative(bounds.Width, nameof(bounds)); NonNegative(bounds.Height, nameof(bounds));
    }

    private sealed class GroupScope : IDisposable {
        private VisualSceneBuilder? _builder;
        internal GroupScope(VisualSceneBuilder builder) => _builder = builder;
        public void Dispose() {
            if (_builder == null) return;
            if (_builder._groups.Count == 0 || !ReferenceEquals(_builder._groups.Peek(), this))
                throw new InvalidOperationException("Scene groups must be closed in reverse order.");
            _builder._groups.Pop(); _builder._nodes.Add(new VisualSceneEndGroup()); _builder = null;
        }
    }
}
