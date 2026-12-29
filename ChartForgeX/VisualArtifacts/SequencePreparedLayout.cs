using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.VisualArtifacts;

/// <summary>Measured sequence geometry in common-frame coordinates; no export backend participates in layout.</summary>
internal sealed partial class SequencePreparedLayout {
    internal sealed class Item {
        internal string Id = string.Empty;
        internal string Text = string.Empty;
        internal string NumberText = string.Empty;
        internal double NumberWidth;
        internal double NumberBadgeRadius;
        internal ChartRect? NumberBadgeBounds, NumberTextBounds;
        internal double SelfDrop = 24;
        internal double? PresentedLoopX;
        internal SequenceSelfRoutePlan? SelfRoute;
        internal CapturedSequenceRoute? CapturedRoute;
        internal ChartRect Bounds;
        internal ChartRect LabelBounds;
        internal ChartRect? FragmentTabBounds, FragmentTitleBounds;
        internal string FragmentKindText=string.Empty;
        internal int Index;
        internal string? ActivationParticipantId;
        internal bool IsFooter;
        internal SequenceParticipantBandAllocation? BandAllocation;
        internal double X1, X2, Y;
        internal double? ClosingY;
        internal double Following;

        /// <summary>Moves a message laid out from zero to its place in the diagram and returns where its drawing ends.</summary>
        internal double MoveDown(double y) {
            ChartRect Down(ChartRect rect) => new(rect.X, rect.Y + y, rect.Width, rect.Height);
            Bounds = Down(Bounds); LabelBounds = Down(LabelBounds); Y += y;
            if (NumberBadgeBounds is ChartRect badge) NumberBadgeBounds = Down(badge);
            if (NumberTextBounds is ChartRect number) NumberTextBounds = Down(number);
            CapturedRoute = SelfRoute?.Capture(X1, X2, Y, PresentedLoopX);
            return y + Following;
        }
    }
    internal readonly List<Item> Participants = new(), Messages = new(), Notes = new(), Blocks = new(), Branches = new(), Activations = new(), ParticipantGroups = new(), ParticipantFooters = new();
    internal readonly Dictionary<string, double> Lanes = new(StringComparer.Ordinal);
    internal double[] Steps = Array.Empty<double>(), Ends = Array.Empty<double>();
    internal double LifelineTop, Bottom, BodyBottom;
    internal double FontSize;
    internal SequencePreparedPresentation Presentation = null!;

    internal static SequencePreparedLayout Calculate(SequenceArtifact model, VisualArtifactInterchangeEnvelope semantics,
        VisualSceneBuilder builder, VisualRenderContext context, ChartRect plot, bool allowHeightOverflow = false) {
        var layout = new SequencePreparedLayout { FontSize = context.Theme.Typography.DataLabelSize, Presentation = new SequencePreparedPresentation(model, context) };
        double size = layout.FontSize, gap = Math.Max(10, context.Theme.Spacing), stroke = Math.Max(2, context.Theme.SeriesStrokeWidth);
        var policy = layout.Presentation.Layout;
        double minimumLabelWidth = layout.Presentation.MinimumLabelWidth(model, builder, size), noteWidth = layout.Presentation.NoteWidth(minimumLabelWidth);
        double participantSpacing = policy?.ParticipantSpacing ?? 12, wrapSides = layout.Presentation.WrapSides;
        double fragmentMargin = policy?.FragmentMargin ?? gap, nestingMargin = policy?.FragmentMargin ?? 10;
        double noteSpacing = policy?.NoteSpacing ?? gap;
        double nesting = Math.Max(model.Blocks.Select(b => b.Depth).DefaultIfEmpty(0).Max(), model.Branches.Select(b => b.Depth).DefaultIfEmpty(0).Max());
        double inset = fragmentMargin + nesting * nestingMargin + stroke + (model.Notes.Any(n => n.Placement == SequenceArtifactNotePlacement.Over) ? 32 : 0);
        double leftNote = model.Notes.Any(n => n.Placement == SequenceArtifactNotePlacement.LeftOf) ? noteWidth + noteSpacing : 0;
        double rightNote = model.Notes.Any(n => n.Placement == SequenceArtifactNotePlacement.RightOf) ? noteWidth + noteSpacing : 0;
        bool self = model.Messages.Any(m => m.SourceId == m.TargetId);
        double left = plot.X + inset + leftNote, right = plot.Right - inset - rightNote - (self ? layout.Presentation.SelfMessageReserve(model, minimumLabelWidth) : 0);
        var visible = layout.Presentation.VisibleParticipantIndices;
        double laneWidth = (right - left) / Math.Max(1, visible.Count);
        if (laneWidth < 64) throw new NotSupportedException("Prepared sequence participant lanes require a wider common viewport.");
        double boxWidth = Math.Min(Math.Max(policy?.ParticipantMinimumWidth ?? 160, minimumLabelWidth + wrapSides * 2), laneWidth - participantSpacing), top = plot.Y + gap + stroke, participantHeight = 0;
        double groupsTop = top;
        top += layout.MeasureParticipantGroups(model, semantics, builder, laneWidth, left, top, size);
        for (int column = 0; column < visible.Count; column++) {
            var i = visible[column]; var participant = model.Participants[i];
            var participantWidth = Math.Max(boxWidth, participant.MinimumWidth ?? 0);
            if (participantWidth > laneWidth - participantSpacing + 1e-8 || policy?.ParticipantMinimumWidth > participantWidth + 1e-8) throw new NotSupportedException("The explicit context cannot fit the authored participant minimum width.");
            var card = participant.Card != null && participant.Kind == SequenceArtifactParticipantKind.Participant;
            var textWidth = card ? Math.Max(24, participantWidth - SequencePreparedCompiler.CardTextLeft - SequencePreparedCompiler.CardTextRight) : participantWidth - wrapSides * 2;
            string text = layout.Presentation.Wrap(ParticipantCaption(participant), textWidth, builder, SequenceTextRole.Participant, size);
            var stereotypeHeight=string.IsNullOrEmpty(participant.Stereotype) ? 0 : layout.Presentation.Measure(layout.Presentation.Wrap("«"+participant.Stereotype+"»", participantWidth-wrapSides*2, builder, SequenceTextRole.Participant, size, .85), builder, SequenceTextRole.Participant, size, .85).Height+4;
            double iconHeight = participant.Kind == SequenceArtifactParticipantKind.Participant ? 0 : 44;
            double height = policy?.ParticipantBands is {} bands
                ? Math.Max(policy.ParticipantMinimumHeight??38,bands.StackHeight(layout.Presentation.Measure(text,builder,SequenceTextRole.Participant,size).Height+stereotypeHeight))
                : Math.Max(policy?.ParticipantMinimumHeight ?? 38, layout.Presentation.Measure(text, builder, SequenceTextRole.Participant, size).Height + 16 + iconHeight + stereotypeHeight);
            if (card && policy?.ParticipantBands == null) {
                var subtitle = string.IsNullOrWhiteSpace(participant.Card!.Subtitle) ? 0
                    : layout.Presentation.Measure(layout.Presentation.Wrap(participant.Card.Subtitle!.Trim(), textWidth, builder, SequenceTextRole.Participant, size, SequencePreparedCompiler.CardSubtitleRatio), builder, SequenceTextRole.Participant, size, SequencePreparedCompiler.CardSubtitleRatio).Height + 2;
                height = Math.Max(Math.Max(policy?.ParticipantMinimumHeight ?? 38, 48), layout.Presentation.Measure(text, builder, SequenceTextRole.Participant, size).Height + subtitle + 18);
            }
            participantHeight = Math.Max(participantHeight, height);
            double x = left + laneWidth * (column + 0.5);
            layout.Lanes.Add(participant.Id, x);
            layout.Participants.Add(new Item { Id = semantics.Nodes[i].Id, Index = i, Text = text, Bounds = new ChartRect(x - participantWidth / 2, top, participantWidth, height) });
        }
        layout.LifelineTop = top + participantHeight;
        foreach (var participant in layout.Participants) participant.Bounds = new ChartRect(participant.Bounds.X, top, participant.Bounds.Width, participantHeight);
        var births = layout.Participants.Where(item => model.Participants[item.Index].CreatedAtMessageIndex.HasValue)
            .ToLookup(item => model.Participants[item.Index].CreatedAtMessageIndex!.Value);
        int count = model.Messages.Count;
        foreach (var note in model.Notes) count = Math.Max(count, Step(note.StepIndex) + 1);
        foreach (var activation in model.Activations) count = Math.Max(count, Step(activation.StepIndex) + 1);
        foreach (var block in model.Blocks) count = Math.Max(count, End(block.StartStepIndex, block.EndStepIndex) + 1);
        foreach (var branch in model.Branches) count = Math.Max(count, End(branch.StartStepIndex, branch.EndStepIndex) + 1);
        count = Math.Max(1, count);
        layout.Steps = new double[count]; layout.Ends = new double[count];
        layout.MeasureMenus(model, builder, laneWidth, participantSpacing, size);
        layout.PlanActivations(model, laneWidth);
        layout.PlanMessages(model, semantics, builder, plot, fragmentMargin, nestingMargin, laneWidth, minimumLabelWidth);
        layout.PlaceMessagesAcross(model, builder);
        layout.MeasureFragmentSpans(model, builder, plot, size, gap, noteWidth, boxWidth, minimumLabelWidth);
        double y = layout.LifelineTop + layout.MenuSpace(model, null) + gap * 2;
        for (int step = 0; step < count; step++) {
            layout.PlaceAnnotations(model, semantics, builder, plot, step, size, gap, noteWidth, boxWidth, ref y);
            layout.Steps[step] = y;
            if (step < model.Messages.Count) {
                foreach (var participant in births[step])
                    participant.Bounds = new ChartRect(participant.Bounds.X, y, participant.Bounds.Width, participant.Bounds.Height);
                if (births[step].Any()) y += participantHeight + layout.MenuSpace(model, step) + gap;
                y = layout.Messages[step].MoveDown(y) + (policy?.MessageSpacing ?? gap);
            } else y += gap * 2;
            layout.RecordFragmentContent(y);
            layout.Ends[step] = y;
            int ending = model.Blocks.Count(b => !b.IsEmpty && End(b.StartStepIndex, b.EndStepIndex) == step);
            y += ending * 8;
        }
        layout.PlaceAnnotations(model, semantics, builder, plot, count, size, gap, noteWidth, boxWidth, ref y);
        layout.BodyBottom = layout.Bottom = y + gap;
        foreach (var item in layout.ParticipantGroups) item.Bounds = new ChartRect(item.Bounds.X, groupsTop, item.Bounds.Width, layout.Bottom - groupsTop);
        foreach (var item in layout.Blocks) {
            var block = model.Blocks[item.Index];
            double bottom = item.ClosingY ?? (block.IsEmpty ? item.Bounds.Y + item.Y + gap : layout.Ends[End(block.StartStepIndex, block.EndStepIndex)] + 4);
            item.Bounds = new ChartRect(item.Bounds.X, item.Bounds.Y, item.Bounds.Width, bottom - item.Bounds.Y);
        }
        foreach (var item in layout.Branches) {
            var branch = model.Branches[item.Index];
            double bottom = item.ClosingY ?? (branch.IsEmpty ? item.Bounds.Y + item.Y + gap : layout.Ends[End(branch.StartStepIndex, branch.EndStepIndex)]);
            item.Bounds = new ChartRect(item.Bounds.X, item.Bounds.Y, item.Bounds.Width, Math.Max(item.Y, bottom - item.Bounds.Y));
        }
        if (layout.Bottom > plot.Bottom - stroke && !allowHeightOverflow) throw new NotSupportedException("Prepared sequence requires at least " + (layout.Bottom - plot.Y + gap).ToString("0.##", CultureInfo.InvariantCulture) + " logical content pixels of height; enlarge the common viewport.");
        if (allowHeightOverflow) plot = new ChartRect(plot.X, plot.Y, plot.Width, Math.Max(plot.Height, layout.Bottom - plot.Y + stroke));
        foreach (var item in layout.Participants.Concat(layout.Messages).Concat(layout.Notes).Concat(layout.Blocks).Concat(layout.Branches).Concat(layout.ParticipantGroups))
            VisualDiagramPrimitives.RequireInside(item.Bounds, plot, item.Id);
        foreach (var menu in layout.Menus) VisualDiagramPrimitives.RequireInside(menu.Bounds, plot, menu.Owner.Id);
        layout.LayoutActivations(model, semantics);
        if (layout.Presentation.MirrorsParticipants) {
            layout.PlaceParticipantFooters(model, gap);
            if (layout.Bottom > plot.Bottom - stroke && !allowHeightOverflow)
                throw new NotSupportedException("Mirrored sequence participants require a taller explicit native viewport.");
            if (allowHeightOverflow) plot = new ChartRect(plot.X, plot.Y, plot.Width, Math.Max(plot.Height, layout.Bottom - plot.Y + stroke));
            foreach (var item in layout.ParticipantFooters) VisualDiagramPrimitives.RequireInside(item.Bounds, plot, item.Id);
            foreach (var item in layout.ParticipantGroups) item.Bounds = new ChartRect(item.Bounds.X, groupsTop, item.Bounds.Width, layout.Bottom - groupsTop);
        }
        layout.CaptureParticipantBands(model,builder);
        foreach (var item in layout.Activations) VisualDiagramPrimitives.RequireInside(item.Bounds, plot, item.Id);
        return layout;
    }

    private static string Annotation(VisualArtifactInterchangeEnvelope envelope, VisualArtifactInterchangeAnnotationRole role, int index) =>
        envelope.Annotations.Where(a => a.Role == role).ElementAt(index).Id;

    private static int Step(int index) => Math.Max(0, index);
    private static int End(int start, int end) => Math.Max(Step(start), end);

    internal static string Number(SequenceArtifact model, int index) {
        var message = model.Messages[index];
        if (message.Metadata.TryGetValue("mermaid.autonumber.visible", out var visible)) {
            if (visible == "false") return string.Empty;
            if (visible != "true" || !message.Metadata.TryGetValue("mermaid.autonumber.value", out var text)
                || !decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                throw new NotSupportedException("Sequence occurrence numbering requires a finite decimal value and boolean visibility.");
            return value.ToString("0.############################", CultureInfo.InvariantCulture) + ". ";
        }
        if (!model.Metadata.TryGetValue("mermaid.autonumber", out var enabled) || enabled != "true") return string.Empty;
        decimal start = 1, increment = 1;
        if (model.Metadata.TryGetValue("mermaid.autonumber.start", out var startText) && !decimal.TryParse(startText, NumberStyles.Float, CultureInfo.InvariantCulture, out start))
            throw new NotSupportedException("Sequence autonumber start must be a finite decimal number.");
        if (model.Metadata.TryGetValue("mermaid.autonumber.increment", out var incrementText) && !decimal.TryParse(incrementText, NumberStyles.Float, CultureInfo.InvariantCulture, out increment))
            throw new NotSupportedException("Sequence autonumber increment must be a finite decimal number.");
        return checked(start + index * increment).ToString("0.############################", CultureInfo.InvariantCulture) + ". ";
    }

    internal static string Wrap(string text, double width, VisualSceneBuilder builder, double size) => WrapCore(text, width, builder, size, null, true);
    internal static string Wrap(string text, double width, VisualSceneBuilder builder, ChartForgeX.Typography.TextStyle style, bool wrap) =>
        WrapCore(text, width, builder, style.EffectiveFontSize, style, wrap);

    private const double GlyphFitTolerance = 1e-6;

    private static string WrapCore(string text, double width, VisualSceneBuilder builder, double size, ChartForgeX.Typography.TextStyle? style, bool wrap) {
        var lines = new List<string>();
        foreach (string paragraph in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')) {
            if (!wrap) {
                if (Measure(paragraph) > width + 1e-8) throw new NotSupportedException("An unwrapped sequence line exceeds the explicit native allocation; enlarge its viewport or minima.");
                lines.Add(paragraph); continue;
            }
            // Break at word boundaries; only a run wider than the whole line falls back to text elements. Spaces at a
            // break hang past the line end, so they are neither measured nor painted.
            string line = string.Empty; var broke = false;
            foreach (var run in TextLineBreak.Runs(paragraph)) {
                if (Fits(line + run)) { line += run; continue; }
                if (line.Length > 0) { lines.Add(Hang(line)); line = string.Empty; broke = true; }
                if (Fits(run)) { line = run; continue; }
                var elements = StringInfo.GetTextElementEnumerator(run);
                while (elements.MoveNext()) {
                    string element = elements.GetTextElement();
                    // The lane is the widest glyph plus padding minus padding; compare with a sub-pixel tolerance so the
                    // glyph that sized it still fits after the arithmetic loses a few ulps.
                    if (!TextLineBreak.IsBreakingSpace(element) && !Fits(line + element) && line.Length > 0) { lines.Add(Hang(line)); line = string.Empty; broke = true; }
                    if (!Fits(element)) throw new NotSupportedException("A sequence text glyph exceeds the available lane width.");
                    line += element;
                }
            }
            lines.Add(broke ? Hang(line) : line);
        }
        return string.Join("\n", lines);
        bool Fits(string value) => Measure(Hang(value)) <= width + GlyphFitTolerance;
        double Measure(string value) => style == null ? builder.MeasureText(value, size).Width : builder.MeasureText(value, style).Width;
    }

    private static string Hang(string line) {
        var length = line.Length;
        while (length > 0 && TextLineBreak.IsBreakingSpace(line[length - 1].ToString())) length--;
        return line.Substring(0, length);
    }
}
