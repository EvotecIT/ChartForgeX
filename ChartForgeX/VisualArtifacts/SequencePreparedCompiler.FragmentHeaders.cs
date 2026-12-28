using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
namespace ChartForgeX.VisualArtifacts;
internal static partial class SequencePreparedCompiler {
    // The incumbent native reference tab and authored fragment tabs share this exact generic contour.
    private static ChartPath SequenceTabPath(ChartRect b)=>new(new[]{ChartPathCommand.MoveTo(b.X,b.Y),ChartPathCommand.LineTo(b.Right,b.Y),ChartPathCommand.LineTo(b.Right,b.Bottom-7),ChartPathCommand.LineTo(b.Right-8,b.Bottom),ChartPathCommand.LineTo(b.X,b.Bottom)});
    // The words of one fragment or branch, with the space they take. A caption on a band covers what runs behind it.
    private readonly struct FragmentCaption {
        internal FragmentCaption(SequencePreparedLayout.Item item, bool branch, ChartRect bounds, bool tab = false) { Item = item; Branch = branch; Bounds = bounds; Tab = tab; }
        internal SequencePreparedLayout.Item Item { get; }
        internal bool Branch { get; }
        internal bool Tab { get; }
        internal ChartRect Bounds { get; }
    }

    private static List<FragmentCaption> FragmentCaptions(SequenceArtifact model, SequencePreparedLayout layout, VisualSceneBuilder builder) {
        var captions = new List<FragmentCaption>();
        var padding = layout.Presentation.Layout?.FragmentLabelPadding;
        ChartRect Words(string text, double x, double y) {
            var size = layout.Presentation.Measure(text, builder, SequenceTextRole.Fragment, layout.FontSize);
            return new ChartRect(x, y, size.Width, size.Height);
        }
        foreach (var item in layout.Blocks.OrderBy(item => model.Blocks[item.Index].Depth)) {
            var block = model.Blocks[item.Index];
            if (SequencePreparedLayout.IsInstant(block.Kind) || block.Kind == SequenceArtifactBlockKind.Rect && block.BackgroundColor.HasValue) continue;
            if (item.FragmentTabBounds is ChartRect tab) {
                captions.Add(new FragmentCaption(item, false, tab, tab: true));
                if (item.FragmentTitleBounds is ChartRect title && item.Text.Length > 0) {
                    var words = Words(item.Text, title.X, title.Y);
                    captions.Add(new FragmentCaption(item, false, new ChartRect(title.X + (title.Width - words.Width) / 2, title.Y, words.Width, words.Height)));
                }
            } else captions.Add(new FragmentCaption(item, false, Words(item.Text, item.Bounds.X + (padding ?? 8), item.Bounds.Y + (padding ?? 6))));
        }
        foreach (var item in layout.Branches)
            if (item.Text.Length > 0) captions.Add(new FragmentCaption(item, true, Words(item.Text, item.Bounds.X + (padding ?? 6), item.Bounds.Y + (padding ?? 5))));
        return captions;
    }

    // Captions paint after the lifelines and activation bars: a frame starts beside its first participant, so its words share their space.
    private static void PaintFragmentCaptions(VisualSceneBuilder builder, SequencePreparedLayout layout, IEnumerable<FragmentCaption> captions,
        VisualThemeColors colors, SequenceArtifactPaint paint, double stroke) {
        var fill = paint.FragmentFill ?? colors.Surface;
        var ink = paint.FragmentText ?? InkOn(fill, colors);
        foreach (var caption in captions) {
            var item = caption.Item; var bounds = caption.Bounds;
            using (builder.PushGroup(null, "sequence-fragment-caption", new Dictionary<string, string> { ["data-source-id"] = item.Id })) {
                if (caption.Tab) {
                    var padding = layout.Presentation.Layout?.FragmentLabelPadding ?? 6;
                    using (Surface(builder, paint.FragmentTabShadow, bounds, stroke))
                        builder.Path(SequenceTabPath(bounds), fill, paint.FragmentBorder ?? LifelineInk(colors), stroke, "sequence-fragment-tab", close: true);
                    Text(builder, item.FragmentKindText, new ChartRect(bounds.X + padding, bounds.Y + padding, bounds.Width - padding * 2, bounds.Height - padding * 2),
                        layout, SequenceTextRole.Fragment, ink, center: true, nativeRole: "sequence-fragment-kind");
                    builder.AddRegion(new VisualSemanticRegion(item.Id, "sequence-fragment-tab", bounds, item.FragmentKindText));
                } else if (item.FragmentTitleBounds is ChartRect title) {
                    Text(builder, item.Text, title, layout, SequenceTextRole.Fragment, paint.FragmentTitleText ?? paint.FragmentText ?? colors.Foreground, center: true, nativeRole: "sequence-fragment-title");
                    builder.AddRegion(new VisualSemanticRegion(item.Id, "sequence-fragment-title", title, item.Text));
                } else {
                    // Only a bar needs covering here; the lifelines already break around the words.
                    if (layout.Activations.Any(bar => bar.Bounds.X < bounds.Right + 3 && bar.Bounds.Right > bounds.X - 3 && bar.Bounds.Y < bounds.Bottom && bar.Bounds.Bottom > bounds.Y))
                        builder.Rect(new ChartRect(bounds.X - 3, bounds.Y, bounds.Width + 6, bounds.Height), fill, role: "sequence-fragment-caption-surface");
                    Text(builder, item.Text, bounds, layout, SequenceTextRole.Fragment, caption.Branch ? paint.FragmentTitleText ?? ink : ink);
                }
            }
        }
    }
}
