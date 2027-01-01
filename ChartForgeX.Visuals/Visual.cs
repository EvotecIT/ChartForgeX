using System;
using System.Collections.Generic;
using ChartForgeX.Composition;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX;

/// <summary>Creates fact blocks, grids and canvases. Each method takes the title and a callback that fills the model in.</summary>
public static class Visual {
    /// <summary>Creates a card for one key figure.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static MetricCard Metric(string title, Action<MetricCard>? configure = null) => Configure(new MetricCard { Title = Required(title) }, configure);

    /// <summary>Creates a card with layered radial progress.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static RadialMetricCard RadialMetric(string title, Action<RadialMetricCard>? configure = null) => Configure(new RadialMetricCard { Title = Required(title) }, configure);

    /// <summary>Creates a metric split into segments.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static SegmentedMetricBlock SegmentedMetric(string title, Action<SegmentedMetricBlock>? configure = null) => Configure(new SegmentedMetricBlock { Title = Required(title) }, configure);

    /// <summary>Creates a table.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static ChartTable Table(string title, Action<ChartTable>? configure = null) => Configure(new ChartTable { Title = Required(title) }, configure);

    /// <summary>Creates a list of facts, states or checks.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static ChartList List(string title, Action<ChartList>? configure = null) => Configure(new ChartList { Title = Required(title) }, configure);

    /// <summary>Creates a grid of charts and blocks in one frame.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static VisualGrid Grid(string title, Action<VisualGrid>? configure = null) => Configure(new VisualGrid { Title = Required(title) }, configure);

    /// <summary>Creates a small heatmap with its findings.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static HeatmapInsightCard HeatmapInsight(string title, Action<HeatmapInsightCard>? configure = null) => Configure(new HeatmapInsightCard { Title = Required(title) }, configure);

    /// <summary>Creates a timeline of events and checklist items.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static ActivityTimelineBlock ActivityTimeline(string title, Action<ActivityTimelineBlock>? configure = null) => Configure(new ActivityTimelineBlock { Title = Required(title) }, configure);

    /// <summary>Creates a schedule with lanes.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static ScheduleTimelineBlock ScheduleTimeline(string title, Action<ScheduleTimelineBlock>? configure = null) => Configure(new ScheduleTimelineBlock { Title = Required(title) }, configure);

    /// <summary>Creates a list of people and their workload.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static WorkloadListBlock Workload(string title, Action<WorkloadListBlock>? configure = null) => Configure(new WorkloadListBlock { Title = Required(title) }, configure);

    /// <summary>Creates a strip of dates.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static DateStripBlock DateStrip(string title, Action<DateStripBlock>? configure = null) => Configure(new DateStripBlock { Title = Required(title) }, configure);

    /// <summary>Creates a strip of people or entities.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static EntityStripBlock EntityStrip(string title, Action<EntityStripBlock>? configure = null) => Configure(new EntityStripBlock { Title = Required(title) }, configure);

    /// <summary>Creates a section heading.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static SectionHeaderBlock SectionHeader(string title, Action<SectionHeaderBlock>? configure = null) => Configure(new SectionHeaderBlock { Title = Required(title) }, configure);

    /// <summary>Creates a 1200 by 630 canvas for link previews.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static VisualCanvas SocialPreview(string title, Action<VisualCanvas>? configure = null) => Configure(new VisualCanvas(1200, 630) { Title = Required(title) }, configure);

    /// <summary>Creates a 1920 by 1080 canvas for a desktop background.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static VisualCanvas DesktopWallpaper(string title, Action<VisualCanvas>? configure = null) => Configure(new VisualCanvas(1920, 1080) { Title = Required(title) }, configure);

    /// <summary>Creates a week calendar.</summary>
    /// <param name="title">The title.</param>
    /// <param name="firstDay">The first of the seven days.</param>
    /// <param name="configure">Adds the events and sets the options.</param>
    /// <returns>The new calendar.</returns>
    public static WeekCalendarBlock WeekCalendar(string title, DateTime firstDay, Action<WeekCalendarBlock>? configure = null) =>
        Configure(new WeekCalendarBlock(firstDay) { Title = Required(title) }, configure);

    /// <summary>Creates a canvas of any size.</summary>
    /// <param name="title">The title used by exports and assistive technology.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="configure">Adds the layers and sets the options.</param>
    /// <returns>The new canvas.</returns>
    public static VisualCanvas Canvas(string title, int width, int height, Action<VisualCanvas>? configure = null) =>
        Configure(new VisualCanvas(width, height) { Title = Required(title) }, configure);

    /// <summary>Creates a strip of metric cards in the compact section layout.</summary>
    /// <param name="title">The title.</param>
    /// <param name="cards">At least one card.</param>
    /// <param name="configure">Changes the columns, panel size, gap or theme.</param>
    /// <returns>The new grid.</returns>
    public static VisualGrid MetricStrip(string title, IEnumerable<MetricCard> cards, Action<VisualGrid>? configure = null) {
        if (cards == null) throw new ArgumentNullException(nameof(cards));
        var grid = new VisualGrid { Title = Required(title), Columns = 4, Gap = 16, Padding = 24, PanelSize = new Primitives.ChartSize(320, 176) };
        foreach (var card in cards) grid.Add(card ?? throw new ArgumentException("Metric strips cannot contain null cards.", nameof(cards)));
        if (grid.Items.Count == 0) throw new ArgumentException("Metric strips require at least one metric card.", nameof(cards));
        return Configure(grid, configure);
    }

    private static string Required(string title) => title ?? throw new ArgumentNullException(nameof(title));

    private static T Configure<T>(T model, Action<T>? configure) {
        configure?.Invoke(model);
        return model;
    }
}
