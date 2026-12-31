using ChartForgeX.Themes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;

namespace ChartForgeX.Topology;

/// <summary>
/// Provides convenience rendering and export methods for topology charts.
/// </summary>
public static partial class TopologyChartExtensions {

    private static TopologyChart AddNodeCore(TopologyChart chart, string id, string label, double x, double y, TopologyNodeKind kind, TopologyHealthStatus status, string? groupId, string? subtitle, string? href, string? tooltip, double width, double height, string? symbol, string? cssClass, ChartColor? color, string? iconId, ChartColor? backgroundColor, bool hasPositionOverride) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        var nodeId = RequiredText(id, nameof(id), "Topology node ids");
        var nodeLabel = RequiredText(label, nameof(label), "Topology node labels");
        ValidateFinite(x, nameof(x), "Topology node x-coordinates");
        ValidateFinite(y, nameof(y), "Topology node y-coordinates");
        ValidatePositive(width, nameof(width), "Topology node widths");
        ValidatePositive(height, nameof(height), "Topology node heights");
        ValidateEnum(typeof(TopologyNodeKind), kind, nameof(kind), "Topology node kinds");
        ValidateEnum(typeof(TopologyHealthStatus), status, nameof(status), "Topology health statuses");
        var nodeGroupId = string.IsNullOrWhiteSpace(groupId) ? null : groupId!.Trim();
        chart.Nodes.Add(new TopologyNode { Id = nodeId, Label = nodeLabel, X = x, Y = y, Kind = kind, Symbol = symbol, IconId = OptionalText(iconId), Status = status, GroupId = nodeGroupId, Subtitle = subtitle, Href = href, Tooltip = tooltip, Width = width, Height = height, CssClass = cssClass, Color = color, BackgroundColor = backgroundColor, HasPositionOverride = hasPositionOverride });
        return chart;
    }

    /// <summary>
    /// Sets explicit route bend points on an edge.
    /// </summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="edgeId">The edge id.</param>
    /// <param name="waypoints">The route bend points.</param>
    /// <returns>The current topology chart.</returns>
    public static TopologyChart EdgeWaypoints(this TopologyChart chart, string edgeId, params ChartPoint[] waypoints) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        edgeId = RequiredText(edgeId, nameof(edgeId), "Topology edge ids");
        foreach (var edge in chart.Edges) {
            if (!string.Equals(edge.Id, edgeId, StringComparison.Ordinal)) continue;
            edge.Waypoints.Clear();
            if (waypoints != null) edge.Waypoints.AddRange(waypoints);
            return chart;
        }

        throw new ArgumentException("Topology edge '" + edgeId + "' was not found.", nameof(edgeId));
    }

    /// <summary>
    /// Assigns centered orthogonal route lanes to a related set of edges.
    /// </summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="centerLane">The center lane offset in pixels.</param>
    /// <param name="spacing">The spacing between adjacent lanes in pixels.</param>
    /// <param name="edgeIds">The related edge ids in visual lane order.</param>
    /// <returns>The current topology chart.</returns>
    public static TopologyChart EdgeRouteBundle(this TopologyChart chart, double centerLane, double spacing, params string[] edgeIds) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        ValidateFinite(centerLane, nameof(centerLane), "Topology edge route bundle center lanes");
        ValidateFinite(spacing, nameof(spacing), "Topology edge route bundle spacing");
        if (spacing <= 0) throw new ArgumentOutOfRangeException(nameof(spacing), "Topology edge route bundle spacing must be greater than zero.");
        if (edgeIds == null || edgeIds.Length == 0) throw new ArgumentException("Topology edge route bundles require at least one edge id.", nameof(edgeIds));
        for (var i = 0; i < edgeIds.Length; i++) {
            var lane = centerLane + (i - (edgeIds.Length - 1) / 2.0) * spacing;
            chart.UpdateEdge(edgeIds[i], edge => edge.RouteLane = lane);
        }

        return chart;
    }

    /// <summary>
    /// Assigns centered orthogonal route lanes to reciprocal edge pairs that do not already have explicit lanes.
    /// </summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="spacing">The spacing between adjacent lanes in pixels.</param>
    /// <returns>The current topology chart.</returns>
    public static TopologyChart ReciprocalEdgeRouteBundles(this TopologyChart chart, double spacing = 18) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        ValidateFinite(spacing, nameof(spacing), "Topology reciprocal edge route bundle spacing");
        if (spacing <= 0) throw new ArgumentOutOfRangeException(nameof(spacing), "Topology reciprocal edge route bundle spacing must be greater than zero.");
        var groups = chart.Edges
            .GroupBy(edge => EdgePairKey(edge.SourceNodeId, edge.TargetNodeId), StringComparer.Ordinal)
            .Where(group => group.Count() > 1);
        foreach (var group in groups) {
            var edges = group
                .Where(edge => !edge.HasRouteLaneOverride && Math.Abs(edge.RouteLane) < 0.000001)
                .OrderBy(edge => edge.SourceNodeId, StringComparer.Ordinal)
                .ThenBy(edge => edge.TargetNodeId, StringComparer.Ordinal)
                .ThenBy(edge => edge.Id, StringComparer.Ordinal)
                .ToList();
            if (edges.Count < 2) continue;
            for (var i = 0; i < edges.Count; i++) {
                edges[i].RouteLane = (i - (edges.Count - 1) / 2.0) * spacing;
            }
        }

        return chart;
    }

    /// <summary>
    /// Configures the current topology theme.
    /// </summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="configure">The theme customization callback.</param>
    /// <returns>The current topology chart.</returns>
    public static TopologyChart Theme(this TopologyChart chart, Action<VisualThemeBuilder> configure) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        if (configure == null) throw new ArgumentNullException(nameof(configure));
        chart.Theme = chart.Theme.Configure(configure);
        return chart;
    }

    /// <summary>Configures the node with the given id.</summary>
    /// <param name="chart">The chart.</param>
    /// <param name="nodeId">The node id.</param>
    /// <param name="configure">Configures the node in place.</param>
    /// <returns>The same chart.</returns>
    /// <exception cref="ArgumentException">No node has the id.</exception>
    public static TopologyChart UpdateNode(this TopologyChart chart, string nodeId, Action<TopologyNode> configure) {
        if (configure == null) throw new ArgumentNullException(nameof(configure));
        configure(RequiredNode(chart, nodeId));
        return chart;
    }

    /// <summary>Configures every node of the given kind.</summary>
    /// <param name="chart">The chart.</param>
    /// <param name="kind">The node kind to match.</param>
    /// <param name="configure">Configures each matching node in place.</param>
    /// <returns>The same chart.</returns>
    public static TopologyChart UpdateNodes(this TopologyChart chart, TopologyNodeKind kind, Action<TopologyNode> configure) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        ValidateEnum(typeof(TopologyNodeKind), kind, nameof(kind), "Topology node kinds");
        if (configure == null) throw new ArgumentNullException(nameof(configure));
        foreach (var node in chart.Nodes) {
            if (node.Kind == kind) configure(node);
        }

        return chart;
    }

    /// <summary>Configures the edge with the given id.</summary>
    /// <param name="chart">The chart.</param>
    /// <param name="edgeId">The edge id.</param>
    /// <param name="configure">Configures the edge in place.</param>
    /// <returns>The same chart.</returns>
    /// <exception cref="ArgumentException">No edge has the id.</exception>
    public static TopologyChart UpdateEdge(this TopologyChart chart, string edgeId, Action<TopologyEdge> configure) {
        if (configure == null) throw new ArgumentNullException(nameof(configure));
        configure(RequiredEdge(chart, edgeId));
        return chart;
    }

    /// <summary>Configures every edge of the given kind.</summary>
    /// <param name="chart">The chart.</param>
    /// <param name="kind">The edge kind to match.</param>
    /// <param name="configure">Configures each matching edge in place.</param>
    /// <returns>The same chart.</returns>
    public static TopologyChart UpdateEdges(this TopologyChart chart, TopologyEdgeKind kind, Action<TopologyEdge> configure) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        ValidateEnum(typeof(TopologyEdgeKind), kind, nameof(kind), "Topology edge kinds");
        if (configure == null) throw new ArgumentNullException(nameof(configure));
        foreach (var edge in chart.Edges) {
            if (edge.Kind == kind) configure(edge);
        }

        return chart;
    }

    /// <summary>Configures the group with the given id.</summary>
    /// <param name="chart">The chart.</param>
    /// <param name="groupId">The group id.</param>
    /// <param name="configure">Configures the group in place.</param>
    /// <returns>The same chart.</returns>
    /// <exception cref="ArgumentException">No group has the id.</exception>
    public static TopologyChart UpdateGroup(this TopologyChart chart, string groupId, Action<TopologyGroup> configure) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        groupId = RequiredText(groupId, nameof(groupId), "Topology group ids");
        if (configure == null) throw new ArgumentNullException(nameof(configure));
        var group = chart.Groups.FirstOrDefault(candidate => string.Equals(candidate.Id, groupId, StringComparison.Ordinal))
            ?? throw new ArgumentException("Topology group '" + groupId + "' was not found.", nameof(groupId));
        configure(group);
        return chart;
    }

    private static void ValidateCoordinate(double longitude, double latitude) {
        if (double.IsNaN(longitude) || double.IsInfinity(longitude)) throw new ArgumentOutOfRangeException(nameof(longitude), longitude, "Longitude must be a finite number.");
        if (double.IsNaN(latitude) || double.IsInfinity(latitude)) throw new ArgumentOutOfRangeException(nameof(latitude), latitude, "Latitude must be a finite number.");
        if (longitude < -180 || longitude > 180) throw new ArgumentOutOfRangeException(nameof(longitude), longitude, "Longitude must be between -180 and 180 degrees.");
        if (latitude < -90 || latitude > 90) throw new ArgumentOutOfRangeException(nameof(latitude), latitude, "Latitude must be between -90 and 90 degrees.");
    }

    private static string EdgePairKey(string sourceNodeId, string targetNodeId) =>
        string.Compare(sourceNodeId, targetNodeId, StringComparison.Ordinal) <= 0
            ? sourceNodeId + "\u001F" + targetNodeId
            : targetNodeId + "\u001F" + sourceNodeId;

    private static string RequiredText(string? value, string parameterName, string displayName) {
        if (value == null) throw new ArgumentNullException(parameterName);
        var trimmed = value.Trim();
        if (trimmed.Length == 0) throw new ArgumentException(displayName + " must not be empty.", parameterName);
        return trimmed;
    }

    private static string? OptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value!.Trim();
    private static void ValidateFinite(double value, string parameterName, string displayName) {
        if (double.IsNaN(value) || double.IsInfinity(value)) throw new ArgumentOutOfRangeException(parameterName, value, displayName + " must be finite numbers.");
    }

    private static void ValidatePositive(double value, string parameterName, string displayName) {
        ValidateFinite(value, parameterName, displayName);
        if (value <= 0) throw new ArgumentOutOfRangeException(parameterName, value, displayName + " must be greater than zero.");
    }

    private static void ValidateNonNegative(double value, string parameterName, string displayName) {
        ValidateFinite(value, parameterName, displayName);
        if (value < 0) throw new ArgumentOutOfRangeException(parameterName, value, displayName + " must be zero or greater.");
    }

    private static bool HasCoordinateOverride(double value) => Math.Abs(value) >= 0.0001;

    private static void ValidateEnum(Type enumType, object value, string parameterName, string displayName) {
        if (!Enum.IsDefined(enumType, value)) throw new ArgumentOutOfRangeException(parameterName, value, "Unknown " + displayName.ToLowerInvariant() + ".");
    }
}
