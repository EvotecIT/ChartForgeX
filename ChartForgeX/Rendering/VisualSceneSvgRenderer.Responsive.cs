using System;
using System.Collections.Generic;
using System.Globalization;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal static partial class VisualSceneSvgRenderer {
    private const string HeatmapCell = "heatmap-cell";

    // What a linked cell's own title and address already say.
    private static readonly HashSet<string> RedundantCellAttributes = new(StringComparer.Ordinal) {
        "id", "aria-label", "role", "data-cfx-source-id", "data-cfx-meta-state", "data-cfx-state-label",
        "data-cfx-series-key", "data-cfx-series-scope", "data-cfx-point", "data-cfx-source-point",
        "data-cfx-series", "data-cfx-value", "data-cfx-x", "data-cfx-y"
    };

    /// <summary>What a responsive drawing writes more briefly than a static one. It paints the same.</summary>
    private sealed class ResponsivePlan {
        /// <summary>The starts and ends of the groups that are not written: linked cells and clips that cut nothing.</summary>
        internal HashSet<int> Omitted { get; } = new();
        /// <summary>The cell each heatmap link stands for, by the link's index.</summary>
        internal Dictionary<int, int> LinkedCells { get; } = new();
        /// <summary>The shapes inside those links, which leave out the width of a stroke they don't have.</summary>
        internal HashSet<int> LinkedShapes { get; } = new();
        /// <summary>The pattern tiles that paint the outline of their own clip.</summary>
        internal HashSet<int> Outlines { get; } = new();
        /// <summary>The clips something written refers to.</summary>
        internal HashSet<int> Clips { get; } = new();
        /// <summary>The image fills equal to an earlier one, with the index of that one.</summary>
        internal Dictionary<int, int> SharedFills { get; } = new();
    }

    private static ResponsivePlan PlanResponsive(VisualScene scene, VisualSvgOptions? options, EffectExportPlan? effects) {
        var nodes = scene.Nodes;
        var plan = new ResponsivePlan();
        var ends = new int[nodes.Count];
        var clips = new int[nodes.Count];
        var open = new Stack<int>();
        var rectangles = new Dictionary<(double X, double Y, double Width, double Height), int>();
        Dictionary<(string Width, string Height, string Data), int>? fills = null;
        for (var i = 0; i < nodes.Count; i++) {
            if (nodes[i] is VisualSceneEndGroup) ends[open.Pop()] = i;
            else if (nodes[i] is VisualSceneGradient { AuthoredFill.ImageData: { } image } fill) {
                var (width, height) = ImageFillSize(fill);
                var key = (N(width), N(height), image.DataUri);
                fills ??= new();
                if (fills.TryGetValue(key, out var first)) plan.SharedFills.Add(i, first);
                else fills.Add(key, i);
            } else if (nodes[i] is VisualSceneGroup group) {
                open.Push(i);
                clips[i] = i;
                // Equal rectangles share the first one's clip, as WriteClips writes them.
                if (group.PathClip != null || group.Clip is not { } bounds) continue;
                var key = (bounds.X, bounds.Y, bounds.Width, bounds.Height);
                if (rectangles.TryGetValue(key, out var canonical)) clips[i] = canonical;
                else rectangles.Add(key, i);
            }
        }

        for (var i = 0; i < nodes.Count; i++) {
            if (nodes[i] is not VisualSceneGroup group) continue;
            if (IsLinkedCell(nodes, ends, i, effects)) {
                plan.Omitted.Add(i); plan.Omitted.Add(ends[i]);
                plan.LinkedCells.Add(i + 1, i);
                for (var shape = i + 2; shape < ends[i + 1]; shape++)
                    if (PlainRectangle(nodes[shape]) is { Role: HeatmapCell + "-shape" }) plan.LinkedShapes.Add(shape);
            }

            if (group.PathClip != null) {
                if (IsPatternTile(scene, i, options)) {
                    if (RoundedRectangle(group.PathClip) == null) { plan.Clips.Add(i); plan.Outlines.Add(i); }
                } else plan.Clips.Add(i);
            } else if (group.Clip is { } clip) {
                if (ClipsOnlyInside(group, clip, nodes, ends[i], i, options)) { plan.Omitted.Add(i); plan.Omitted.Add(ends[i]); }
                else plan.Clips.Add(clips[i]);
            }

            // Nothing inside an authored image or a captured mask is written.
            if (group.ImageResource != null || effects?.BakedMasks.ContainsKey(i) == true) i = ends[i];
        }

        return plan;
    }

    // A cell that holds nothing but its link. The link takes the cell's place, and its title is the name and the tooltip.
    private static bool IsLinkedCell(IReadOnlyList<VisualSceneNode> nodes, int[] ends, int index, EffectExportPlan? effects) =>
        nodes[index] is VisualSceneGroup { Role: HeatmapCell, Href: null, Tooltip: null, ImageResource: null, SurfaceShadow: null }
            && nodes[index + 1] is VisualSceneGroup { Role: HeatmapCell + "-link", Href: not null }
            && ends[index + 1] + 1 == ends[index] && effects?.BakedMasks.ContainsKey(index) != true;

    // A group that does nothing but clip one rectangle, which has no stroke and lies at least a pixel inside.
    private static bool ClipsOnlyInside(VisualSceneGroup group, ChartRect clip, IReadOnlyList<VisualSceneNode> nodes, int end, int index, VisualSvgOptions? options) {
        if (end != index + 2 || group.Role != null || group.Id != null || group.Href != null || group.Tooltip != null || group.Metadata.Count > 0
            || group.Opacity != 1 || group.Rotation.HasValue || group.Translation.HasValue || group.ImageResource != null
            || group.SurfaceShadow != null || group.RetainedEffect != null) return false;
        if (PlainRectangle(nodes[index + 1]) is not { } shape || ResolvePaint(shape.Stroke, shape.Paint?.Stroke, options) != "none") return false;
        // Compare what is written, which is rounded.
        static double Written(double value) => double.Parse(N(value), CultureInfo.InvariantCulture);
        double x = Written(clip.X), y = Written(clip.Y), width = Written(clip.Width), height = Written(clip.Height);
        var ink = shape.Bounds;
        double left = Written(ink.X), top = Written(ink.Y);
        return left >= x + 1 && top >= y + 1 && left + Written(ink.Width) <= x + width - 1 && top + Written(ink.Height) <= y + height - 1;
    }

    /// <summary>The rectangle a node writes as a <c>rect</c>, or null when it writes anything else.</summary>
    private static VisualSceneRectangle? PlainRectangle(VisualSceneNode node) =>
        (node is VisualSceneGradient gradient ? gradient.Shape : node) is VisualSceneRectangle { HasPartialCorners: false } rect ? rect : null;

    private static string ClipId(string prefix, int index) => prefix + "-clip-" + index.ToString(CultureInfo.InvariantCulture);

    private static string OutlineId(string prefix, int index) => ClipId(prefix, index).Replace("-clip-", "-p");

    // The link keeps its own attributes except its place in the tab order, which an address already gives it, and takes the
    // cell's in their order. Both arguments are a start tag as written, whose escaped values hold no quotation mark.
    private static List<KeyValuePair<string, string>> MergeCellLink(string cell, string link) {
        var merged = Attributes(link);
        merged.RemoveAll(attribute => attribute.Key == "tabindex");
        foreach (var attribute in Attributes(cell)) {
            if (RedundantCellAttributes.Contains(attribute.Key)) continue;
            var existing = merged.FindIndex(item => item.Key == attribute.Key);
            if (existing < 0) merged.Add(attribute); else merged[existing] = attribute;
        }

        return merged;
    }

    private static List<KeyValuePair<string, string>> Attributes(string startTag) {
        var attributes = new List<KeyValuePair<string, string>>();
        for (var space = startTag.IndexOf(' '); space >= 0 && space < startTag.Length;) {
            var equals = startTag.IndexOf('=', space);
            var end = startTag.IndexOf('"', equals + 2);
            attributes.Add(new KeyValuePair<string, string>(startTag.Substring(space + 1, equals - space - 1), startTag.Substring(equals + 2, end - equals - 2)));
            space = end + 1;
        }

        return attributes;
    }
}
