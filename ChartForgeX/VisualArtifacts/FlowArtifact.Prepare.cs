using System;
using ChartForgeX.Rendering;
using ChartForgeX.Topology;

namespace ChartForgeX.VisualArtifacts;

public sealed partial class FlowArtifact : IVisualRenderable {
    /// <summary>Prepares a flow through the shared topology compiler while retaining native flow semantics.</summary>
    /// <param name="context">Common size, frame, theme and typography.</param>
    /// <returns>A detached static scene and resolved native flow geometry.</returns>
    public PreparedVisual Prepare(VisualRenderContext context) => Prepare(context, null);

    /// <summary>Prepares the flow with its theme colours written as the given properties; authored colours stay literal.</summary>
    internal PreparedVisual Prepare(VisualRenderContext context, ChartForgeX.Themes.SvgColorVariables? colorVariables) {
        if (context == null) throw new ArgumentNullException(nameof(context));
        ValidateNative();
        var topology = this.ToTopologyChart();
        PreparedPresentation?.ApplyAccessibility(topology.Accessibility);
        for (var i = 0; i < Steps.Count; i++) {
            var step = Steps[i]; var node = topology.Nodes[i];
            node.DisplayMode = TopologyNodeDisplayMode.Card;
            node.PreserveDisplayModeSize = true;
            node.ShowStatusBadge = step.Tone != Tone.None;
            node.Shape = step.Kind switch {
                FlowArtifactStepKind.Decision => TopologyNodeShape.Diamond,
                FlowArtifactStepKind.Start or FlowArtifactStepKind.End => TopologyNodeShape.Stadium,
                FlowArtifactStepKind.Data => TopologyNodeShape.Cylinder,
                FlowArtifactStepKind.Input => TopologyNodeShape.Parallelogram,
                FlowArtifactStepKind.Output => TopologyNodeShape.ParallelogramAlt,
                _ => TopologyNodeShape.Rounded
            };
        }
        return new VisualTopologyCompiler(topology, context, new TopologyRenderOptions { IncludeLegend = false, WrapNodeLabels = true, FitContentToViewport = true,
            SvgColorVariables = colorVariables, AuthoredColorsStayLiteral = colorVariables != null }).Compile(this);
    }
}
