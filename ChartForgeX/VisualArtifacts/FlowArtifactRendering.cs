using System;
using System.Globalization;
using ChartForgeX.Topology;
using ChartForgeX.Rendering;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX.VisualArtifacts;

/// <summary>
/// Provides static preview rendering helpers for flow artifacts.
/// </summary>
public static class FlowArtifactRendering {
    /// <summary>
    /// Converts a flow artifact into a topology chart for deterministic static previews.
    /// </summary>
    /// <param name="flow">The flow artifact.</param>
    /// <returns>A topology chart preview model.</returns>
    public static TopologyChart ToTopologyChart(this FlowArtifact flow) {
        if (flow == null) throw new ArgumentNullException(nameof(flow));
        var chart = new TopologyChart()
            .Id(flow.Id)
            .Title(flow.Title)
            .Subtitle(flow.Subtitle)
            .Viewport(new TopologyViewport(flow.Width, flow.Height, flow.Padding))
            .LayoutMode(flow.LayoutMode == FlowArtifactLayoutMode.Layered && flow.Lanes.Count > 0
                ? TopologyLayoutMode.Swimlane : ToTopologyLayout(flow.LayoutMode)).LayoutDirection(ToVisualLinkDirection(flow.Direction));

        for (var i = 0; i < flow.Lanes.Count; i++) {
            var lane = flow.Lanes[i];
            chart.Group(lane.Id, lane.Label, 0, 0, 280, 180, node => node.Status(ToTopologyStatus(lane.Tone)).Color(lane.Color));
        }

        for (var i = 0; i < flow.Steps.Count; i++) {
            var step = flow.Steps[i];
            chart.Node(step.Id, step.Label, node => node.Kind(ToTopologyKind(step.Kind)).Status(ToTopologyStatus(step.Tone)).GroupId(step.LaneId).Subtitle(step.Subtitle).Width(step.Width).Height(step.Height).Symbol(step.Symbol).IconId(step.Icon).Color(step.Color));
            chart.Nodes[i].FitLabelToContent = step.FitLabelToContent;
            // Flow declaration order is the progression contract. Infrastructure node-kind ranks
            // would put starts, decisions and ends in one layer and then reorder them by id.
            chart.Nodes[i].Metadata["layer"] = i.ToString(CultureInfo.InvariantCulture);
            chart.UpdateNode(step.Id, n => n.DisplayMode(ToDisplay(step.Kind)).Badge((string?)null));
            if (!string.IsNullOrWhiteSpace(step.Badge)) chart.UpdateNode(step.Id, n => n.Badge(step.Badge));
        }

        for (var i = 0; i < flow.Connectors.Count; i++) {
            var connector = flow.Connectors[i];
            chart.Edge(connector.Id, connector.SourceId, connector.TargetId, connector.Label, node => node.Kind(ToTopologyKind(connector.Kind)).Status(ToTopologyStatus(connector.Tone)).Direction(ToVisualLinkDirection(connector.Direction)).Routing(TopologyEdgeRouting.Orthogonal).Color(connector.Color));
        }

        return chart;
    }

    /// <summary>
    /// Wraps a flow artifact in a product-neutral visual artifact envelope.
    /// </summary>
    /// <param name="flow">The flow artifact.</param>
    /// <param name="sourceLanguage">The source language that produced the flow.</param>
    /// <returns>A visual artifact envelope.</returns>
    public static VisualArtifact ToVisualArtifact(this FlowArtifact flow, VisualArtifactSourceLanguage sourceLanguage = VisualArtifactSourceLanguage.Native) {
        if (flow == null) throw new ArgumentNullException(nameof(flow));
        var artifact = new VisualArtifact(flow.Id, VisualArtifactKind.Flow, flow);
        artifact.SourceLanguage = sourceLanguage;
        artifact.Title = flow.Title;
        artifact.Subtitle = flow.Subtitle;
        artifact.NaturalSize = new VisualSize(flow.Width, flow.Height);
        artifact.ExportFormats = flow.ExportFormats;
        if (flow.PreparedPresentation is {} captured) {
            // Match the existing topology wrapper policy: carried model facts are the baseline,
            // while later wrapper edits remain independently authoritative at portable export.
            captured.ApplyAccessibility(artifact.Accessibility);
            captured.ApplyAccessibility(artifact.ModelAccessibilitySnapshot);
            artifact.HasModelAccessibilitySnapshot = true;
        }
        artifact.Metadata["render.model"] = nameof(FlowArtifact);
        artifact.Metadata["render.previewModel"] = nameof(TopologyChart);
        artifact.Metadata["flow.lanes"] = flow.Lanes.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["flow.steps"] = flow.Steps.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["flow.connectors"] = flow.Connectors.Count.ToString(CultureInfo.InvariantCulture);
        return artifact;
    }

    /// <summary>
    /// Renders a flow artifact static preview to SVG.
    /// </summary>
    /// <param name="flow">The flow artifact.</param>
    /// <returns>SVG markup.</returns>
    public static string ToSvg(this FlowArtifact flow) => flow.Prepare(VisualExportRequest.ForFlow(flow).Context).ToSvg();

    /// <summary>
    /// Renders a flow artifact static preview to a standalone HTML page.
    /// </summary>
    /// <param name="flow">The flow artifact.</param>
    /// <returns>HTML markup.</returns>
    public static string ToHtml(this FlowArtifact flow) => flow.Prepare(VisualExportRequest.ForFlow(flow).Context).ToArtifact(flow.Id, VisualArtifactKind.Flow).ToHtml();

    /// <summary>
    /// Renders a flow artifact static preview to PNG.
    /// </summary>
    /// <param name="flow">The flow artifact.</param>
    /// <returns>PNG bytes.</returns>
    public static byte[] ToPng(this FlowArtifact flow) {
        var request = VisualExportRequest.ForFlow(flow);
        return flow.Prepare(request.Context).ToPng(request.RasterOptions);
    }

    private static TopologyLayoutMode ToTopologyLayout(FlowArtifactLayoutMode mode) {
        switch (mode) {
            case FlowArtifactLayoutMode.Dense:
                return TopologyLayoutMode.DenseGrouped;
            case FlowArtifactLayoutMode.Force:
                return TopologyLayoutMode.ForceDirected;
            default:
                return TopologyLayoutMode.Layered;
        }
    }

    private static TopologyLayoutDirection ToVisualLinkDirection(FlowArtifactDirection direction) {
        switch (direction) {
            case FlowArtifactDirection.TopToBottom:
                return TopologyLayoutDirection.TopToBottom;
            case FlowArtifactDirection.RightToLeft:
                return TopologyLayoutDirection.RightToLeft;
            case FlowArtifactDirection.BottomToTop:
                return TopologyLayoutDirection.BottomToTop;
            default:
                return TopologyLayoutDirection.LeftToRight;
        }
    }

    private static VisualLinkDirection ToVisualLinkDirection(VisualLinkDirection direction) {
        switch (direction) {
            case VisualLinkDirection.None:
                return VisualLinkDirection.None;
            case VisualLinkDirection.Backward:
                return VisualLinkDirection.Backward;
            case VisualLinkDirection.Bidirectional:
                return VisualLinkDirection.Bidirectional;
            default:
                return VisualLinkDirection.Forward;
        }
    }

    private static TopologyHealthStatus ToTopologyStatus(Tone status) {
        if (status == Tone.Success) return TopologyHealthStatus.Healthy;
        if (status == Tone.Warning) return TopologyHealthStatus.Warning;
        if (status == Tone.Danger) return TopologyHealthStatus.Critical;
        if (status == Tone.Neutral || status == Tone.Muted) return TopologyHealthStatus.Disabled;
        return TopologyHealthStatus.Unknown;
    }

    private static TopologyNodeKind ToTopologyKind(FlowArtifactStepKind kind) {
        switch (kind) {
            case FlowArtifactStepKind.Process:
            case FlowArtifactStepKind.Manual:
                return TopologyNodeKind.Process;
            case FlowArtifactStepKind.Data:
                return TopologyNodeKind.Database;
            case FlowArtifactStepKind.External:
                return TopologyNodeKind.Application;
            case FlowArtifactStepKind.Input:
            case FlowArtifactStepKind.Output:
                return TopologyNodeKind.Queue;
            case FlowArtifactStepKind.Decision:
            case FlowArtifactStepKind.Start:
            case FlowArtifactStepKind.End:
            case FlowArtifactStepKind.Delay:
            case FlowArtifactStepKind.Event:
            case FlowArtifactStepKind.Document:
            default:
                return TopologyNodeKind.Generic;
        }
    }

    private static TopologyEdgeKind ToTopologyKind(FlowArtifactConnectorKind kind) {
        switch (kind) {
            case FlowArtifactConnectorKind.Dependency:
                return TopologyEdgeKind.Dependency;
            case FlowArtifactConnectorKind.Data:
                return TopologyEdgeKind.DataFlow;
            case FlowArtifactConnectorKind.Rejection:
            case FlowArtifactConnectorKind.Retry:
            case FlowArtifactConnectorKind.Error:
            case FlowArtifactConnectorKind.Async:
            default:
                return TopologyEdgeKind.Link;
        }
    }

    private static TopologyNodeDisplayMode ToDisplay(FlowArtifactStepKind kind) {
        switch (kind) {
            case FlowArtifactStepKind.Start:
            case FlowArtifactStepKind.End:
            case FlowArtifactStepKind.Decision:
                return TopologyNodeDisplayMode.Pill;
            default:
                return TopologyNodeDisplayMode.Card;
        }
    }
}
