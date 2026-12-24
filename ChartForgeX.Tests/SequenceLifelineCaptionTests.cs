using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class SequenceLifelineCaptionTests {
    [Fact]
    public void PassedLifeline_LeavesTheMessageCaptionFree() {
        var visual = SequencePreparedCompiler.PrepareDefault(Reset());
        var caption = visual.CapturedSemanticSnapshot!.Edges.Single(edge => edge.Label == "Reset link").ResolvedLabelBounds!.Value;
        var portal = Lifelines(visual).GroupBy(line => line.Start.X).OrderBy(group => group.Key).ElementAt(1).OrderBy(line => line.Start.Y).ToArray();

        Assert.InRange(portal[0].Start.X, caption.X, caption.Right);
        Assert.DoesNotContain(portal, line => line.Start.Y < caption.Bottom && line.End.Y > caption.Y);
        Assert.Contains(portal, line => line.End.Y <= caption.Y);
        Assert.Contains(portal, line => line.Start.Y >= caption.Bottom);
    }

    [Fact]
    public void CaptionOnItsOwnFill_KeepsTheLifelineWhole() {
        var sequence = Reset();
        sequence.Paint.MessageLabelFill = ChartColor.White;

        Assert.Equal(3, Lifelines(SequencePreparedCompiler.PrepareDefault(sequence)).Length);
    }

    [Fact]
    public void WideLifeline_KeepsItsRoundEndsOutOfTheCaption() {
        var visual = Red(width: 20);
        var caption = visual.CapturedSemanticSnapshot!.Edges.Single(edge => edge.Label == "Reset link").ResolvedLabelBounds!.Value;
        var lines = SvgLifelines(visual);

        Assert.Contains(lines, line => line.X > caption.X && line.X < caption.Right);
        Assert.DoesNotContain(lines, line => line.X + 10 > caption.X && line.X - 10 < caption.Right && line.Top - 10 < caption.Bottom && line.End + 10 > caption.Y);
        Assert.Equal(0, RedPixels(visual, caption));
        Assert.NotEqual(0, RedPixels(visual, new ChartRect(0, 0, visual.Size.Width, visual.Size.Height)));
    }

    [Fact]
    public void LifelineCoveredByCaptions_DrawsNothing() {
        // The clearance this width needs around the captions leaves no part of any lifeline.
        var visual = Red(width: 400);

        Assert.Empty(SvgLifelines(visual));
        Assert.Equal(0, RedPixels(visual, new ChartRect(0, 0, visual.Size.Width, visual.Size.Height)));
    }

    private static PreparedVisual Red(double width) {
        var sequence = Reset();
        sequence.Paint.LifelineStroke = new ChartStrokeStyle(ChartColor.FromHex("#FF0000"), width, dash: Array.Empty<double>());
        return SequencePreparedCompiler.PrepareDefault(sequence);
    }

    private static (double X, double Top, double End)[] SvgLifelines(PreparedVisual visual) => XDocument.Parse(visual.ToSvg()).Descendants()
        .Where(element => (string?)element.Attribute("data-cfx-role") == "sequence-lifeline")
        .Select(line => ((double)line.Attribute("x1")!, (double)line.Attribute("y1")!, (double)line.Attribute("y2")!)).ToArray();

    private static int RedPixels(PreparedVisual visual, ChartRect area) {
        var image = PngReader.Decode(visual.ToPng());
        var scale = image.Width / visual.Size.Width;
        var count = 0;
        for (var y = (int)(area.Y * scale); y < Math.Min(image.Height, area.Bottom * scale); y++) {
            for (var x = (int)(area.X * scale); x < Math.Min(image.Width, area.Right * scale); x++) {
                var at = (y * image.Width + x) * 4;
                if (image.Pixels[at] > 200 && image.Pixels[at + 1] < 80 && image.Pixels[at + 2] < 80) count++;
            }
        }
        return count;
    }

    private static SequenceArtifact Reset() => SequenceArtifact.Create("reset")
        .AddParticipant("user", "User").AddParticipant("portal", "Portal").AddParticipant("mail", "Mail")
        .AddMessage("user", "portal", "Forgot password").AddMessage("portal", "mail", "Send link").AddMessage("mail", "user", "Reset link");

    private static VisualSceneLine[] Lifelines(PreparedVisual visual) => visual.Scene.Nodes.OfType<VisualSceneLine>().Where(line => line.Role == "sequence-lifeline").ToArray();
}
