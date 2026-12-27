using System;
using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Topology;
using ChartForgeX.Themes;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX.Mermaid;

/// <summary>Applies source presentation to the reusable model before either SVG or PNG rendering.</summary>
internal static class MermaidPresentation {
    internal static T Apply<T>(T model, MermaidDocument document, MermaidPresentationOptions? host = null) where T : class {
        host?.Validate();
        if (model is VisualArtifact artifact) {
            MermaidHeading.Name(artifact.Accessibility, document, () => artifact.Title);
            artifact.Accessibility.Description = document.Accessibility.Description;
            if (document.Configuration.Theme != null) artifact.Metadata["mermaid.config.theme"] = document.Configuration.Theme;
            if (document.Configuration.Layout != null) artifact.Metadata["mermaid.config.layout"] = document.Configuration.Layout;
            if (document.Configuration.Look != null) artifact.Metadata["mermaid.config.look"] = document.Configuration.Look;
            if (document.Configuration.FontFamily != null) artifact.Metadata["mermaid.config.fontFamily"] = document.Configuration.FontFamily;
            if (document.Configuration.FontSize.HasValue) artifact.Metadata["mermaid.config.fontSize"] = document.Configuration.FontSize.Value.ToString(CultureInfo.InvariantCulture);
            if (artifact.Model is TopologyChart topologyModel && topologyModel.DefaultRenderOptions?.FitContentToViewport == false)
                artifact.HtmlSizing = VisualArtifactHtmlSizing.PreserveSize;
            MermaidArtifactPolicy.Attach(artifact, document);

        } else if (model is SequenceArtifact sequence) {
            MermaidHeading.Name(sequence.Accessibility, document, () => sequence.Title);
            sequence.Accessibility.Description = document.Accessibility.Description;
            if (document.Theme != null) sequence.ThemeMode = string.Equals(document.Theme, "dark", StringComparison.OrdinalIgnoreCase) ? ThemeMode.Dark : ThemeMode.Light;
            if (host?.ThemeMode != null) sequence.ThemeMode = host.ThemeMode.Value;
            var preset=document.Configuration.Preset?.Resolve(sequence.ThemeMode,host?.Theme!=null,document.Configuration.Theme);
            sequence.Theme = Theme(sequence.Theme, document.Configuration, host,preset);
            if(document.Configuration.Look==null||document.Configuration.Look=="neo")sequence.Theme=sequence.Theme.Configure(builder=>builder.BarRadius=6);
            if(preset?.TryGet("rectBkgColor",out var rectangle)==true)foreach(var block in sequence.Blocks)if(block.Kind==SequenceArtifactBlockKind.Rect&&block.Text.Length==0)block.BackgroundColor=rectangle;
            document.Configuration.Sequence?.Apply(sequence, document is MermaidSequenceDocument sourceSequence && sourceSequence.Autonumber != null, host,preset,document.Configuration.Look==null||document.Configuration.Look=="neo");
            MermaidSequenceSurfaceEffects.Apply(sequence, document.Configuration, preset, host);
            if (document is MermaidSequenceDocument numbering && (numbering.Autonumber != null || document.Configuration.Sequence?.ShowSequenceNumbers == true))
                sequence.Layout = (sequence.Layout ?? new SequenceLayoutPolicy()).WithNumberPresentation(SequenceNumberPresentation.Badge);
        } else if (model is TopologyChart topology) {
            MermaidHeading.Name(topology.Accessibility, document, () => topology.Title);
            topology.Accessibility.Description = document.Accessibility.Description;
            if (document.Theme != null) topology.ThemeMode = Mode(document.Theme);
            if (host?.ThemeMode != null) topology.ThemeMode = host.ThemeMode.Value;
            var sizing = host?.TopologySizing ?? MermaidTopologySizing.Natural;
            topology.DefaultRenderOptions ??= new TopologyRenderOptions();
            // Mermaid never wraps a rank: a wide diagram stays wide, with every node under the ones that lead to it.
            topology.RankPlacement = TopologyRankPlacement.Aligned;
            topology.DefaultRenderOptions.FitContentToViewport = sizing == MermaidTopologySizing.FixedViewport;
            topology.Theme = Theme(topology.Theme, document.Configuration, host);
            topology.DefaultRenderOptions.AllowMultilineNodeLabels = true;
            topology.DefaultRenderOptions.WrapNodeLabels = true;
            topology.DefaultRenderOptions.MaxNodeSubtitleLines = 8;
            // Diagram connectors are flat single strokes, like node outlines; no glow layers.
            topology.DefaultRenderOptions.EdgeVisualStyle ??= ChartLineVisualStyle.Plain();
            // Mermaid has no health; an unknown status must not turn notation into a dashed warning line.
            // Families whose notation is dashed declare it on the edge.
            foreach (var edge in topology.Edges)
                if (edge.LineStyle == TopologyEdgeLineStyle.Auto && edge.DashPattern.Count == 0 && edge.Status == TopologyHealthStatus.Unknown) edge.LineStyle = TopologyEdgeLineStyle.Solid;
            foreach (var node in topology.Nodes) if (node.Status == TopologyHealthStatus.Unknown) node.ShowStatusBadge = false;
            MermaidFamilyPaints.Apply(topology, document, host);
            MermaidNativeStyles.ResolveLetterSpacing(topology);
        } else if (model is Chart chart) {
            MermaidHeading.Name(chart.Accessibility, document, () => chart.Title);
            chart.Accessibility.Description = document.Accessibility.Description;
            if (document.Theme != null) chart.ThemeMode(Mode(document.Theme));
            if (host?.ThemeMode != null) chart.ThemeMode(host.ThemeMode.Value);
            chart.Theme(Theme(chart.Options.Theme, document.Configuration, host, diagram: document.Kind == MermaidDiagramKind.Gantt, card: true));
            if (document.Kind == MermaidDiagramKind.Gantt) chart.Options.ShowCard = false;
            // Native charts are transparent by default. An authored canvas color also requests its paint.
            if (document.Kind == MermaidDiagramKind.Gantt || document.Configuration.ThemeColors?.HasBackground == true) chart.TransparentBackground(false);
            MermaidFamilyPaints.Apply(chart, document, host);
            document.Configuration.RadarTheme?.Apply(chart);
        } else if (model is IVisualBlock block) {
            MermaidHeading.Name(block.Options.Accessibility, document, () => block.Title);
            block.Options.Accessibility.Description = document.Accessibility.Description;
            if (document.Theme != null) block.Options.ThemeMode = Mode(document.Theme);
            if (host?.ThemeMode != null) block.Options.ThemeMode = host.ThemeMode.Value;
            // These blocks draw relationships in the axis colour, whose default is a hairline. A source lineColor or host theme still wins.
            if (host?.Theme == null && block is (BlockLayoutBlock or WardleyMapBlock or FishboneDiagramBlock))
                block.Options.Theme = block.Options.Theme.Configure(builder => {
                    builder.Light.Axis = builder.Light.MutedForeground; builder.Dark.Axis = builder.Dark.MutedForeground;
                });
            block.Options.Theme = Theme(block.Options.Theme, document.Configuration, host, diagram: block is GitGraphBlock, card: true);
            MermaidFamilyPaints.Apply(block, document, host);
            if (block is GitGraphBlock) {
                block.Options.ShowCard = false;
                block.Options.TransparentBackground = false;
            }
            // An explicit source preset or canvas requests paint; otherwise the card sits on a transparent
            // canvas, like a chart, so no page tone shows around its rounded corners.
            else {
                var canvasRequested = document.Configuration.ThemeColors?.HasBackground == true
                    || MermaidThemePreset.IsPreset(document.Configuration.Theme);
                block.Options.TransparentBackground = !canvasRequested
                    || block.Options.Theme.Resolve(block.Options.ThemeMode).Background.A == 0;
            }
        }
        return model;
    }

    private static VisualTheme Theme(VisualTheme source, MermaidSourceConfiguration configuration, MermaidPresentationOptions? host, MermaidThemePreset? resolved = null, double? defaultFontSize = null, bool diagram = true, bool card = false) {
        var preset = resolved ?? configuration.Preset?.Resolve(host?.ThemeMode ?? Mode(configuration.Theme ?? "default"), host?.Theme != null, configuration.Theme);
        // An explicit host owns the base palette. Typed source node, edge and Sequence
        // role paints remain more specific and are applied by their existing native owners.
        var basis = diagram ? DiagramTheme.Apply(source) : source;
        var theme = host?.Theme ?? preset?.Apply(basis, card) ?? basis;
        return theme.WithTypography(Typography(theme.Typography, configuration, host, defaultFontSize));
    }

    private static VisualTypography Typography(VisualTypography source, MermaidSourceConfiguration configuration, MermaidPresentationOptions? host, double? defaultFontSize = null) {
        var fontSize = host?.FontSize ?? configuration.FontSize ?? defaultFontSize;
        if (!fontSize.HasValue) return source.WithFamily(host?.FontFamily ?? configuration.FontFamily ?? source.Family);
        var scale = fontSize.Value / source.DataLabelSize;
        return new VisualTypography(host?.FontFamily ?? configuration.FontFamily ?? source.Family, source.TitleSize * scale,
            source.SubtitleSize * scale, source.AxisSize * scale, source.LegendSize * scale,
            fontSize ?? source.DataLabelSize, source.ScalarValueSize * scale, source.CenterValueSize * scale,
            source.AxisTitleSize * scale, source.MonospaceFamily);
    }
    private static ThemeMode Mode(string theme) => string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase) ? ThemeMode.Dark : ThemeMode.Light;
}
