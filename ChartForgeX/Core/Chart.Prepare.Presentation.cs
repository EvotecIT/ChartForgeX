using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>Detaches preparation-time callback results before geometry or retained-source capture reads them.</summary>
    private Chart PresentationView(VisualRenderContext context, bool captionNamesTimeZone = false) {
        var view = (Chart)MemberwiseClone();
        view.Options = PresentationOptions(context, captionNamesTimeZone);
        view._annotationsView = PresentationAnnotations();
        // Theme defaults per series kind and the palette slots of pie categories resolve here, once, so every renderer reads ordinary series settings.
        var theme = context.Theme;
        if (Series.Any(series => series.HasPresentationCallbacks || theme.SeriesStyles.Count > 0 || theme.HasSeriesDefaults(series.Kind)
            || ChartSeriesKindTraits.IsPieLikeKind(series.Kind)))
            view._preparationSeries = Array.AsReadOnly(Series.Select((series, index) => series.PrepareItemStyles().WithThemeDefaults(theme, view.Options, index)).ToArray());
        return view;
    }

    // Gantt tasks and timeline items keep wall-clock dates, so references and labels on the same chart do too.
    private bool IsClassicSchedule => Series.Any(series => series.Kind is ChartSeriesKind.Gantt or ChartSeriesKind.Timeline);

    private IReadOnlyList<ChartAnnotation>? PresentationAnnotations() =>
        IsClassicSchedule && _annotations.Any(annotation => annotation.ScheduleValue.HasValue)
            ? Array.AsReadOnly(_annotations.Select(annotation => annotation.OnSchedule()).ToArray()) : _annotationsView;

    private ChartOptions PresentationOptions(VisualRenderContext context, bool captionNamesTimeZone) {
        var options = Options.PresentationView(context, captionNamesTimeZone);
        var labels = options.XAxis.Labels;
        if (IsClassicSchedule) for (var index = 0; index < labels.Count; index++) labels[index] = labels[index].OnSchedule();
        return options;
    }

    internal Chart CaptureCallbackPresentation(VisualRenderContext context) {
        if (!Series.Any(series => series.HasPresentationCallbacks)) return this;
        var view = PresentationView(context);
        view.HierarchyPreparation = ChartHierarchyPreparation.Resolve(view, view.NativeHierarchyVisibility?.HierarchyView, false, view.NativeHierarchyVisibility);
        foreach (var series in view.Series) series.ResolveFormatting(view);
        return view;
    }
}
