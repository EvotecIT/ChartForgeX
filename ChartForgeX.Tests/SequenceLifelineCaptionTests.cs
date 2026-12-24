using ChartForgeX.Primitives;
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

    private static SequenceArtifact Reset() => SequenceArtifact.Create("reset")
        .AddParticipant("user", "User").AddParticipant("portal", "Portal").AddParticipant("mail", "Mail")
        .AddMessage("user", "portal", "Forgot password").AddMessage("portal", "mail", "Send link").AddMessage("mail", "user", "Reset link");

    private static VisualSceneLine[] Lifelines(PreparedVisual visual) => visual.Scene.Nodes.OfType<VisualSceneLine>().Where(line => line.Role == "sequence-lifeline").ToArray();
}
