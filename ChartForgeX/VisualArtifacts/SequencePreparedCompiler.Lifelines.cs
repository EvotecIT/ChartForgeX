using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
namespace ChartForgeX.VisualArtifacts;
internal static partial class SequencePreparedCompiler {
    // Lifelines and fragment frames carry the reading of a sequence, unlike a card outline that its fill already sets apart. They
    // take the quiet ink, which stays legible on the canvas in both modes and below the accent of the messages.
    private static ChartColor LifelineInk(VisualThemeColors colors) => colors.MutedForeground;
    private static void DrawLifeline(VisualSceneBuilder builder,SequencePreparedLayout.Item item,double x,double bottom,IReadOnlyList<ChartRect> captions,SequenceArtifactPaint paint,VisualThemeColors colors,double stroke) {
        var style=paint.LifelineStroke;
        var parts=LifelineParts(captions,x,item.Bounds.Bottom,bottom,style?.Width??stroke);
        if(style==null){foreach(var (top,end) in parts)builder.Line(x,top,x,end,paint.Lifeline??LifelineInk(colors),stroke,"sequence-lifeline",dash:new[]{6d,5d});return;}
        if(style.Color==null&&paint.Lifeline.HasValue)style=new ChartStrokeStyle(paint.Lifeline,style.Width,style.Opacity,style.Dash);
        var binding=VisualReferenceStroke.Paint(style,LifelineInk(colors),SvgColorRole.Any,out var color);var width=style.Width??stroke;
        using(builder.PushGroup(null,"sequence-lifeline-source",new Dictionary<string,string>{{"data-source-id",item.Id}}))
            foreach(var (top,end) in parts)builder.Line(x,top,x,end,color,width,"sequence-lifeline",dash:style.ResolveDash(new[]{6d,5d}),paint:binding);
        var extent=VisualReferenceStroke.PaintedWidth(style,LifelineInk(colors),stroke);
        builder.AddRegion(new VisualSemanticRegion(item.Id,"sequence-lifeline",new ChartRect(x-extent/2,item.Bounds.Bottom,extent,System.Math.Max(0,bottom-item.Bounds.Bottom)),item.Id));
    }
    // The captions a lifeline would run through. One on a fill of its own already covers the line.
    private static List<ChartRect> BareCaptions(SequenceArtifact model,SequencePreparedLayout layout) => model.Paint.MessageLabelFill.HasValue||model.ParticipantGroups.Count>0
        ? new List<ChartRect>() : layout.Messages.Where(item=>item.Text.Length>0||item.NumberText.Length>0).Select(item=>item.LabelBounds).OrderBy(bounds=>bounds.Y).ToList();
    // A lifeline breaks around the captions of messages that pass it, on any background, instead of crossing their words.
    private static IReadOnlyList<(double Top,double End)> LifelineParts(IReadOnlyList<ChartRect> captions,double x,double top,double bottom,double width) {
        // Round caps reach half the line's width past its ends.
        var margin=System.Math.Max(3,width/2+2);
        var parts=new List<(double Top,double End)>();var start=top;
        foreach(var caption in captions) {
            if(x<=caption.X-margin||x>=caption.Right+margin||caption.Bottom+margin<=start||caption.Y-margin>=bottom)continue;
            if(caption.Y-margin>start)parts.Add((start,caption.Y-margin));
            start=caption.Bottom+margin;
        }
        if(start<bottom)parts.Add((start,bottom));
        return parts;
    }
}
