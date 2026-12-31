using System;
using ChartForgeX.Primitives;

namespace ChartForgeX.Core;

/// <summary>
/// Represents fixed chart annotation geometry and identity with optional mutable authoring stroke styling.
/// </summary>
public sealed partial class ChartAnnotation {
    /// <summary>Gets the authored source identity, or null for an anonymous annotation local to the current chart source.</summary>
    public ChartAnnotationId? Id { get; }

    // Statistical helpers describe source Y values; preparation resolves their physical axis.
    internal bool FollowsSeriesValueAxis { get; set; }
    // Classic Gantt charts and timelines keep authored clock times; every other axis uses the UTC values.
    internal double? ScheduleValue { get; set; }
    internal double? ScheduleEndValue { get; set; }
    // Default reference lines follow the prepared theme; explicitly authored colors remain authoritative.
    internal bool UsesThemeColor { get; set; }

    /// <summary>
    /// Gets the annotation kind.
    /// </summary>
    public ChartAnnotationKind Kind { get; }

    /// <summary>
    /// Gets the first annotation value.
    /// </summary>
    public double Value { get; private set; }

    /// <summary>
    /// Gets the second annotation value for band annotations.
    /// </summary>
    public double? EndValue { get; private set; }

    /// <summary>
    /// Gets the annotation label.
    /// </summary>
    public string Label { get; }

    /// <summary>
    /// Gets whether the label is painted beside the annotation. A hidden label remains
    /// available in accessible descriptions and exported semantic metadata.
    /// </summary>
    public bool ShowLabel { get; }

    /// <summary>
    /// Gets the annotation color.
    /// </summary>
    public ChartColor Color { get; }

    /// <summary>
    /// Gets the annotation opacity used for band fills.
    /// </summary>
    public double Opacity { get; }

    /// <summary>Gets or sets optional reference-line stroke overrides used by the next preparation. Band fills retain their own color and opacity.</summary>
    /// <remarks>This is mutable authoring state. Changing it does not alter previously prepared SVG, PNG or semantic output.</remarks>
    public ChartStrokeStyle? StrokeStyle { get; set; }

    /// <summary>Gets or sets the value axis that positions a horizontal reference line or band.</summary>
    /// <remarks>
    /// <see cref="ChartAxisSide.Secondary"/> places a threshold in the units of a series on the secondary Y axis, for example
    /// a latency limit drawn over request-volume columns. The annotation then widens the secondary domain instead of the
    /// primary one. Vertical lines and bands always follow the X axis, so only horizontal kinds accept the secondary side.
    /// Preparation rejects a secondary annotation on a horizontal-orientation or non-Cartesian chart and on a chart with
    /// no series on the secondary axis.
    /// </remarks>
    public ChartAxisSide ValueAxis {
        get => _valueAxis;
        set {
            if (!Enum.IsDefined(typeof(ChartAxisSide), value)) throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown axis side.");
            if (value == ChartAxisSide.Secondary && Kind is not (ChartAnnotationKind.HorizontalLine or ChartAnnotationKind.HorizontalBand))
                throw new NotSupportedException("Only horizontal reference lines and bands can follow the secondary value axis; "
                    + Kind + " annotations use the X axis or their own source Y axis.");
            _valueAxis = value;
        }
    }
    private ChartAxisSide _valueAxis;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChartAnnotation"/> class.
    /// </summary>
    /// <param name="kind">The annotation kind.</param>
    /// <param name="value">The first annotation value.</param>
    /// <param name="endValue">The second annotation value for bands.</param>
    /// <param name="label">The annotation label.</param>
    /// <param name="color">The annotation color.</param>
    /// <param name="opacity">The annotation opacity used for band fills.</param>
    /// <param name="showLabel">Whether to paint the label. False retains its accessible and semantic content.</param>
    public ChartAnnotation(ChartAnnotationKind kind, double value, double? endValue, string label, ChartColor color, double opacity, bool showLabel = true) {
        if (!Enum.IsDefined(typeof(ChartAnnotationKind), kind)) throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown annotation kind.");
        if (kind is ChartAnnotationKind.Note or ChartAnnotationKind.LineSegment or ChartAnnotationKind.ParallelChannel)
            throw new ArgumentException("Source-coordinate annotations require a source geometry factory.", nameof(kind));
        ChartGuards.Finite(value, nameof(value));
        if (endValue.HasValue) ChartGuards.Finite(endValue.Value, nameof(endValue));
        if (kind == ChartAnnotationKind.HorizontalBand || kind == ChartAnnotationKind.VerticalBand) {
            if (!endValue.HasValue) throw new ArgumentException("Band annotations require an end value.", nameof(endValue));
            if (Math.Abs(endValue.Value - value) < double.Epsilon) throw new ArgumentOutOfRangeException(nameof(endValue), endValue.Value, "Band annotation end value must differ from the start value.");
        } else if (endValue.HasValue) {
            throw new ArgumentException("Line annotations must not specify an end value.", nameof(endValue));
        }

        ChartGuards.UnitInterval(opacity, nameof(opacity));
        Kind = kind;
        Value = value;
        EndValue = endValue;
        Label = label ?? throw new ArgumentNullException(nameof(label));
        ShowLabel = showLabel;
        Color = color;
        Opacity = opacity;
    }

    /// <summary>Creates an annotation whose identity survives source replacement and collection reordering.</summary>
    /// <param name="id">The authored identity, unique among annotations within one chart.</param>
    /// <param name="kind">The annotation kind.</param>
    /// <param name="value">The first annotation value.</param>
    /// <param name="endValue">The second annotation value for bands.</param>
    /// <param name="label">The annotation caption, independent of its identity.</param>
    /// <param name="color">The annotation color.</param>
    /// <param name="opacity">The band fill opacity.</param>
    /// <param name="showLabel">Whether to paint the caption while retaining its semantic content.</param>
    public ChartAnnotation(ChartAnnotationId id, ChartAnnotationKind kind, double value, double? endValue, string label,
        ChartColor color, double opacity, bool showLabel = true) : this(kind, value, endValue, label, color, opacity, showLabel) {
        id.Validate();
        Id = id;
    }

    /// <summary>Returns this annotation at the clock times that classic schedules draw.</summary>
    internal ChartAnnotation OnSchedule() {
        if (!ScheduleValue.HasValue) return this;
        var copy = (ChartAnnotation)MemberwiseClone();
        copy.Value = ScheduleValue.Value; copy.EndValue = ScheduleEndValue;
        return copy;
    }

    /// <summary>Copies a threshold or band onto the other physical axis.</summary>
    internal ChartAnnotation Transposed() {
        var kind = Kind switch {
            ChartAnnotationKind.HorizontalLine => ChartAnnotationKind.VerticalLine, ChartAnnotationKind.VerticalLine => ChartAnnotationKind.HorizontalLine,
            ChartAnnotationKind.HorizontalBand => ChartAnnotationKind.VerticalBand, _ => ChartAnnotationKind.HorizontalBand
        };
        var copy = Id is { } id ? new ChartAnnotation(id, kind, Value, EndValue, Label, Color, Opacity, ShowLabel) : new ChartAnnotation(kind, Value, EndValue, Label, Color, Opacity, ShowLabel);
        copy.UsesThemeColor = UsesThemeColor; copy.StrokeStyle = StrokeStyle;
        return copy;
    }
}
