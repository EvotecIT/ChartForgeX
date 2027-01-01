using System.Xml.Linq;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Protects the native sequence family and its portable prepared geometry.</summary>
public sealed class PreparedSequenceTests {
    private static VisualRenderContext Context(double width = 960, double height = 900, ThemeMode mode = ThemeMode.Light) =>
        new(new VisualLayoutOptions(new VisualSize(width, height)), themeMode: mode, frame: new VisualFrame(showLegend: false));

    [Theory]
    [InlineData(SequenceArtifactParticipantKind.Participant)]
    [InlineData(SequenceArtifactParticipantKind.Actor)]
    [InlineData(SequenceArtifactParticipantKind.Boundary)]
    [InlineData(SequenceArtifactParticipantKind.Control)]
    [InlineData(SequenceArtifactParticipantKind.Entity)]
    [InlineData(SequenceArtifactParticipantKind.Database)]
    [InlineData(SequenceArtifactParticipantKind.Collections)]
    [InlineData(SequenceArtifactParticipantKind.Queue)]
    public void ParticipantNotationRetainsIdentityAndPreparedBounds(SequenceArtifactParticipantKind kind) {
        var model = new SequenceArtifact("symbols").Participant("source", "A measured\nparticipant", kind);
        var prepared = model.Prepare(Context(480, 320));
        var envelope = prepared.ToArtifact("symbols", VisualArtifactKind.Sequence).ToInterchangeEnvelope();
        var node = Assert.Single(envelope.Nodes);
        var region = Assert.Single(prepared.Regions, r => r.Role == "sequence-participant");
        Assert.Equal("source", node.Id);
        Assert.Equal(kind, node.Sequence!.Kind);
        Assert.Equal(region.Bounds.X, node.X); Assert.Equal(region.Bounds.Y, node.Y);
        Assert.Equal(region.Bounds.Width, node.Width); Assert.Equal(region.Bounds.Height, node.Height);
        var xml = XDocument.Parse(prepared.ToSvg());
        Assert.Contains(xml.Descendants(), e => (string?)e.Attribute("data-cfx-role") == (kind == SequenceArtifactParticipantKind.Participant ? "sequence-participant-box" : "sequence-notation"));
        Assert.Equal(480, prepared.ToRgbaImage(new VisualRenderOptions(supersampling: 1)).Width);
    }

    [Theory]
    [InlineData("primary")]
    [InlineData("PRIMARY")]
    [InlineData("PrImArY")]
    public void PrimaryBranchTokensAreCaseInsensitiveAndDoNotRepeatBlockCaption(string branchKind) {
        var model = new SequenceArtifact("primary-case")
            .Participant("source", "Source").Participant("target", "Target")
            .Message("source", "target", "Request")
            .Block(SequenceArtifactBlockKind.Alt, "Success", 0, 1)
            .Branch(SequenceArtifactBlockKind.Alt, branchKind, "Success", 0, 1);

        var labels = XDocument.Parse(model.Prepare(Context()).ToSvg()).Descendants()
            .Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
        Assert.Contains(labels, label => label.Contains("Success", StringComparison.Ordinal));
        Assert.DoesNotContain(labels, label => label.Contains("primary", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, labels.Count(label => label.Contains("Success", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(SequenceArtifactMessageKind.Call, "sequence-call-arrow")]
    [InlineData(SequenceArtifactMessageKind.Return, "sequence-return-arrow")]
    [InlineData(SequenceArtifactMessageKind.Async, "sequence-async-arrow")]
    [InlineData(SequenceArtifactMessageKind.Event, "sequence-event-arrow")]
    public void SelfAndOrdinaryMessagesRetainFullNativeRoutes(SequenceArtifactMessageKind kind, string arrowRole) {
        var model = new SequenceArtifact("arrows").Participant("a").Participant("b")
            .Message("a", "b", "outbound", kind: kind)
            .Message("b", "b", "self message", SequenceArtifactMessageLineStyle.Dashed, kind);
        var prepared = model.Prepare(Context());
        var envelope = prepared.ToArtifact("arrows", VisualArtifactKind.Sequence).ToInterchangeEnvelope();
        Assert.Equal(2, envelope.Edges[0].ResolvedRoute.Count);
        var loop = envelope.Edges[1].ResolvedRoute;
        Assert.Equal(4, loop.Count);
        Assert.Equal(loop[0].X, loop[3].X); Assert.True(loop[3].Y > loop[0].Y);
        Assert.True(loop[1].X > loop[0].X); Assert.Equal(loop[1].X, loop[2].X);
        var xml = XDocument.Parse(prepared.ToSvg());
        Assert.Contains(xml.Descendants(), e => (string?)e.Attribute("data-cfx-role") == arrowRole);
        Assert.Contains(xml.Descendants(), e => (string?)e.Attribute("data-cfx-role") == "sequence-message-line" && e.Attribute("stroke-dasharray") != null);
        Assert.Equal(kind, envelope.Edges[1].Sequence!.Kind);
        Assert.All(envelope.Edges, edge => {
            Assert.True(edge.ResolvedLabelBounds.HasValue);
            var bounds = edge.ResolvedLabelBounds.Value;
            Assert.True(bounds.Width > 0); Assert.True(bounds.Height > 0);
            Assert.True(bounds.Bottom < edge.ResolvedRoute[0].Y);
        });
        var labels = xml.Descendants().Where(e => (string?)e.Attribute("data-cfx-role") == "sequence-message")
            .Select(e => e.Descendants().Single(t => t.Name.LocalName == "text")).ToArray();
        for (int i = 0; i < labels.Length; i++) {
            var expectedX = envelope.Edges[i].ResolvedLabelBounds!.Value.X;
            var svgX = double.Parse((string)labels[i].Attribute("x")!, System.Globalization.CultureInfo.InvariantCulture);
            // SVG coordinates round to 0.001 logical pixels.
            Assert.InRange(Math.Abs(expectedX - svgX), 0, .000500001);
        }
    }

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void NestedFragmentsNotesAndActivationsHaveDisjointMeasuredRows(ThemeMode mode) {
        var model = new SequenceArtifact("fragments").Title("Shared frame")
            .Participant("client", "Client", SequenceArtifactParticipantKind.Actor)
            .Participant("server", "Server", SequenceArtifactParticipantKind.Control)
            .Message("client", "server", "Request a long description that must wrap within the lane")
            .Message("server", "server", "Internal work")
            .Message("server", "client", "Reply", SequenceArtifactMessageLineStyle.Dashed, SequenceArtifactMessageKind.Return)
            .Block(SequenceArtifactBlockKind.Alt, "Outcome", 0, 2)
            .Block(SequenceArtifactBlockKind.Loop, "Retry", 1, 1, depth: 1)
            .Branch(SequenceArtifactBlockKind.Alt, "Primary", "Success", 0, 1)
            .Branch(SequenceArtifactBlockKind.Alt, "Else", "Failure", 2, 2)
            .Activation("server", true, 0).Activation("server", true, 1)
            .Activation("server", false, 2).Activation("server", false, 3)
            .Note(SequenceArtifactNotePlacement.LeftOf, new[] { "client" }, "Before\nrequest")
            .Note(SequenceArtifactNotePlacement.Over, new[] { "client", "server" }, "After processing");
        model.Notes[0].StepIndex = 0; model.Notes[1].StepIndex = 2;
        var prepared = model.Prepare(Context(960, 1100, mode));
        var messages = prepared.Regions.Where(r => r.Role == "sequence-message").ToArray();
        Assert.True(messages[0].Bounds.Bottom < messages[1].Bounds.Top);
        Assert.True(messages[1].Bounds.Bottom < messages[2].Bounds.Top);
        Assert.Equal(2, prepared.Regions.Count(r => r.Role == "sequence-note"));
        Assert.Equal(2, prepared.Regions.Count(r => r.Role == "sequence-block"));
        Assert.Equal(2, prepared.Regions.Count(r => r.Role == "sequence-branch"));
        var captions = prepared.Scene.Nodes.OfType<VisualSceneText>().SelectMany(t => t.Text.Lines).Select(l => l.Text).ToArray();
        Assert.Contains(captions, text => text.Contains("Success"));
        Assert.DoesNotContain(captions, text => text.Contains("primary", StringComparison.OrdinalIgnoreCase));
        var bars = prepared.Regions.Where(r => r.Role == "sequence-activation" && r.Bounds.Height > 4).OrderBy(r => r.Bounds.Y).ToArray();
        Assert.Equal(2, bars.Length); Assert.True(bars[1].Bounds.X > bars[0].Bounds.X);
        var envelope = prepared.ToArtifact("fragments", VisualArtifactKind.Sequence).ToInterchangeEnvelope();
        Assert.All(envelope.Annotations, a => Assert.True(a.Extensions.ContainsKey("chartforgex.bounds.x")));
        Assert.Contains(envelope.Annotations, a => a.Sequence?.Depth == 1 && a.Sequence.BlockKind == SequenceArtifactBlockKind.Loop);
        Assert.NotEmpty(prepared.ToPng(new VisualRenderOptions(supersampling: 1)));
    }

    [Theory]
    [InlineData("5", "15")]
    [InlineData("0.5", "10.5")]
    public void PreparedSceneAndSemanticSnapshotDetachFromEverySequenceCollection(string increment, string secondNumber) {
        var model = new SequenceArtifact("snapshot").Participant("a", "Original participant").Participant("b")
            .Message("a", "b", "Original message").Message("b", "a", "Return")
            .Activation("b", true, 0).Activation("b", false, 1)
            .Note(SequenceArtifactNotePlacement.RightOf, new[] { "b" }, "Original note")
            .Block(SequenceArtifactBlockKind.Opt, "Original block", 0, 1)
            .Branch(SequenceArtifactBlockKind.Opt, "Primary", "Original branch", 0, 1);
        model.Notes[0].StepIndex = 0;
        model.Participants[0].Href = "https://example.com/details?a=1&b=2";
        model.Metadata["mermaid.autonumber"] = "true"; model.Metadata["mermaid.autonumber.start"] = "10"; model.Metadata["mermaid.autonumber.increment"] = increment;
        var prepared = model.Prepare(Context());
        var artifact = prepared.ToArtifact("snapshot", VisualArtifactKind.Sequence);
        string svg = prepared.ToSvg(), json = artifact.ToInterchangeJson(); byte[] png = prepared.ToPng(new VisualRenderOptions(supersampling: 1));
        model.Participants[0].Label = "Changed"; model.Participants[0].Href = "https://example.com/changed";
        model.Messages[0].Text = "Changed"; model.Messages[0].Metadata["new"] = "changed";
        model.Notes[0].Text = "Changed"; model.Notes[0].ParticipantIds.Clear(); model.Activations[0].Active = false;
        model.Blocks[0].Text = "Changed"; model.Branches[0].Text = "Changed"; model.Metadata.Clear();
        Assert.Equal(svg, prepared.ToSvg()); Assert.Equal(json, artifact.ToInterchangeJson());
        Assert.Equal(png, prepared.ToPng(new VisualRenderOptions(supersampling: 1)));
        var xml = XDocument.Parse(svg);
        Assert.Contains(xml.Descendants(), e => e.Name.LocalName == "a" && (string?)e.Attribute("href") == "https://example.com/details?a=1&b=2");
        Assert.Contains("10. Original message", string.Concat(xml.Descendants().Where(e => e.Name.LocalName == "text").Select(e => e.Value)));
        Assert.Contains(secondNumber + ". Return", string.Concat(xml.Descendants().Where(e => e.Name.LocalName == "text").Select(e => e.Value)));
        var firstRead = artifact.ToInterchangeEnvelope(); firstRead.Edges[0].ResolvedRoute[0].X = -1;
        Assert.True(artifact.ToInterchangeEnvelope().Edges[0].ResolvedRoute[0].X >= 0);
    }

    [Fact]
    public void InvalidReferencesActivationBalanceAndInsufficientViewportFailExplicitly() {
        var unmatched = new SequenceArtifact("invalid").Participant("a").Activation("a", false, 0);
        Assert.Throws<InvalidOperationException>(() => unmatched.Prepare(Context()));
        var invalid = new SequenceArtifact("invalid").Participant("a").Participant("b").Message("a", "b", "Message");
        invalid.Messages[0].TargetId = "missing";
        Assert.Throws<InvalidOperationException>(() => invalid.Prepare(Context()));
        var crowded = new SequenceArtifact("crowded");
        for (int i = 0; i < 8; i++) crowded.Participant("p" + i);
        Assert.Throws<NotSupportedException>(() => crowded.Prepare(Context(320, 240)));
    }

    [Theory]
    [InlineData("->", "sequence-async-arrow", 0)]
    [InlineData("-)", "sequence-async-arrow", 1)]
    [InlineData("->>", "sequence-call-arrow", 1)]
    [InlineData("--x", "sequence-event-cross", 2)]
    [InlineData("<<->>", "sequence-call-arrow", 2)]
    public void RetainedAdapterOperatorsControlNotationWithoutChangingDomainKind(string notation, string role, int count) {
        var model = new SequenceArtifact("operators").Participant("a").Participant("b").Message("a", "b", "Signal");
        model.Messages[0].Metadata["mermaid.operator"] = notation;
        var prepared = model.Prepare(Context());
        var xml = XDocument.Parse(prepared.ToSvg());
        var roles = xml.Descendants().Select(e => (string?)e.Attribute("data-cfx-role") ?? string.Empty).ToArray();
        Assert.Equal(count, roles.Count(value => value == role));
        // A plain line has no head of any kind, but the line itself is drawn.
        if (count == 0) Assert.DoesNotContain(roles, value => value.EndsWith("-arrow", StringComparison.Ordinal) || value.EndsWith("-cross", StringComparison.Ordinal));
        Assert.Contains("sequence-message-line", roles);
        var message = Assert.Single(prepared.ToArtifact("operators", VisualArtifactKind.Sequence).ToInterchangeEnvelope().Edges);
        Assert.Equal(SequenceArtifactMessageKind.Call, message.Sequence!.Kind);
        Assert.Equal(notation, message.Extensions["mermaid.operator"]);
    }

    [Fact]
    public void PublicExportsUseNativeContentSizingWhileSourceEnvelopeRetainsAuthoredBounds() {
        var model = new SequenceArtifact("public-native").Width(500).Height(240)
            .Participant("a", "Caller", SequenceArtifactParticipantKind.Actor).Participant("b", "Worker");
        for (int i = 0; i < 8; i++) model.Message("a", "b", "Request " + i);
        model.Activation("b", true, 0).Activation("b", false, 7)
            .Block(SequenceArtifactBlockKind.Alt, "Result", 0, 7)
            .Branch(SequenceArtifactBlockKind.Alt, "Else", "Retry", 4, 7);
        var source = model.ToVisualArtifact();
        Assert.Same(model, source.Model);
        Assert.Equal(500, source.NaturalSize!.Value.Width); Assert.Equal(240, source.NaturalSize.Value.Height);
        Assert.Equal(240, source.ToInterchangeEnvelope().Height);
        var xml = XDocument.Parse(model.ToSvg());
        double width = double.Parse((string)xml.Root!.Attribute("width")!, System.Globalization.CultureInfo.InvariantCulture);
        double height = double.Parse((string)xml.Root.Attribute("height")!, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(width >= 500); Assert.True(height > 240);
        Assert.Contains(xml.Descendants(), e => (string?)e.Attribute("data-cfx-role") == "sequence-activation-bar");
        Assert.Contains(xml.Descendants(), e => (string?)e.Attribute("data-cfx-role") == "sequence-branch");
        Assert.Equal(model.ToSvg(), source.ToSvg(new VisualArtifactRenderOptions { EmbedProductFonts = true }));
        var pixels = ChartForgeX.Raster.RasterImageDecoder.Decode(model.ToPng());
        Assert.Equal((int)Math.Ceiling(width), pixels.Width); Assert.Equal((int)Math.Ceiling(height), pixels.Height);
        Assert.Throws<NotSupportedException>(() => model.Prepare(Context(500, 240)));
    }

    [Fact]
    public void NativePlanUsesTheEstablishedNonnegativeOrderedSequenceSpans() {
        var model = new SequenceArtifact("normalized").Participant("a").Participant("b").Message("a", "b", "Call")
            .Note(SequenceArtifactNotePlacement.Over, new[] { "a" }, "Note")
            .Block(SequenceArtifactBlockKind.Opt, "Span", -2, -5);
        model.Notes[0].StepIndex = -3;
        var prepared = model.Prepare(Context());
        var envelope = prepared.ToArtifact("normalized", VisualArtifactKind.Sequence).ToInterchangeEnvelope();
        Assert.All(envelope.Annotations, annotation => Assert.Equal(0, annotation.StartIndex));
        Assert.Equal(0, envelope.Annotations.Single(a => a.Role == VisualArtifactInterchangeAnnotationRole.SequenceBlock).EndIndex);
        Assert.Equal("960", envelope.Extensions["chartforgex.source.width"]);
        Assert.Equal("560", envelope.Extensions["chartforgex.source.height"]);
        Assert.Contains(prepared.Regions, r => r.Role == "sequence-note");
    }

    [Fact]
    public void EmptyFragmentsEndBeforeTheNextMessageAndPlainConnectionsHaveNoArrowhead() {
        var model = new SequenceArtifact("empty").Participant("a").Participant("b").Message("a", "b", "After empty fragment")
            .Block(SequenceArtifactBlockKind.Opt, "No work", 0, 0, isEmpty: true);
        model.Messages[0].Metadata["mermaid.operator"] = "--";
        var prepared = model.Prepare(Context());
        var block = Assert.Single(prepared.Regions, r => r.Role == "sequence-block");
        var message = Assert.Single(prepared.Regions, r => r.Role == "sequence-message");
        Assert.True(block.Bounds.Bottom <= message.Bounds.Top);
        var xml = XDocument.Parse(prepared.ToSvg());
        Assert.DoesNotContain(xml.Descendants(), e => ((string?)e.Attribute("data-cfx-role"))?.EndsWith("-arrow", StringComparison.Ordinal) == true);
        Assert.Contains(xml.Descendants(), e => (string?)e.Attribute("data-cfx-role") == "sequence-message-line");
    }

    [Fact]
    public void CompactCaptionsWrapAtWordBoundariesAndSplitOnlyAWordWiderThanTheLine() {
        var model = new SequenceArtifact("compact-wrap")
            .Participant("a", "Review").Participant("b", "Archive").Participant("c", "Audit")
            .Message("a", "b", "Persist reconciled ledger entries").Message("b", "c", "Well-known checkpoint")
            .Message("b", "a", "Antidisestablishmentarianism")
            .Note(SequenceArtifactNotePlacement.Over, new[] { "a", "b" }, "検索結果を保存しました。次の処理へ進みます");
        var captions = model.Prepare(Context(390, 700)).Scene.Nodes.OfType<VisualSceneText>()
            .Select(text => text.Text.Lines.Select(line => line.Text).ToArray()).ToArray();
        string[] Wrapped(string source) {
            var lines = Assert.Single(captions, item => string.Concat(item).Replace(" ", string.Empty) == source.Replace(" ", string.Empty));
            Assert.True(lines.Length > 1, source + " should wrap in a compact lane.");
            return lines;
        }

        foreach (var source in new[] { "Persist reconciled ledger entries", "Well-known checkpoint" }) {
            var words = source.Split(' ').SelectMany(word => new[] { word, word.Split('-')[0] + "-" }.Concat(word.Split('-').Skip(1))).ToHashSet();
            Assert.All(Wrapped(source), line => Assert.All(line.Split(' '), token => Assert.Contains(token, words)));
        }
        Assert.All(Wrapped("Antidisestablishmentarianism"), line => Assert.NotEmpty(line));
        Assert.All(Wrapped("検索結果を保存しました。次の処理へ進みます").Skip(1), line => Assert.DoesNotMatch("^[。、ー]", line));
    }
}
