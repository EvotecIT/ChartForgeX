using System;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.VisualArtifacts;

internal sealed partial class SequencePreparedLayout {
    /// <summary>
    /// Wraps and measures every message as if it started at zero. Nothing across the page depends on where a message ends up
    /// down the page, so the fragments can read the drawn geometry before the rows are stacked.
    /// </summary>
    private void PlanMessages(SequenceArtifact model, VisualArtifactInterchangeEnvelope semantics, VisualSceneBuilder builder, ChartRect plot,
        double fragmentMargin, double nestingMargin, double laneWidth, double minimumLabelWidth) {
        var policy = Presentation.Layout; var size = FontSize; var wrapSides = Presentation.WrapSides;
        var people = Participants.ToDictionary(item => model.Participants[item.Index].Id, StringComparer.Ordinal);
        var deaths = Participants.Where(item => model.Participants[item.Index].DestroyedAtMessageIndex.HasValue)
            .ToLookup(item => model.Participants[item.Index].DestroyedAtMessageIndex!.Value);
        var depths = new int?[model.Messages.Count];
        foreach (var block in model.Blocks.Where(block => !block.IsEmpty))
            for (var step = Step(block.StartStepIndex); step <= End(block.StartStepIndex, block.EndStepIndex) && step < depths.Length; step++)
                depths[step] = Math.Max(depths[step] ?? 0, block.Depth);
        for (var step = 0; step < model.Messages.Count; step++) {
            var message = model.Messages[step]; var loop = message.SourceId == message.TargetId;
            double x1 = Lanes[message.SourceId], x2 = Lanes[message.TargetId];
            var width = loop ? Math.Min(laneWidth - 8, Math.Max(160, minimumLabelWidth)) : Math.Abs(x2 - x1) - wrapSides * 2;
            var terminalHalfHeight = 0d;
            if (Presentation.MirrorsParticipants) {
                terminalHalfHeight = deaths[step].Select(item => item.Bounds.Height / 2).DefaultIfEmpty(0).Max();
                if (!loop) {
                    width -= deaths[step].Sum(item => item.Bounds.Width / 2);
                    if (width <= 0) throw new NotSupportedException("Mirrored terminal headers require wider native participant lanes for the message caption.");
                }
            }
            var prefix = Number(model, step);
            var badgeLabel = Presentation.UsesNumberBadges ? SequencePreparedPresentation.NumberLabel(prefix) : string.Empty;
            var badgeRadius = badgeLabel.Length == 0 ? 0 : Presentation.BadgeRadius(badgeLabel, builder);
            var badgeGutter = badgeRadius == 0 ? 0 : badgeRadius * 2 + Presentation.BadgeClearance * 2;
            double? badgeDrop = badgeRadius == 0 ? null : badgeRadius * 2 + wrapSides;
            if (badgeGutter > 0 && !loop && width - badgeGutter < minimumLabelWidth)
                throw new NotSupportedException("The explicit native message span cannot contain its number badge and complete caption.");
            if (badgeGutter > 0 && loop) width = Math.Min(laneWidth - 8, Math.Max(160, minimumLabelWidth + badgeGutter + wrapSides * 2));
            if (loop && depths[step] is int depth) {
                // The caption beside a loop wraps before the edge its fragment can reach.
                var start = badgeGutter > 0 ? _messageEnds[step].Source + wrapSides
                    : Presentation.MirrorsParticipants && deaths[step].Any() ? people[message.SourceId].Bounds.Right + 8 : x1 + 8;
                width = Math.Min(width, Math.Max(minimumLabelWidth + badgeGutter, FragmentRoom(plot, fragmentMargin, nestingMargin, depth).Right - 8 - start));
            }
            var separateNumber = !Presentation.UsesNumberBadges && Presentation.SeparateNumber && prefix.Length > 0;
            var numberWidth = separateNumber ? Presentation.Measure(prefix, builder, SequenceTextRole.Number, size).Width : 0;
            var text = Presentation.Wrap(separateNumber || badgeLabel.Length > 0 ? message.Text : prefix + message.Text,
                Math.Max(32, width) - numberWidth - badgeGutter, builder, SequenceTextRole.Message, size);
            var metrics = Presentation.Measure(text, builder, SequenceTextRole.Message, size);
            var height = separateNumber ? Math.Max(metrics.Height, Presentation.Measure(prefix, builder, SequenceTextRole.Number, size).Height) : metrics.Height;
            var selfRoute = loop ? SequenceSelfRoutePlan.Create(policy, people[message.SourceId].Bounds.Width, metrics.Width, badgeDrop) : null;
            var selfDrop = selfRoute?.Drop ?? 24;
            var lineY = Math.Max(Math.Max(height + 12 - (selfRoute?.MinimumY ?? 0), terminalHalfHeight), badgeRadius);
            Messages.Add(new Item { Id = semantics.Edges[step].Id, Index = step, Text = text, NumberText = badgeLabel.Length > 0 ? badgeLabel : separateNumber ? prefix : string.Empty,
                NumberWidth = numberWidth, NumberBadgeRadius = badgeRadius, SelfDrop = selfDrop, SelfRoute = selfRoute, X1 = _messageEnds[step].Source, X2 = _messageEnds[step].Target, Y = lineY,
                LabelBounds = new ChartRect(0, 0, metrics.Width + numberWidth, height),
                Bounds = new ChartRect(Math.Min(x1, x2), 0, loop ? width + 8 : Math.Abs(x2 - x1), badgeRadius > 0 ? Math.Max(height + (loop ? selfDrop + 18 : 20), lineY + badgeRadius) : height + (loop ? 42 : 20)),
                Following = lineY + Math.Max(Math.Max(selfRoute?.MaximumY + 10 ?? 12, terminalHalfHeight + (loop && terminalHalfHeight > 0 ? selfDrop : 0)), badgeRadius) });
        }
    }

    /// <summary>Settles where each line, loop, badge and caption is drawn across the page, once the activation bars are known.</summary>
    private void PlaceMessagesAcross(SequenceArtifact model, VisualSceneBuilder builder) {
        foreach (var item in Messages) {
            var right = item.SelfRoute == null ? Math.Max(item.X1, item.X2) : Math.Max(item.X1, item.X2) + 56;
            Widen(item, Math.Min(item.X1, item.X2), right);
        }
        if (Presentation.MirrorsParticipants) AttachToEndingHeaders(model);
        PlaceMessagePresentation(model, builder);
        foreach (var item in Messages) {
            if (item.SelfRoute != null) {
                item.CapturedRoute = item.SelfRoute.Capture(item.X1, item.X2, item.Y, item.PresentedLoopX);
                if (item.SelfRoute.Routing.HasValue) item.Bounds = Around(item.Bounds, item.CapturedRoute.Bounds);
            }
            var loop = item.SelfRoute != null;
            var x = loop ? SelfLabelLeft(model, item) : Presentation.MirrorsParticipants || Presentation.UsesNumberBadges
                ? Math.Min(item.X1, item.X2) + (Math.Abs(item.X2 - item.X1) - item.LabelBounds.Width) / 2
                : item.Bounds.X + (item.Bounds.Width - item.LabelBounds.Width) / 2;
            x = AlignedMessageLeft(item, x, loop);
            item.LabelBounds = new ChartRect(x, item.LabelBounds.Y, item.LabelBounds.Width, item.LabelBounds.Height);
            if (item.NumberBadgeBounds.HasValue || Presentation.Layout?.MessageAlignment != null) CaptureMessageFootprint(item);
        }
    }

    private static void Widen(Item item, double left, double right) {
        left = Math.Min(item.Bounds.Left, left); right = Math.Max(item.Bounds.Right, right);
        item.Bounds = new ChartRect(left, item.Bounds.Y, right - left, item.Bounds.Height);
    }

    private static ChartRect Around(ChartRect first, ChartRect second) {
        double left = Math.Min(first.Left, second.Left), top = Math.Min(first.Top, second.Top);
        return new ChartRect(left, top, Math.Max(first.Right, second.Right) - left, Math.Max(first.Bottom, second.Bottom) - top);
    }
}
