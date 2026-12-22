using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX.Mermaid;

/// <summary>
/// Projects the resolved family roles onto native models. Palettes travel through the shared theme, so SVG, PNG and HTML
/// read one set of colours; only marks without a theme token are painted individually. Source styles and class
/// definitions are already on the model and always win.
/// </summary>
internal static class MermaidFamilyPaints {
    /// <summary>Smallest contrast a derived palette colour keeps against the canvas when native marks draw it as a line or dot.</summary>
    private const double LineContrast = 2;
    /// <summary>Smallest contrast for a derived colour that fills an area.</summary>
    private const double AreaContrast = 1.25;

    internal static void Apply(Chart chart, MermaidDocument document, MermaidPresentationOptions? host) {
        var roles = Resolve(document, chart.Options.ThemeMode, host); if (roles == null) return;
        chart.Theme(WithPalette(chart.Options.Theme, document, roles));
        var canvas = Opaque(chart.Options.Theme.Resolve(chart.Options.ThemeMode).ElevatedSurface, chart.Options.ThemeMode, roles);
        switch (document.Kind) {
            case MermaidDiagramKind.Pie:
                PaintSlices(chart, roles, canvas);
                if (roles.TryGet("pieTitleTextColor", out var pieTitle)) chart.TitleStyle(style => style.Color = pieTitle);
                if (roles.TryGet("pieLegendTextColor", out var legend)) chart.LegendStyle(style => style.Color = legend);
                if (roles.TryGet("pieStrokeColor", out var outline))
                    chart.Options.Pie.SliceOutline = new ChartStrokeStyle(document.Configuration.Preset!.HasAuthored("pieStrokeColor") ? outline : Visible(outline, canvas, LineContrast), 1);
                break;
            case MermaidDiagramKind.Radar: case MermaidDiagramKind.Treemap:
                if (roles.TryGet("titleColor", out var title)) chart.TitleStyle(style => style.Color = title);
                // A curve colour the source names belongs to that series, so callers can read it from the model.
                if (document.Kind == MermaidDiagramKind.Radar && roles.PaletteSlots(document.Kind) is { } curves)
                    for (var index = 0; index < chart.Series.Count; index++)
                        if (curves[index % curves.Length] is { Authored: true } curve) chart.Series[index].Color = curve.Color;
                break;
            case MermaidDiagramKind.XYChart when roles.PlotPalette != null:
                var plot = roles.PlotPalette.Split(',');
                chart.Theme(chart.Options.Theme.WithPalette(Array.ConvertAll(plot, value => Visible(ChartColor.FromHex(value), canvas, LineContrast))));
                break;
            case MermaidDiagramKind.Quadrant when roles.TryGet("quadrant1Fill", out var region):
                var point = PointColor(document, roles, region); chart.Series[0].Markers(marker => marker.Fill = point);
                break;
            case MermaidDiagramKind.Gantt when document is MermaidGanttDocument gantt: ApplyTasks(chart, gantt, roles, canvas); break;
        }
    }

    internal static void Apply(IVisualBlock block, MermaidDocument document, MermaidPresentationOptions? host) {
        var roles = Resolve(document, block.Options.ThemeMode, host); if (roles == null) return;
        block.Options.Theme = WithPalette(block.Options.Theme, document, roles);
        void Token(string role, Action<VisualDesignTokens, ChartColor> assign) {
            // With a host theme only the marks the source names individually are still resolved here.
            if (!roles.TryGet(role, out var color)) return;
            block.Options.Theme = block.Options.Theme.Configure(builder => { assign(builder.Light, color); assign(builder.Dark, color); });
        }
        switch (document.Kind) {
            case MermaidDiagramKind.Packet:
                Token("packet.labelColor", (tokens, color) => { tokens.Foreground = color; tokens.Muted = color; tokens.MutedForeground = color; });
                break;
            case MermaidDiagramKind.TreeView:
                Token("treeView.labelColor", (tokens, color) => tokens.Foreground = color);
                Token("treeView.lineColor", (tokens, color) => tokens.Border = color);
                Token("treeView.descriptionColor", (tokens, color) => { tokens.Muted = color; tokens.MutedForeground = color; });
                Token("treeView.highlightStroke", (tokens, color) => tokens.Status.Info = new VisualTokenColor(color, color));
                break;
            case MermaidDiagramKind.Ishikawa when host?.Theme == null: Token("mainBkg", (tokens, color) => tokens.Surface = color); Token("textColor", (tokens, color) => tokens.Muted = color); break;
            case MermaidDiagramKind.Railroad when block is RailroadDiagramBlock railroad:
                if (roles.TryGet("mainBkg", out var reference) || roles.TryGet("primaryColor", out reference)) railroad.ReferenceFill ??= reference;
                if (roles.TryGet("secondaryColor", out var terminal)) railroad.TerminalFill ??= terminal;
                if (roles.TryGet("lineColor", out var track)) railroad.LineColor ??= track;
                break;
            case MermaidDiagramKind.Venn when block is VennDiagramBlock venn:
                if (roles.TryGet("vennSetTextColor", out var setText)) {
                    foreach (var set in venn.Sets) if (set is VennSet target) target.TextColor ??= setText;
                    foreach (var area in venn.Intersections) if (area is VennIntersection target) target.TextColor ??= setText;
                }
                Token("vennTitleTextColor", (tokens, color) => tokens.Foreground = color);
                break;
            case MermaidDiagramKind.Block when block is BlockLayoutBlock layout:
                var blockColors = block.Options.Theme.Resolve(block.Options.ThemeMode);
                roles.TryGet("nodeTextColor", out var text); var hasText = roles.TryGet("nodeTextColor", out _);
                foreach (var item in layout.Items) {
                    if (hasText && !item.TextStyle.Color.HasValue) item.TextStyle.Color = text;
                    if (roles.TryGet("mainBkg", out var fill) && !item.IsComposite && !item.Fill.HasValue) {
                        item.Fill = fill; if (!item.TextStyle.Color.HasValue) item.TextStyle.Color = Ink(fill, blockColors, roles);
                    }
                }
                break;
        }
    }

    internal static void Apply(TopologyChart chart, MermaidDocument document, MermaidPresentationOptions? host) {
        // Flowchart, Swimlane and Agentflow resolve outlines, icons and markers together in MermaidTopologySourcePaints.
        if (document.Kind is MermaidDiagramKind.Flowchart or MermaidDiagramKind.Swimlane or MermaidDiagramKind.Agentflow or MermaidDiagramKind.Cynefin) return;
        var roles = Resolve(document, chart.ThemeMode, host); if (roles == null) return;
        chart.Theme = WithPalette(chart.Theme, document, roles, topology: true);
        var themeColors = chart.Theme.Resolve(chart.ThemeMode); var canvas = Opaque(themeColors.Background, chart.ThemeMode, roles);
        ChartColor? Readable(ChartColor? fill) => Ink(fill, themeColors, roles);
        ChartColor? Role(params string[] names) { foreach (var name in names) if (roles.TryGet(name, out var color)) return color; return null; }
        // A colour the source names for the mark wins over the outline or tint a colour preset would cycle there.
        ChartColor? Named(string[] names) { foreach (var name in names) if (document.Configuration.Preset!.HasAuthored(name) && roles.TryGet(name, out var color)) return color; return null; }
        ChartColor? Fill(int index, params string[] names) => Named(names) ?? roles.AtBackground(index) ?? Role(names);
        ChartColor? Outline(int index, params string[] names) => Named(names) ?? roles.AtBorder(index) ?? Role(names);
        // Some dark presets pair a light alternate fill with light captions; an authored pair is kept as written.
        bool ReadsOn(ChartColor? text, string fill) => !text.HasValue || document.Configuration.Preset!.HasAuthored(fill)
            || !roles.TryGet(fill, out var color) || ChartColorMath.ContrastRatio(text.Value, color) >= 3;
        for (var index = 0; index < chart.Nodes.Count; index++) {
            var node = chart.Nodes[index]; node.Metadata.TryGetValue("mermaid.kind", out var kind);
            switch (document.Kind) {
                case MermaidDiagramKind.Class: Node(node, Fill(index, "mainBkg"), Outline(index, "nodeBorder"), Role("classText"), Readable); break;
                case MermaidDiagramKind.EntityRelationship: Node(node, Fill(index, "mainBkg"), Outline(index, "nodeBorder"), Role("nodeTextColor"), Readable); break;
                case MermaidDiagramKind.Requirement: Node(node, Fill(index, "requirementBackground"), Outline(index, "requirementBorderColor"), Role("requirementTextColor"), Readable); break;
                case MermaidDiagramKind.State:
                    if (kind is "start" or "end" or "fork" or "join") Node(node, kind == "end" ? null : Role("specialStateColor"), Role("specialStateColor"), null, Readable);
                    else Node(node, Role("stateBkg", "mainBkg"), Role("stateBorder", "nodeBorder"), Role("stateLabelColor"), Readable);
                    break;
                case MermaidDiagramKind.UseCase:
                    if (node.Shape == TopologyNodeShape.Actor) Node(node, Role("usecaseActorBkg", "actorBkg"), Role("usecaseActorBorder", "actorBorder"), Role("actorTextColor"), Readable);
                    else Node(node, Role("usecaseBkg", "mainBkg"), Role("usecaseBorder", "nodeBorder"), null, Readable);
                    break;
                case MermaidDiagramKind.Kanban when roles.Name == null: node.BorderColor ??= Named(new[] { "nodeBorder" }); break;
                case MermaidDiagramKind.Kanban: Node(node, Role("background"), Role("nodeBorder"), Role("textColor"), Readable); break;
                case MermaidDiagramKind.C4:
                    if (kind?.StartsWith("Person", StringComparison.OrdinalIgnoreCase) == true) Node(node, Role("personBkg"), Role("personBorder"), null, Readable);
                    break;
                case MermaidDiagramKind.EventModeling when node.Metadata.TryGetValue("mermaid.entityKind", out var entity):
                    // These pastel fills are fixed in every light Mermaid preset, so their captions keep a readable ink.
                    var fill = Role("em" + entity + "Fill"); Node(node, fill, Role("em" + entity + "Stroke"), fill.HasValue ? ChartColorMath.TextOnBackground(fill.Value) : null, Readable);
                    if (fill.HasValue) node.PaletteIndex = null;
                    break;
            }
        }
        for (var index = 0; index < chart.Groups.Count; index++) {
            var group = chart.Groups[index];
            switch (document.Kind) {
                case MermaidDiagramKind.State:
                    // Concurrent regions draw only their divider. Nested composites alternate their fill by depth.
                    var fill = group.Presentation == TopologyGroupPresentation.Compartment ? null
                        : Role(CompositeDepth(chart, group) % 2 == 0 || !ReadsOn(Role("stateLabelColor"), "altBackground") ? "compositeBackground" : "altBackground");
                    Group(group, fill, Outline(index, "stateBorder", "nodeBorder"), Role("stateLabelColor"), Readable); break;
                case MermaidDiagramKind.UseCase: Group(group, Fill(index, "usecaseBoundaryBkg", "clusterBkg"), Outline(index, "usecaseBoundaryBorder", "clusterBorder"), Role("titleColor"), Readable); break;
                case MermaidDiagramKind.Class: case MermaidDiagramKind.EntityRelationship: Group(group, Role("clusterBkg"), Role("clusterBorder"), Role("titleColor"), Readable); break;
                case MermaidDiagramKind.Kanban when roles.TryGet("cScale" + (index % 10 + 2), out var column):
                    if (document.Configuration.Preset!.HasAuthored("cScale" + (index % 10 + 2)) == false)
                        column = ChartColorMath.PreciseColor.FromColor(column).AdjustHsl(lightness: ChartColorMath.RelativeLuminance(canvas) > .5 ? 10 : -10).ToColor();
                    Group(group, column, null, ChartColorMath.TextOnBackground(column), Readable); break;
                case MermaidDiagramKind.Architecture: Group(group, null, Role("archGroupBorderColor"), null, Readable); break;
                case MermaidDiagramKind.EventModeling: Group(group, Role("emSwimlaneBackgroundOdd"), Role("emSwimlaneBackgroundStroke"), null, Readable); break;
            }
        }
        foreach (var edge in chart.Edges) switch (document.Kind) {
            case MermaidDiagramKind.State: Edge(edge, Role("transitionColor"), Role("transitionLabelColor"), Role("edgeLabelBackground"), Readable); break;
            // A label surface the source names here keeps the host theme's own text colour.
            case MermaidDiagramKind.Requirement: Edge(edge, Role("relationColor"), Role("relationLabelColor"), Role("relationLabelBackground"), _ => null); break;
            case MermaidDiagramKind.Architecture: Edge(edge, Role("archEdgeColor"), null, null, Readable); break;
            case MermaidDiagramKind.EventModeling: Edge(edge, Role("emRelationStroke"), null, null, Readable); break;
            case MermaidDiagramKind.UseCase:
                var caption = edge.Label ?? string.Empty;
                var line = caption.IndexOf("include", StringComparison.OrdinalIgnoreCase) >= 0 ? Role("usecaseIncludeLine")
                    : caption.IndexOf("extend", StringComparison.OrdinalIgnoreCase) >= 0 ? Role("usecaseExtendLine") : null;
                Edge(edge, line, null, Role("edgeLabelBackground"), Readable); break;
            case MermaidDiagramKind.Class: case MermaidDiagramKind.EntityRelationship: Edge(edge, null, null, Role("edgeLabelBackground"), Readable); break;
        }
    }

    internal static MermaidThemePreset? Resolve(MermaidDocument document, ThemeMode mode, MermaidPresentationOptions? host) =>
        document.Configuration.Preset?.Resolve(mode, host?.Theme != null, document.Configuration.Theme);

    private static VisualTheme WithPalette(VisualTheme theme, MermaidDocument document, MermaidThemePreset roles, bool topology = false) {
        // Slices are ranked by value in the native palette but coloured by source order in Mermaid; PaintSlices handles them.
        if (document.Kind == MermaidDiagramKind.Pie) return theme;
        var slots = roles.PaletteSlots(document.Kind); if (slots == null) return theme;
        var area = document.Kind == MermaidDiagramKind.Treemap;
        return theme.Configure(builder => { Assign(builder.Light, ThemeMode.Light); Assign(builder.Dark, ThemeMode.Dark); });
        void Assign(VisualDesignTokens tokens, ThemeMode mode) {
            var palette = new ChartColor[slots.Length];
            for (var index = 0; index < palette.Length; index++) {
                if (slots[index] is not { } slot) { palette[index] = tokens.Palette[index % tokens.Palette.Length]; continue; }
                palette[index] = slot.Authored ? slot.Color : Visible(slot.Color, Opaque(topology ? tokens.Background : tokens.ElevatedSurface, mode, roles), area ? AreaContrast : LineContrast);
            }
            tokens.Palette = palette;
        }
    }

    private static void PaintSlices(Chart chart, MermaidThemePreset roles, ChartColor canvas) {
        if (roles.PaletteSlots(MermaidDiagramKind.Pie) is not { } slots) return;
        foreach (var series in chart.Series) {
            while (series.PointColors.Count < series.Points.Count) series.PointColors.Add(null);
            for (var index = 0; index < series.Points.Count; index++)
                if (slots[index % slots.Length] is { } slot) series.PointColors[index] = slot.Authored ? slot.Color : Visible(slot.Color, canvas, AreaContrast);
        }
    }

    /// <summary>Steps a derived colour away from the canvas, keeping its hue, until a mark drawn with it can be seen.</summary>
    internal static ChartColor Visible(ChartColor color, ChartColor canvas, double contrast) {
        var step = ChartColorMath.RelativeLuminance(canvas) > .5 ? -4 : 4; var value = ChartColorMath.PreciseColor.FromColor(color); var result = color;
        for (var attempt = 0; attempt < 25 && ChartColorMath.ContrastRatio(result, canvas) < contrast; attempt++) { value = value.AdjustHsl(lightness: step); result = value.ToColor(); }
        return result;
    }

    /// <summary>One marker colour that stays visible on all four regions, including the ones the source recolours.</summary>
    private static ChartColor PointColor(MermaidDocument document, MermaidThemePreset roles, ChartColor first) {
        var regions = new ChartColor[4]; var authored = false;
        for (var index = 0; index < 4; index++) {
            var own = document.Configuration.Quadrant?.RegionFill(index + 1); authored |= own.HasValue;
            regions[index] = own ?? (roles.TryGet("quadrant" + (index + 1) + "Fill", out var derived) ? derived : first);
        }
        var best = Visible(regions[0], regions[0], 3); if (!authored) return best;
        double Lowest(ChartColor color) { var low = double.MaxValue; foreach (var region in regions) low = Math.Min(low, ChartColorMath.ContrastRatio(color, region)); return low; }
        foreach (var candidate in new[] { ChartColor.Black, ChartColor.White })
            if (Lowest(best) < 3 && Lowest(candidate) > Lowest(best)) best = candidate;
        return best;
    }

    private static void ApplyTasks(Chart chart, MermaidGanttDocument document, MermaidThemePreset roles, ChartColor canvas) {
        if (roles.TryGet("titleColor", out var title)) chart.TitleStyle(style => style.Color = title);
        if (roles.TryGet("gridColor", out var grid))
            chart.Theme(chart.Options.Theme.Configure(builder => { builder.Light.Border = grid; builder.Dark.Border = grid; }));
        if (roles.TryGet("todayLineColor", out var today) && chart.Options.Gantt.TodayStyle?.Color == null) {
            var style = chart.Options.Gantt.TodayStyle;
            chart.Options.Gantt.TodayStyle = style == null ? new ChartStrokeStyle(today) : new ChartStrokeStyle(today, style.Width, style.Opacity, style.Dash);
        }
        for (var index = 0; index < document.Tasks.Count; index++) {
            var task = document.Tasks[index]; var series = chart.Series[index]; if (series.Color.HasValue) continue;
            bool Tagged(string tag) => task.Tags.Exists(item => string.Equals(item, tag, StringComparison.OrdinalIgnoreCase));
            var role = task.IsVerticalMarker ? "vertLineColor" : Tagged("done") ? "doneTaskBkgColor" : Tagged("active") ? "activeTaskBkgColor"
                : Tagged("crit") ? "critBkgColor" : "taskBkgColor";
            if (roles.TryGet(role, out var color))
                series.Color = document.Configuration.Preset!.HasAuthored(role) ? color : Visible(color, canvas, LineContrast);
        }
    }

    private static int CompositeDepth(TopologyChart chart, TopologyGroup group) {
        var depth = 0; var parent = group.ParentGroupId;
        while (parent != null && depth <= chart.Groups.Count) {
            var owner = chart.Groups.Find(item => item.Id == parent); if (owner == null) break;
            if (owner.Presentation != TopologyGroupPresentation.Compartment) depth++;
            parent = owner.ParentGroupId;
        }
        return depth;
    }

    /// <summary>
    /// Readable text for a fill the source names when no source text colour is left to go with it, for example because
    /// a host theme replaced it. Null keeps the theme's own text, which is preferred while it can be read.
    /// </summary>
    internal static ChartColor? Ink(ChartColor? fill, VisualThemeColors colors, MermaidThemePreset? roles) {
        if (fill is not { } color || color.A == 0 || roles != null && (roles.TryGet("primaryTextColor", out _) || roles.TryGet("textColor", out _))) return null;
        // What shows through a translucent fill is unknown without an opaque canvas, so the host's text stays.
        if (color.A < 255 && colors.Background.A < 255) return null;
        if (color.A < 255) color = ChartColorMath.CompositeOverOpaque(color, colors.Background);
        return ChartColorMath.ContrastRatio(colors.Foreground, color) >= 4.5 ? (ChartColor?)null : ChartColorMath.AccessibleTextOnBackground(color);
    }

    /// <summary>A canvas that is not opaque shows whatever lies behind it, so contrast follows the light or dark look instead.</summary>
    private static ChartColor Opaque(ChartColor canvas, ThemeMode mode, MermaidThemePreset roles) => canvas.A == 255 ? canvas
        : mode == ThemeMode.Dark || MermaidThemePreset.IsDarkPreset(roles.Name) ? ChartColor.Black : ChartColor.White;

    private static void Node(TopologyNode node, ChartColor? fill, ChartColor? stroke, ChartColor? text, Func<ChartColor?, ChartColor?> ink) {
        if (node.Shape == TopologyNodeShape.TextBlock) fill = null;
        if (node.BackgroundColor == null) text ??= ink(fill);
        node.BackgroundColor ??= fill; node.Color ??= stroke; node.LabelColor ??= text;
    }
    private static void Group(TopologyGroup group, ChartColor? fill, ChartColor? stroke, ChartColor? text, Func<ChartColor?, ChartColor?> ink) {
        if (group.BackgroundColor == null) text ??= ink(fill);
        group.BackgroundColor ??= fill; group.BorderColor ??= stroke; group.LabelColor ??= text;
    }
    private static void Edge(TopologyEdge edge, ChartColor? line, ChartColor? text, ChartColor? background, Func<ChartColor?, ChartColor?> ink) {
        if (edge.LabelBackgroundColor == null) text ??= ink(background);
        edge.Color ??= line; edge.LabelColor ??= text; edge.LabelBackgroundColor ??= background;
    }
}
