using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Typography;

namespace ChartForgeX.VisualArtifacts;

internal sealed partial class SequencePreparedLayout {
    // Something a fragment has to surround: a note, a nested fragment or a reference. Messages are read from their steps.
    private readonly struct SpanOccurrence {
        internal SpanOccurrence(long? order, double left, double right) { Order = order; Left = left; Right = right; }
        internal long? Order { get; }
        internal double Left { get; }
        internal double Right { get; }
    }

    private ChartRect[] _blockSpans = Array.Empty<ChartRect>();
    private int[] _branchOwners = Array.Empty<int>();

    /// <summary>
    /// Settles how wide each fragment is before its captions wrap: it reaches past the lifelines, notes and nested fragments
    /// it holds, is never narrower than a readable caption, and never leaves the room its depth has in the diagram.
    /// </summary>
    private void MeasureFragmentSpans(SequenceArtifact model, VisualSceneBuilder builder, ChartRect plot, double size, double gap,
        double noteWidth, double boxWidth, double laneWidth, double minimumLabelWidth) {
        _blockSpans = new ChartRect[model.Blocks.Count];
        _branchOwners = model.Branches.Select(branch => BranchOwner(model, branch)).ToArray();
        if (model.Blocks.Count == 0) return;
        var activated = ActivationDepths(model);
        var margin = Presentation.Layout?.FragmentMargin ?? gap;
        var nestingMargin = Presentation.Layout?.FragmentMargin ?? 10;
        var clearance = Math.Max(8, margin);
        var branches = Enumerable.Range(0, model.Branches.Count).ToLookup(index => _branchOwners[index]);
        var occurrences = new Dictionary<int, List<SpanOccurrence>>();
        foreach (var note in model.Notes) {
            var (x, width) = NoteSpan(note, noteWidth, boxWidth, gap);
            Occur(occurrences, Step(note.StepIndex), new SpanOccurrence(note.SourceOrder, x - clearance, x + width + clearance));
        }
        foreach (var depth in Enumerable.Range(0, model.Blocks.Count).GroupBy(index => model.Blocks[index].Depth).OrderByDescending(group => group.Key)) {
            foreach (var index in depth) {
                var block = model.Blocks[index];
                var room = FragmentRoom(plot, margin, nestingMargin, block.Depth);
                double left = double.PositiveInfinity, right = double.NegativeInfinity;
                if (IsInstant(block.Kind)) {
                    var participants = block.Kind == SequenceArtifactBlockKind.Reference ? block.ParticipantIds : (IReadOnlyList<string>)Array.Empty<string>();
                    foreach (var item in Participants.Where(item => participants.Contains(model.Participants[item.Index].Id))) {
                        left = Math.Min(left, item.Bounds.Left); right = Math.Max(right, item.Bounds.Right);
                    }
                } else {
                    if (!block.IsEmpty)
                        for (var step = Step(block.StartStepIndex); step <= End(block.StartStepIndex, block.EndStepIndex) && step < model.Messages.Count; step++)
                            IncludeMessage(model, builder, activated, step, size, laneWidth, minimumLabelWidth, clearance, ref left, ref right);
                    var last = End(block.StartStepIndex, block.EndStepIndex);
                    for (var step = Step(block.StartStepIndex); step <= last + 1; step++) {
                        if (!occurrences.TryGetValue(step, out var found)) continue;
                        foreach (var occurrence in found) {
                            var ordered = occurrence.Order.HasValue && block.SourceOrder.HasValue && block.EndSourceOrder.HasValue;
                            if (ordered ? occurrence.Order < block.SourceOrder || occurrence.Order > block.EndSourceOrder : step > last) continue;
                            left = Math.Min(left, occurrence.Left); right = Math.Max(right, occurrence.Right);
                        }
                    }
                }
                if (left > right) { left = room.Left; right = room.Right; }
                left = Math.Max(room.Left, left); right = Math.Min(room.Right, right);
                if (!IsInstant(block.Kind)) {
                    var shortfall = CaptionMinimum(model, block, branches[index], builder, size, Math.Max(160, minimumLabelWidth)) - (right - left);
                    if (shortfall > 0) {
                        var grown = Math.Min(shortfall, room.Right - right);
                        right += grown; left = Math.Max(room.Left, left - (shortfall - grown));
                    }
                }
                _blockSpans[index] = new ChartRect(left, 0, right - left, 0);
            }
            foreach (var index in depth)
                Occur(occurrences, Step(model.Blocks[index].StartStepIndex), new SpanOccurrence(model.Blocks[index].SourceOrder,
                    _blockSpans[index].Left - nestingMargin, _blockSpans[index].Right + nestingMargin));
        }
    }

    private void IncludeMessage(SequenceArtifact model, VisualSceneBuilder builder, Dictionary<string, int> activated, int step, double size, double laneWidth,
        double minimumLabelWidth, double clearance, ref double left, ref double right) {
        var message = model.Messages[step];
        double from = Lanes[message.SourceId], to = Lanes[message.TargetId];
        // The clearance starts at the edge of an activation bar, or the frame would hug it. Nested bars step to the right.
        var half = (Presentation.Layout?.ActivationWidth ?? 10) / 2;
        int Depth(string id) => activated.TryGetValue(id, out var depth) ? depth : 0;
        left = Math.Min(left, Math.Min(from - half * Math.Min(1, Depth(message.SourceId)), to - half * Math.Min(1, Depth(message.TargetId))) - clearance);
        right = Math.Max(right, Math.Max(from + half * Depth(message.SourceId), to + half * Depth(message.TargetId)) + clearance);
        // A participant that starts or ends here draws its whole header inside the fragment.
        var ending = 0d;
        foreach (var item in Participants) {
            var participant = model.Participants[item.Index];
            if (participant.CreatedAtMessageIndex != step && participant.DestroyedAtMessageIndex != step) continue;
            left = Math.Min(left, item.Bounds.Left - clearance); right = Math.Max(right, item.Bounds.Right + clearance);
            if (participant.DestroyedAtMessageIndex == step && Presentation.MirrorsParticipants) ending = item.Bounds.Width / 2;
        }
        if (message.SourceId != message.TargetId) return;
        // The loop is as wide as its own header asks, which an authored minimum width can make wider than the others.
        var boxWidth = Participants.First(item => model.Participants[item.Index].Id == message.SourceId).Bounds.Width;
        var number = Presentation.Measure(Number(model, step), builder, SequenceTextRole.Number, size).Width;
        var badge = Presentation.UsesNumberBadges && number > 0
            ? Presentation.BadgeRadius(SequencePreparedPresentation.NumberLabel(Number(model, step)), builder) * 2 + Presentation.BadgeClearance * 2 + Presentation.WrapSides : 0;
        var available = Math.Min(laneWidth - 8, Math.Max(160, minimumLabelWidth));
        var caption = Math.Min(available, Presentation.Measure(message.Text, builder, SequenceTextRole.Message, size).Width + number);
        var reach = SequenceSelfRoutePlan.Create(Presentation.Layout, boxWidth, caption, null).Reach;
        // An aligned caption moves inside the slot the message reserves beside its lifeline.
        var slack = Math.Max(0, available - caption);
        var shift = Presentation.Layout?.MessageAlignment switch { TextAlignment.Center => slack / 2, TextAlignment.Right => slack, _ => 0 };
        left = Math.Min(left, from - boxWidth / 2);
        right = Math.Max(right, from + Math.Max(boxWidth / 2, ending + badge + Math.Max(reach, 8 + shift + caption) + clearance));
    }

    /// <summary>The most activations each participant has open at once, in the order <c>LayoutActivations</c> opens and closes them.</summary>
    private static Dictionary<string, int> ActivationDepths(SequenceArtifact model) {
        var open = new Dictionary<string, int>(StringComparer.Ordinal); var deepest = new Dictionary<string, int>(StringComparer.Ordinal);
        var changes = model.Activations.ToLookup(item => Step(item.StepIndex));
        var deaths = model.Participants.Where(item => item.DestroyedAtMessageIndex.HasValue).ToLookup(item => item.DestroyedAtMessageIndex!.Value);
        var steps = Math.Max(model.Messages.Count, model.Activations.Select(item => Step(item.StepIndex) + 1).DefaultIfEmpty(0).Max());
        for (var step = 0; step < steps; step++) {
            foreach (var change in changes[step]) Change(change.ParticipantId, change.Active ? 1 : -1);
            if (step >= model.Messages.Count) continue;
            var message = model.Messages[step];
            if (message.ActivatesTarget) Change(message.TargetId, 1);
            if (message.Deactivates) Change(message.SourceId, -1);
            foreach (var participant in deaths[step]) open.Remove(participant.Id);
        }
        return deepest;
        void Change(string id, int by) {
            open.TryGetValue(id, out var depth); open[id] = depth = Math.Max(0, depth + by);
            if (!deepest.TryGetValue(id, out var most) || depth > most) deepest[id] = depth;
        }
    }

    private double CaptionMinimum(SequenceArtifact model, SequenceArtifactBlock block, IEnumerable<int> branches, VisualSceneBuilder builder, double size, double limit) {
        var padding = Presentation.Layout?.FragmentLabelPadding;
        double Text(string value) => value.Length == 0 ? 0 : Math.Ceiling(Presentation.Measure(value, builder, SequenceTextRole.Fragment, size).Width) + 1;
        var needed = 0d;
        if (block.Kind != SequenceArtifactBlockKind.Rect || !block.BackgroundColor.HasValue) {
            var keyword = FragmentKeyword(block);
            var tabbed = Presentation.Layout?.FragmentTabMinimumWidth != null || Presentation.Layout?.FragmentTabMinimumHeight != null;
            needed = tabbed
                ? Math.Max(Presentation.Layout?.FragmentTabMinimumWidth ?? 0, Text(keyword) + (padding ?? 6) * 2) + (padding ?? 6) * 2 + Math.Min(limit, Text(block.Text))
                : Math.Min(limit, Text(keyword + "  " + block.Text)) + (padding.HasValue ? padding.Value * 2 : 20);
        }
        foreach (var index in branches) {
            var caption = BranchCaption(model, model.Branches[index]);
            if (caption.Length > 0) needed = Math.Max(needed, Math.Min(limit, Text(caption)) + (padding.HasValue ? padding.Value * 2 : 16) + 16);
        }
        return needed;
    }

    private static string FragmentKeyword(SequenceArtifactBlock block) =>
        block.Kind == SequenceArtifactBlockKind.ParOver ? "par" : block.Kind.ToString().ToLowerInvariant();

    private static string BranchCaption(SequenceArtifact model, SequenceArtifactBranch branch) {
        var primary = string.Equals(branch.Kind, "Primary", StringComparison.OrdinalIgnoreCase);
        if (!primary) return branch.Kind.ToLowerInvariant() + (branch.Text.Length == 0 ? "" : "  [" + branch.Text + "]");
        var repeatsBlock = model.Blocks.Any(block => block.Kind == branch.ParentKind && block.Depth == branch.Depth
            && block.StartStepIndex == branch.StartStepIndex && block.Text == branch.Text);
        return repeatsBlock || branch.Text.Length == 0 ? "" : "[" + branch.Text + "]";
    }

    private static int BranchOwner(SequenceArtifact model, SequenceArtifactBranch branch) {
        var fallback = -1;
        for (var index = 0; index < model.Blocks.Count; index++) {
            var block = model.Blocks[index];
            if (block.Kind != branch.ParentKind || block.Depth != branch.Depth) continue;
            if (branch.SourceOrder.HasValue && block.SourceOrder.HasValue && block.EndSourceOrder.HasValue) {
                if (branch.SourceOrder >= block.SourceOrder && branch.SourceOrder <= block.EndSourceOrder) return index;
            } else if (fallback < 0 && Step(branch.StartStepIndex) >= Step(block.StartStepIndex)
                && Step(branch.StartStepIndex) <= End(block.StartStepIndex, block.EndStepIndex)) fallback = index;
        }
        return fallback;
    }

    private (double X, double Width) NoteSpan(SequenceArtifactNote note, double noteWidth, double boxWidth, double gap) {
        var spacing = Presentation.Layout?.NoteSpacing ?? gap;
        double min = note.ParticipantIds.Min(id => Lanes[id]), max = note.ParticipantIds.Max(id => Lanes[id]);
        var width = note.Placement == SequenceArtifactNotePlacement.Over ? Math.Max(noteWidth, max - min + boxWidth) : noteWidth;
        var x = note.Placement == SequenceArtifactNotePlacement.LeftOf ? min - width - spacing
            : note.Placement == SequenceArtifactNotePlacement.RightOf ? max + spacing : (min + max - width) / 2;
        return (x, width);
    }

    private static ChartRect FragmentRoom(ChartRect plot, double margin, double nestingMargin, int depth) =>
        new(plot.X + margin + depth * nestingMargin, 0, plot.Width - margin * 2 - depth * nestingMargin * 2, 0);

    private static void Occur(Dictionary<int, List<SpanOccurrence>> occurrences, int step, SpanOccurrence occurrence) {
        if (!occurrences.TryGetValue(step, out var found)) occurrences.Add(step, found = new List<SpanOccurrence>());
        found.Add(occurrence);
    }
}
