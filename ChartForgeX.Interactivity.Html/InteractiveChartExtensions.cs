using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ChartForgeX.Core;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Provides convenience methods for rendering charts with opt-in HTML interactivity.
/// </summary>
public static class InteractiveChartExtensions {
    /// <summary>
    /// Renders a chart to a self-contained interactive HTML document.
    /// </summary>
    /// <param name="chart">The chart to render.</param>
    /// <returns>A complete interactive HTML document.</returns>
    public static string ToInteractiveHtml(this Chart chart) => new HtmlInteractiveChartRenderer().RenderPage(chart);

    /// <summary>
    /// Renders a chart to a self-contained interactive HTML document.
    /// </summary>
    /// <param name="chart">The chart to render.</param>
    /// <param name="configure">An optional configuration callback for the HTML interaction adapter.</param>
    /// <returns>A complete interactive HTML document.</returns>
    public static string ToInteractiveHtml(this Chart chart, Action<HtmlChartInteractionOptions>? configure) => new HtmlInteractiveChartRenderer().RenderPage(chart, configure);

    /// <summary>
    /// Renders a chart to a self-contained interactive HTML fragment that can be embedded in a host page.
    /// </summary>
    /// <param name="chart">The chart to render.</param>
    /// <returns>An embeddable interactive HTML fragment.</returns>
    public static string ToInteractiveHtmlFragment(this Chart chart) => new HtmlInteractiveChartRenderer().RenderFragment(chart);

    /// <summary>
    /// Renders a chart to a self-contained interactive HTML fragment that can be embedded in a host page.
    /// </summary>
    /// <param name="chart">The chart to render.</param>
    /// <param name="configure">An optional configuration callback for the HTML interaction adapter.</param>
    /// <returns>An embeddable interactive HTML fragment.</returns>
    public static string ToInteractiveHtmlFragment(this Chart chart, Action<HtmlChartInteractionOptions>? configure) => new HtmlInteractiveChartRenderer().RenderFragment(chart, configure);

    /// <summary>
    /// Renders a chart to an interactive HTML fragment without stylesheet or script assets.
    /// </summary>
    /// <param name="chart">The chart to render.</param>
    /// <returns>An embeddable interactive HTML fragment that expects the host document to register interactive chart assets.</returns>
    public static string ToInteractiveHtmlFragmentWithoutAssets(this Chart chart) => new HtmlInteractiveChartRenderer().RenderFragmentWithoutAssets(chart);

    /// <summary>
    /// Renders a chart to an interactive HTML fragment without stylesheet or script assets.
    /// </summary>
    /// <param name="chart">The chart to render.</param>
    /// <param name="configure">An optional configuration callback for the HTML interaction adapter.</param>
    /// <returns>An embeddable interactive HTML fragment that expects the host document to register interactive chart assets.</returns>
    public static string ToInteractiveHtmlFragmentWithoutAssets(this Chart chart, Action<HtmlChartInteractionOptions>? configure) => new HtmlInteractiveChartRenderer().RenderFragmentWithoutAssets(chart, configure);

    /// <summary>
    /// Saves a chart as a self-contained interactive HTML document.
    /// </summary>
    /// <param name="chart">The chart to render.</param>
    /// <param name="path">The output file path.</param>
    public static void SaveInteractiveHtml(this Chart chart, string path) => OutputFiles.WriteText(path, chart.ToInteractiveHtml());

    /// <summary>
    /// Saves a chart as a self-contained interactive HTML document.
    /// </summary>
    /// <param name="chart">The chart to render.</param>
    /// <param name="path">The output file path.</param>
    /// <param name="configure">An optional configuration callback for the HTML interaction adapter.</param>
    public static void SaveInteractiveHtml(this Chart chart, string path, Action<HtmlChartInteractionOptions>? configure) => OutputFiles.WriteText(path, chart.ToInteractiveHtml(configure));

    /// <summary>
    /// Renders several charts to one self-contained interactive dashboard HTML document.
    /// </summary>
    /// <param name="charts">The charts to render.</param>
    /// <returns>A complete interactive dashboard document.</returns>
    public static string ToInteractiveHtmlDashboard(this IEnumerable<Chart> charts) => new HtmlInteractiveDashboardRenderer().RenderPage(charts);

    /// <summary>
    /// Renders several charts to one self-contained interactive dashboard HTML document.
    /// </summary>
    /// <param name="charts">The charts to render.</param>
    /// <param name="configure">An optional configuration callback for the HTML dashboard adapter.</param>
    /// <returns>A complete interactive dashboard document.</returns>
    public static string ToInteractiveHtmlDashboard(this IEnumerable<Chart> charts, Action<HtmlInteractiveDashboardOptions>? configure) => new HtmlInteractiveDashboardRenderer().RenderPage(charts, configure);

    /// <summary>
    /// Saves several charts as one self-contained interactive dashboard HTML document.
    /// </summary>
    /// <param name="charts">The charts to render.</param>
    /// <param name="path">The output file path.</param>
    public static void SaveInteractiveHtmlDashboard(this IEnumerable<Chart> charts, string path) => OutputFiles.WriteText(path, charts.ToInteractiveHtmlDashboard());

    /// <summary>
    /// Saves several charts as one self-contained interactive dashboard HTML document.
    /// </summary>
    /// <param name="charts">The charts to render.</param>
    /// <param name="path">The output file path.</param>
    /// <param name="configure">An optional configuration callback for the HTML dashboard adapter.</param>
    public static void SaveInteractiveHtmlDashboard(this IEnumerable<Chart> charts, string path, Action<HtmlInteractiveDashboardOptions>? configure) => OutputFiles.WriteText(path, charts.ToInteractiveHtmlDashboard(configure));
}
