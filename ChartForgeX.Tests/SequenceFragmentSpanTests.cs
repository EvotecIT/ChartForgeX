using System;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Mermaid;
using ChartForgeX.Rendering;
using ChartForgeX.Typography;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>A fragment frame surrounds what it holds and leaves the other participants outside.</summary>
public sealed class SequenceFragmentSpanTests {
    private const string Participants = "sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\nparticipant D\n";

    [Fact]
    public void AFrameReachesOnlyTheParticipantsOfItsMessages() {
        var prepared = Prepare(Participants + "loop Retry\nB->>C: Ask\nend\nA->>D: Done");
        var frame = Region(prepared, "sequence-block", "Retry");
        Assert.InRange(Lane(prepared, "B"), frame.Bounds.Left, frame.Bounds.Right); Assert.InRange(Lane(prepared, "C"), frame.Bounds.Left, frame.Bounds.Right);
        Assert.True(Lane(prepared, "A") < frame.Bounds.Left); Assert.True(Lane(prepared, "D") > frame.Bounds.Right);
    }

    [Fact]
    public void ANestedFrameAndANoteWidenTheOuterFrame() {
        var prepared = Prepare(Participants + "alt Outer\nA->>B: One\nopt Inner\nB->>C: Two\nend\nNote right of C: Kept for a year\nend\nA->>D: Done");
        var outer = Region(prepared, "sequence-block", "Outer").Bounds; var inner = Region(prepared, "sequence-block", "Inner").Bounds;
        var note = prepared.Regions.Single(region => region.Role == "sequence-note").Bounds;
        Assert.True(outer.Left < inner.Left && outer.Right > inner.Right); Assert.True(outer.Right > note.Right);
    }

    [Theory]
    [InlineData("D->>D: Write the audit record")]
    [InlineData("A->>A: Write the audit record")]
    public void ASelfMessageAndItsCaptionStayInsideTheFrame(string message) {
        // The message region also covers the free slot beside the lifeline, so the drawn caption decides.
        var prepared = Prepare(Participants + "opt Audit\n" + message + "\nend\nA->>D: Done"); var frame = Region(prepared, "sequence-block", "Audit").Bounds;
        var text = XDocument.Parse(prepared.ToSvg()).Descendants().Single(node => node.Name.LocalName == "text" && node.Value == "Write the audit record");
        var left = (double)text.Attribute("x")!; var width = TextLayoutEngine.Measure(text.Value, new TextStyle {
            Font = new FontSpec { Family = (string)text.Attribute("font-family")!, Weight = (int)text.Attribute("font-weight")! }, FontSize = (double)text.Attribute("font-size")! }).Width;
        Assert.True(frame.Left < left && frame.Right > left + width, "Caption from " + left + " over " + width + " leaves " + frame);
    }

    [Fact]
    public void AShortSpanStillGivesALongCaptionReadableRoom() {
        var prepared = Prepare(Participants + "loop Every retry until the bank answers\nA->>A: x\nend\nA->>D: Done");
        Assert.True(Region(prepared, "sequence-block", "Every retry until the bank answers").Bounds.Width >= 160);
    }

    [Fact]
    public void AFrameWithoutContentKeepsTheFullWidth() {
        var prepared = Prepare(Participants + "A->>D: Go\nopt Nothing yet\nend\nA->>D: Done");
        var frame = Region(prepared, "sequence-block", "Nothing yet").Bounds;
        Assert.True(frame.Left < Lane(prepared, "A") && frame.Right > Lane(prepared, "D"));
    }

    [Fact]
    public void TheKeywordTabStaysInFrontOfTheActivationBarItStartsBeside() {
        var svg = XDocument.Parse(Prepare(Participants + "A->>+B: Open\ncritical Lock\nB->>C: Ask\noption Busy\nB->>C: Wait\nend\nB-->>-A: Done").ToSvg()).Descendants().ToList();
        var bar = svg.FindLastIndex(node => Role(node) == "sequence-activation-bar");
        Assert.True(bar >= 0 && svg.FindIndex(node => Role(node) == "sequence-fragment-tab") > bar);
        Assert.True(svg.FindIndex(node => node.Name.LocalName == "text" && node.Value.StartsWith("option", StringComparison.Ordinal)) > bar);
    }

    [Fact]
    public void AHeaderCaptionBreaksTheLifelineBehindIt() {
        var artifact = new SequenceArtifact { Id = "retry" }.AddParticipant("a", "Alpha").AddParticipant("b", "Beta");
        artifact.AddMessage("a", "b", "One").AddMessage("a", "b", "Two").AddBlock(SequenceArtifactBlockKind.Loop, "Retry", 0, 1);
        var svg = XDocument.Parse(SequencePreparedCompiler.PrepareDefault(artifact).ToSvg());
        var caption = svg.Descendants().Single(node => node.Name.LocalName == "text" && node.Value.StartsWith("loop", StringComparison.Ordinal));
        double x = (double)caption.Attribute("x")!, y = (double)caption.Attribute("y")! - 3;
        Assert.DoesNotContain(svg.Descendants().Where(node => Role(node) == "sequence-lifeline"), line =>
            (double)line.Attribute("x1")! >= x && (double)line.Attribute("x1")! < x + 20 && (double)line.Attribute("y1")! < y && (double)line.Attribute("y2")! > y);
    }

    [Fact]
    public void ALifelineRunsUpToTheKeywordTab() {
        var prepared = Prepare(Participants + "loop Retry\nA->>B: Ask\nend"); var svg = XDocument.Parse(prepared.ToSvg()); var lane = Lane(prepared, "A");
        var tab = prepared.Regions.Single(region => region.Role == "sequence-fragment-tab").Bounds;
        Assert.InRange(lane, tab.Left, tab.Right);
        Assert.Contains(svg.Descendants().Where(node => Role(node) == "sequence-lifeline"), line => Math.Abs((double)line.Attribute("x1")! - lane) < .01
            && (double)line.Attribute("y1")! < tab.Top && (double)line.Attribute("y2")! > tab.Bottom);
    }

    [Fact]
    public void AFrameKeepsItsDistanceFromAnActivationBar() {
        const string Body = "A->>B: Save\nloop Audit\nB-->>A: Stored\nend\nB-->>A: Done";
        var plain = Prepare(Participants + Body); var active = Prepare(Participants + Body.Replace("A->>B", "A->>+B").Replace("B-->>A: Done", "B-->>-A: Done"));
        var bar = active.Regions.First(region => region.Role == "sequence-activation").Bounds;
        double Beside(PreparedVisual prepared) => Region(prepared, "sequence-block", "Audit").Bounds.Right - Lane(prepared, "B");
        Assert.Equal(Beside(plain) + bar.Width / 2, Beside(active), 3);
    }

    [Fact]
    public void AFrameHoldsNestedActivationBars() {
        var prepared = Prepare(Participants + "loop Audit\nA->>+B: One\nA->>+B: Two\nA->>+B: Three\nA->>+B: Four\nA->>+B: Five\nend\nA->>D: Done");
        var frame = Region(prepared, "sequence-block", "Audit").Bounds; var bars = prepared.Regions.Where(region => region.Role == "sequence-activation").ToArray(); Assert.Equal(5, bars.Length);
        Assert.All(bars, bar => Assert.True(bar.Bounds.Right + 8 <= frame.Right, bar.Bounds.Right + " against " + frame.Right));
    }

    [Fact]
    public void AFrameHoldsTheSelfMessageOfAWideParticipant() {
        var artifact = new SequenceArtifact { Id = "wide", Width = 1200, Layout = new SequenceLayoutPolicy(selfMessageRouting: SequenceSelfMessageRouting.Orthogonal) }
            .AddParticipant("a", "Alpha").AddParticipant("b", "Beta");
        artifact.Participants[0].MinimumWidth = 320;
        artifact.AddMessage("a", "a", "Check").AddBlock(SequenceArtifactBlockKind.Loop, "Retry", 0, 0);
        var prepared = SequencePreparedCompiler.PrepareDefault(artifact);
        var frame = Assert.Single(prepared.Regions, region => region.Role == "sequence-block").Bounds; var message = Assert.Single(prepared.Regions, region => region.Role == "sequence-message").Bounds;
        Assert.True(message.Right <= frame.Right && message.Left >= frame.Left, message.Right + " against " + frame.Right);
    }

    [Fact]
    public void AFrameHoldsASelfMessageBesideNestedActivationBars() {
        var artifact = new SequenceArtifact { Id = "nested", Width = 1200, Layout = new SequenceLayoutPolicy(selfMessageRouting: SequenceSelfMessageRouting.Orthogonal) }
            .AddParticipant("a", "Alpha").AddParticipant("b", "Beta");
        artifact.Participants[0].MinimumWidth = 320;
        for (var bar = 0; bar < 8; bar++) artifact.AddActivation("a", true, 0);
        artifact.AddMessage("a", "a", "Check").AddBlock(SequenceArtifactBlockKind.Loop, "Retry", 0, 0);
        var prepared = SequencePreparedCompiler.PrepareDefault(artifact); var frame = Region(prepared, "sequence-block", "Retry").Bounds;
        var route = Assert.Single(prepared.Regions, region => region.Role == "sequence-message").Bounds;
        Assert.True(route.Right <= frame.Right, route.Right + " against " + frame.Right);
    }

    [Theory]
    [InlineData("loop Work\nactivate C\nA->>B: Go\ndeactivate C\nend\nA->>D: Done", true)]
    [InlineData("activate C\nloop Work\nA->>B: Go\nend\ndeactivate C\nA->>D: Done", false)]
    public void AFrameReachesTheActivationsWrittenInsideIt(string body, bool inside) {
        var prepared = Prepare(Participants + body); var frame = Region(prepared, "sequence-block", "Work").Bounds;
        var bar = prepared.Regions.First(region => region.Role == "sequence-activation").Bounds;
        Assert.Equal(inside, frame.Right >= bar.Right + 8); Assert.True(frame.Right < Lane(prepared, "D"));
        // The bar also starts and ends on the rows where it is written, not below the frame.
        Assert.Equal(inside, frame.Top <= bar.Top && frame.Bottom >= bar.Bottom);
    }

    [Fact]
    public void ALongSelfCaptionBesideTheLastLifelineWrapsInsideTheFrame() {
        var artifact = new SequenceArtifact { Id = "edge", Layout = new SequenceLayoutPolicy(messageAlignment: TextAlignment.Right, fragmentMargin: 24) };
        foreach (var id in new[] { "a", "b", "c", "d", "e" }) artifact.AddParticipant(id, id);
        artifact.AddMessage("e", "e", "Writes a rather long audit record for the bank and waits for its answer").AddBlock(SequenceArtifactBlockKind.Loop, "Audit", 0, 0);
        var prepared = SequencePreparedCompiler.PrepareDefault(artifact); var frame = Region(prepared, "sequence-block", "Audit").Bounds;
        var message = Assert.Single(prepared.Regions, region => region.Role == "sequence-message").Bounds;
        Assert.True(message.Right <= frame.Right, message.Right + " against " + frame.Right);
    }

    [Fact]
    public void ATightlySpacedNoteEndsInsideItsFrame() {
        var parsed = new MermaidParser().ParseSequence(Participants + "opt Audit\nNote over A: Kept\nend\nA->>D: Done"); var artifact = parsed.Document!.ToSequenceArtifact();
        artifact.Layout = new SequenceLayoutPolicy(noteSpacing: 0);
        var prepared = SequencePreparedCompiler.PrepareDefault(artifact); var frame = Region(prepared, "sequence-block", "Audit").Bounds;
        var note = Assert.Single(prepared.Regions, region => region.Role == "sequence-note").Bounds;
        Assert.True(note.Bottom <= frame.Bottom, note.Bottom + " against " + frame.Bottom);
    }

    private static string? Role(XElement node) => (string?)node.Attribute("data-cfx-role");
    private static PreparedVisual Prepare(string source) {
        var parsed = new MermaidParser().ParseSequence(source); Assert.Empty(parsed.Diagnostics);
        return SequencePreparedCompiler.PrepareDefault(parsed.Document!.ToSequenceArtifact());
    }
    private static VisualSemanticRegion Region(PreparedVisual prepared, string role, string label) =>
        Assert.Single(prepared.Regions, region => region.Role == role && region.Label == label);
    private static double Lane(PreparedVisual prepared, string id) {
        var bounds = prepared.Regions.First(region => region.Role == "sequence-participant" && region.Label == id).Bounds; return bounds.Left + bounds.Width / 2;
    }
}
