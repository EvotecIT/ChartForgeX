using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
namespace ChartForgeX.VisualArtifacts;
internal static partial class SequencePreparedCompiler {
    // Lifelines and fragment frames carry the reading of a sequence, unlike a card outline that its fill already sets apart. They
    // take the quiet ink, which stays legible on the canvas in both modes and below the accent of the messages.
    private static ChartColor LifelineInk(VisualThemeColors colors) => colors.MutedForeground;
    private static void DrawLifeline(VisualSceneBuilder builder,SequencePreparedLayout.Item item,double x,double bottom,SequenceArtifactPaint paint,VisualThemeColors colors,double stroke) {
        var style=paint.LifelineStroke;
        if(style==null){builder.Line(x,item.Bounds.Bottom,x,bottom,paint.Lifeline??LifelineInk(colors),stroke,"sequence-lifeline",dash:new[]{6d,5d});return;}
        if(style.Color==null&&paint.Lifeline.HasValue)style=new ChartStrokeStyle(paint.Lifeline,style.Width,style.Opacity,style.Dash);
        var binding=VisualReferenceStroke.Paint(style,LifelineInk(colors),SvgColorRole.Any,out var color);var width=style.Width??stroke;
        using(builder.PushGroup(null,"sequence-lifeline-source",new Dictionary<string,string>{{"data-source-id",item.Id}}))
            builder.Line(x,item.Bounds.Bottom,x,bottom,color,width,"sequence-lifeline",dash:style.ResolveDash(new[]{6d,5d}),paint:binding);
        var extent=VisualReferenceStroke.PaintedWidth(style,LifelineInk(colors),stroke);
        builder.AddRegion(new VisualSemanticRegion(item.Id,"sequence-lifeline",new ChartRect(x-extent/2,item.Bounds.Bottom,extent,System.Math.Max(0,bottom-item.Bounds.Bottom)),item.Id));
    }
}
