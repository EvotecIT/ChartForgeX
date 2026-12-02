using System;
using System.Collections.Generic;

namespace ChartForgeX.Topology;

public sealed partial class TopologyChartValidator {
    internal TopologyValidationResult ValidateSurfacePaintInputs(TopologyChart chart) {
        var result=new TopologyValidationResult();ValidateSurfacePaints(chart,result);return result;
    }
    private static void ValidateSurfacePaints(TopologyChart chart,TopologyValidationResult result) {
        ValidateSurfacePaths(chart, result);
        foreach(var node in chart.Nodes)if(TopologySurfacePaintRules.Error(node.StrokeWidth,node.Opacity,node.SurfaceOpacity,node.DashPattern) is {} error)
            Add(result,"node-surface-paint","Node '"+node.Id+"' "+error+".",node.Id);
        foreach(var node in chart.Nodes) if (TopologySurfacePaintRules.BorderColorError(node.BorderColor) is {} colorError)
            Add(result,"node-border-color","Node '"+node.Id+"' "+colorError+".",node.Id);
        foreach(var group in chart.Groups) {
            if (group.HeaderBand != null && (chart.LayoutMode != TopologyLayoutMode.Manual || group.Presentation != TopologyGroupPresentation.Container))
                Add(result,"group-header-band","An authored group header band requires a standard container in Manual layout.",group.Id);
            if(TopologySurfacePaintRules.Error(group.StrokeWidth,group.Opacity,group.SurfaceOpacity,group.DashPattern) is {} error)
                Add(result,"group-surface-paint","Group '"+group.Id+"' "+error+".",group.Id);
            if(TopologySurfacePaintRules.HasOverrides(group.StrokeWidth,group.Opacity,group.SurfaceOpacity,group.DashPattern)
                &&(chart.LayoutMode==TopologyLayoutMode.Geographic||group.Presentation==TopologyGroupPresentation.Compartment))
                Add(result,"group-surface-paint-presentation","Nondefault group surface paints require a standard container outside Geographic layout.",group.Id);
        }
        foreach(var edge in chart.Edges)if(TopologySurfacePaintRules.DashError(edge.DashPattern) is {} error)
            Add(result,"edge-"+TopologySurfacePaintRules.DashCode(edge.DashPattern),"Edge '"+edge.Id+"' "+error+".",edge.Id);
    }

    private static void ValidateSurfacePaths(TopologyChart chart, TopologyValidationResult result) {
        var pathCount = 0;
        var commandCount = 0;
        foreach (var node in chart.Nodes) {
            if (node.SurfacePaths.Count == 0) continue;
            if (chart.LayoutMode != TopologyLayoutMode.Manual) {
                Add(result, "node-surface-path-layout", "Native surface paths require Manual layout.", node.Id);
                return;
            }
            if (node.SurfacePaths.Count > TopologyPathDecoration.MaximumPaths - pathCount) {
                Add(result, "node-surface-path-budget", "Native node surfaces exceed the topology path limit.", node.Id);
                return;
            }
            pathCount += node.SurfacePaths.Count;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var path in node.SurfacePaths) {
                if (path == null || !ids.Add(path.Id)) {
                    Add(result, "node-surface-path", "Native surface paths require distinct local IDs and cannot be null.", node.Id);
                    return;
                }
                commandCount += path.Commands.Count;
                if (commandCount > TopologyPathDecoration.MaximumTotalCommands) {
                    Add(result, "node-surface-path-budget", "Native node surfaces exceed the topology path command limit.", node.Id);
                    return;
                }
            }
        }
    }
}
