using System;
using ChartForgeX.Core;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

/// <summary>Compiles a model into a detached visual with completed layout.</summary>
public interface IVisualRenderable {
    /// <summary>Prepares geometry, text, semantics and diagnostics once for static export.</summary>
    PreparedVisual Prepare(VisualRenderContext context);
}

/// <summary>A positive logical viewport, independent of raster scale.</summary>
public readonly struct VisualSize {
    /// <summary>Creates a finite positive viewport.</summary>
    public VisualSize(double width, double height) {
        Positive(width, nameof(width)); Positive(height, nameof(height)); Width = width; Height = height;
    }
    /// <summary>Gets the logical width.</summary>
    public double Width { get; }
    /// <summary>Gets the logical height.</summary>
    public double Height { get; }
    internal static void Positive(double value, string name) {
        if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0) throw new ArgumentOutOfRangeException(name, "Value must be finite and positive.");
    }
}

/// <summary>The resolved viewport and outer padding used by every prepared visual.</summary>
public sealed class VisualLayoutOptions {
    /// <summary>Creates a viewport. Hosts implement fit sizing by supplying their measured viewport, or let row charts trim unused height.</summary>
    public VisualLayoutOptions(VisualSize size, double padding = 24, bool fitHeightToContent = false) : this(size, ChartPadding.All(padding), fitHeightToContent) { }
    /// <summary>Creates a fixed viewport with independently configured outer edge insets.</summary>
    public VisualLayoutOptions(VisualSize size, ChartPadding padding, bool fitHeightToContent = false) {
        VisualSize.Positive(size.Width, nameof(size)); VisualSize.Positive(size.Height, nameof(size));
        if (padding.Left + padding.Right >= size.Width || padding.Top + padding.Bottom >= size.Height)
            throw new ArgumentOutOfRangeException(nameof(padding));
        Size = size; PaddingEdges = padding; FitHeightToContent = fitHeightToContent;
    }
    /// <summary>Gets the resolved logical size.</summary>
    public VisualSize Size { get; }
    /// <summary>Gets the smallest outer edge inset. Uniform layouts return their configured scalar padding.</summary>
    /// <remarks>Use <see cref="PaddingEdges"/> when placing content; asymmetric layouts have four independent insets.</remarks>
    public double Padding => Math.Min(Math.Min(PaddingEdges.Left, PaddingEdges.Right), Math.Min(PaddingEdges.Top, PaddingEdges.Bottom));
    /// <summary>Gets the outer edge insets in logical units.</summary>
    public ChartPadding PaddingEdges { get; }
    /// <summary>Gets whether row charts (schedules, progress bars, horizontal bullets, pictorial rows and horizontal linear gauges)
    /// may trim unused height within <see cref="Size"/>. False keeps a fixed host viewport with top-aligned rows.</summary>
    public bool FitHeightToContent { get; }
}

/// <summary>Common title, subtitle, legend and surface configuration.</summary>
public sealed partial class VisualFrame {
    private readonly TextStyle? _titleStyle, _subtitleStyle, _legendStyle;
    /// <summary>Creates an immutable frame configuration.</summary>
    /// <remarks>Omitted legend visibility and placement use the producer's data-aware policy and model configuration.
    /// Supply explicit values to override them, including <c>showLegend: true</c> for a redundant single-series legend.</remarks>
    public VisualFrame(string? title = null, string? subtitle = null, bool? showLegend = null,
        ChartLegendPosition? legendPosition = null, bool showSurface = false, bool transparentBackground = false,
        TextStyle? titleStyle = null, TextStyle? subtitleStyle = null, TextStyle? legendStyle = null,
        int? legendMaximumRows = null, double legendMaximumHeightFraction = 0.35, bool showCard = false, string? legendTitle = null) {
        if (legendPosition.HasValue && !Enum.IsDefined(typeof(ChartLegendPosition), legendPosition.Value)) throw new ArgumentOutOfRangeException(nameof(legendPosition));
        if (legendMaximumRows.HasValue && legendMaximumRows.Value < 1) throw new ArgumentOutOfRangeException(nameof(legendMaximumRows));
        if (double.IsNaN(legendMaximumHeightFraction) || double.IsInfinity(legendMaximumHeightFraction) || legendMaximumHeightFraction <= 0 || legendMaximumHeightFraction > 1)
            throw new ArgumentOutOfRangeException(nameof(legendMaximumHeightFraction));
        Title = title; Subtitle = subtitle; ShowLegend = showLegend ?? true; LegendPosition = legendPosition ?? ChartLegendPosition.TopLeft;
        HasExplicitLegend = showLegend.HasValue; HasExplicitLegendPosition = legendPosition.HasValue;
        ShowSurface = showSurface; TransparentBackground = transparentBackground;
        _titleStyle = titleStyle?.Clone(); _subtitleStyle = subtitleStyle?.Clone(); _legendStyle = legendStyle?.Clone();
        HasExplicitLegendWeight = legendStyle != null;
        LegendMaximumRows = legendMaximumRows; LegendMaximumHeightFraction = legendMaximumHeightFraction;
        ShowCard = showCard;
        LegendTitle = legendTitle;
    }
    /// <summary>Gets the title.</summary>
    public string? Title { get; }
    /// <summary>Gets the subtitle.</summary>
    public string? Subtitle { get; }
    /// <summary>Gets the requested legend visibility. When omitted, the producer resolves its data-aware default.</summary>
    public bool ShowLegend { get; }
    internal bool HasExplicitLegend { get; }
    internal bool HasExplicitLegendPosition { get; }
    internal bool HasExplicitLegendWeight { get; set; }
    /// <summary>Gets an optional measured heading above the legend entries. Null uses the producer's source title.</summary>
    public string? LegendTitle { get; }
    /// <summary>Gets the legend placement.</summary>
    public ChartLegendPosition LegendPosition { get; }
    /// <summary>Gets whether the content surface is filled.</summary>
    public bool ShowSurface { get; }
    /// <summary>Gets whether the complete frame has an elevated card, independently of the content surface.</summary>
    public bool ShowCard { get; }
    /// <summary>Gets whether the outer canvas has no background paint, for overlays and embedding.</summary>
    public bool TransparentBackground { get; }
    /// <summary>Gets a defensive copy of the explicit heading typography.</summary>
    public TextStyle? TitleStyle => _titleStyle?.Clone();
    /// <summary>Gets a defensive copy of the explicit subtitle typography.</summary>
    public TextStyle? SubtitleStyle => _subtitleStyle?.Clone();
    /// <summary>Gets a defensive copy of the explicit legend typography.</summary>
    public TextStyle? LegendStyle => _legendStyle?.Clone();
    /// <summary>Gets the additional legend row limit, including any overflow summary row. Null uses only the height budget.</summary>
    public int? LegendMaximumRows { get; }
    /// <summary>Gets the maximum fraction of the full viewport height occupied by the legend and its spacing.</summary>
    public double LegendMaximumHeightFraction { get; }
    internal VisualFrame WithHeadings(string? title, string? subtitle) => new(title, subtitle, HasExplicitLegend ? ShowLegend : null, HasExplicitLegendPosition ? LegendPosition : null,
        ShowSurface, TransparentBackground, _titleStyle, _subtitleStyle, _legendStyle, LegendMaximumRows, LegendMaximumHeightFraction, ShowCard, LegendTitle) {
        AutomaticLegendPlacement = AutomaticLegendPlacement, HasExplicitLegendWeight = HasExplicitLegendWeight
    };
    internal VisualFrame WithLegendTitle(string? legendTitle) => new(Title, Subtitle, HasExplicitLegend ? ShowLegend : null, HasExplicitLegendPosition ? LegendPosition : null,
        ShowSurface, TransparentBackground, _titleStyle, _subtitleStyle, _legendStyle, LegendMaximumRows, LegendMaximumHeightFraction, ShowCard, legendTitle) {
        AutomaticLegendPlacement = AutomaticLegendPlacement, HasExplicitLegendWeight = HasExplicitLegendWeight
    };

    /// <summary>Whether neither the host nor the model placed the legend, so the frame may move a long legend beside the plot or into columns.</summary>
    internal bool AutomaticLegendPlacement { get; private set; }

    /// <summary>Marks a producer-resolved default position as automatic legend placement.</summary>
    internal VisualFrame WithAutomaticLegendPlacement() => new(Title, Subtitle, HasExplicitLegend ? ShowLegend : null, HasExplicitLegendPosition ? LegendPosition : null,
        ShowSurface, TransparentBackground, _titleStyle, _subtitleStyle, _legendStyle, LegendMaximumRows, LegendMaximumHeightFraction, ShowCard, LegendTitle) {
        AutomaticLegendPlacement = true, HasExplicitLegendWeight = HasExplicitLegendWeight
    };
}

/// <summary>A complete immutable request for shared static rendering.</summary>
public sealed class VisualRenderContext {
    private readonly FontSpec _font;
    /// <summary>Creates a context with the canonical paired palette and Graphite geometry by default.</summary>
    public VisualRenderContext(VisualLayoutOptions? layout = null, VisualTheme? theme = null,
        ThemeMode themeMode = ThemeMode.Light, VisualFrame? frame = null, FontSpec? font = null) {
        if (!Enum.IsDefined(typeof(ThemeMode), themeMode)) throw new ArgumentOutOfRangeException(nameof(themeMode));
        Layout = layout ?? new VisualLayoutOptions(new VisualSize(640, 400));
        Theme = theme ?? VisualTheme.Graphite(); ThemeMode = ThemeModes.Resolve(themeMode); FollowsViewer = themeMode == ThemeMode.Auto; Frame = frame ?? new VisualFrame();
        var typography = Theme.Typography.ForWidth(Layout.Size.Width);
        if (!ReferenceEquals(typography, Theme.Typography)) Theme = Theme.WithTypography(typography);
        _font = font?.Clone() ?? new FontSpec { Family = Theme.Typography.Family };
    }
    internal bool CaptureNativeValueSource { get; private set; }
    internal VisualRenderContext WithNativeValueSource(bool capture) {
        if (capture == CaptureNativeValueSource) return this;
        var copy = Copy(); copy.CaptureNativeValueSource = capture; return copy;
    }
    /// <summary>Whether the host lets readers edit progress rows: an editable progress chart shows its handles.</summary>
    internal bool EditableProgress { get; private set; }
    internal VisualRenderContext WithEditableProgress(bool editable) {
        if (editable == EditableProgress) return this;
        var copy = Copy(); copy.EditableProgress = editable; return copy;
    }
    internal bool CaptureScheduleRows { get; private set; }
    internal VisualRenderContext WithScheduleRows(bool capture) {
        if (capture == CaptureScheduleRows) return this;
        var copy = Copy(); copy.CaptureScheduleRows = capture; return copy;
    }
    /// <summary>Whether classic Gantt sections carry the row geometry the browser adapter collapses them with.</summary>
    internal bool CaptureScheduleSections { get; private set; }
    internal VisualRenderContext WithScheduleSections(bool capture) {
        if (capture == CaptureScheduleSections) return this;
        var copy = Copy(); copy.CaptureScheduleSections = capture; return copy;
    }
    /// <summary>Carries the host's preparation requests onto a context rebuilt with another layout or frame.</summary>
    internal VisualRenderContext WithRequestsOf(VisualRenderContext source) =>
        WithNativeValueSource(source.CaptureNativeValueSource).WithEditableProgress(source.EditableProgress).WithScheduleRows(source.CaptureScheduleRows)
            .WithScheduleSections(source.CaptureScheduleSections).WithPixelsOnly(source.PixelsOnly).WithStaticDrawing(source.StaticDrawing);
    /// <summary>Whether the scene is only painted to pixels and then dropped, so readouts and identities nobody can read are left out.</summary>
    internal bool PixelsOnly { get; private set; }
    internal VisualRenderContext WithPixelsOnly(bool pixelsOnly) {
        if (pixelsOnly == PixelsOnly) return this;
        var copy = Copy(); copy.PixelsOnly = pixelsOnly; return copy;
    }
    /// <summary>
    /// Whether the scene is only exported as a script-free drawing and then dropped. A long series then draws its shape and its
    /// authored marks, without a description of every plain point.
    /// </summary>
    internal bool StaticDrawing { get; private set; }
    internal VisualRenderContext WithStaticDrawing(bool staticDrawing) {
        if (staticDrawing == StaticDrawing) return this;
        var copy = Copy(); copy.StaticDrawing = staticDrawing; return copy;
    }
    internal VisualSceneTextCapture? NativeTextCapture { get; private set; }
    internal VisualRenderContext WithNativeTextCapture(VisualSceneTextCapture? capture) {
        if (ReferenceEquals(capture, NativeTextCapture)) return this;
        var copy = Copy(); copy.NativeTextCapture = capture; return copy;
    }
    internal VisualRenderContext WithHeight(double height) => Copy(new VisualLayoutOptions(new VisualSize(Layout.Size.Width, height), Layout.PaddingEdges));
    private VisualRenderContext Copy(VisualLayoutOptions? layout = null) => new(layout ?? Layout, Theme, ThemeMode, Frame, _font) {
        NativeTextCapture = NativeTextCapture, CaptureNativeValueSource = CaptureNativeValueSource, EditableProgress = EditableProgress,
        CaptureScheduleRows = CaptureScheduleRows, CaptureScheduleSections = CaptureScheduleSections, FollowsViewer = FollowsViewer, PixelsOnly = PixelsOnly,
        StaticDrawing = StaticDrawing
    };
    /// <summary>Gets the resolved layout.</summary>
    public VisualLayoutOptions Layout { get; }
    /// <summary>Gets the paired theme.</summary>
    public VisualTheme Theme { get; }
    /// <summary>Gets the selected palette mode. Static rendering resolves <see cref="ThemeMode.Auto"/> to <see cref="ThemeMode.Light"/>.</summary>
    public ThemeMode ThemeMode { get; }
    /// <summary>Whether <see cref="ThemeMode.Auto"/> was requested, so HTML output may follow the viewer where static output is light.</summary>
    internal bool FollowsViewer { get; private set; }
    /// <summary>Gets the common frame.</summary>
    public VisualFrame Frame { get; }
    /// <summary>Gets an independent copy of the font request.</summary>
    public FontSpec Font => _font.Clone();
    internal FontSpec FontWithWeight(int weight) { var font = Font; font.Weight = weight; return font; }
}
