using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.VisualArtifacts;

internal sealed partial class SequencePreparedLayout {
    private enum BarEnd { Open, Written, Message, Destroyed }

    /// <summary>One activation bar: where it stands across the page, and what opens and closes it.</summary>
    private sealed class Bar {
        internal string Id = string.Empty;
        internal double X;
        internal int OpenStep, OpenIndex = -1, CloseStep, CloseIndex = -1;
        internal BarEnd End;
    }

    private readonly List<Bar> _bars = new();
    private (double Source, double Target)[] _messageEnds = Array.Empty<(double, double)>();
    // How far the bars open beside each message, and each written activation, reach across the page.
    private (double Left, double Right)[] _barsBesideMessage = Array.Empty<(double, double)>(), _writtenBars = Array.Empty<(double, double)>();

    /// <summary>Opens and closes the bars in reading order and attaches each message to the edge of the bars it meets.</summary>
    private void PlanActivations(SequenceArtifact model, double laneWidth) {
        var half = (Presentation.Layout?.ActivationWidth ?? 10) / 2;
        var open = Lanes.Keys.ToDictionary(id => id, _ => new Stack<Bar>(), StringComparer.Ordinal);
        var changes = Enumerable.Range(0, model.Activations.Count).ToLookup(index => Step(model.Activations[index].StepIndex));
        var deaths = model.Participants.Where(item => item.DestroyedAtMessageIndex.HasValue).ToLookup(item => item.DestroyedAtMessageIndex!.Value, item => item.Id);
        _messageEnds = new (double, double)[model.Messages.Count]; _barsBesideMessage = new (double, double)[model.Messages.Count]; _writtenBars = new (double, double)[model.Activations.Count];
        for (var step = 0; step < Steps.Length; step++) {
            foreach (var index in changes[step]) {
                var id = model.Activations[index].ParticipantId;
                var bar = model.Activations[index].Active ? Open(id, step, index) : Close(id, step, index, BarEnd.Written);
                _writtenBars[index] = (bar.X, bar.X + half * 2);
            }
            if (step >= model.Messages.Count) continue;
            var message = model.Messages[step]; var self = message.SourceId == message.TargetId;
            double sourceLane = Lanes[message.SourceId], targetLane = Lanes[message.TargetId];
            var sourceDepth = open[message.SourceId].Count;
            if (message.ActivatesTarget) {
                if (Presentation.MirrorsParticipants && deaths[step].Contains(message.TargetId))
                    throw new NotSupportedException("A mirrored terminal participant cannot start an activation at the destroying message.");
                Open(message.TargetId, step, -1);
            }
            var targetDepth = open[message.TargetId].Count;
            _messageEnds[step] = (Edge(sourceLane, sourceDepth, self || targetLane > sourceLane), Edge(targetLane, targetDepth, self || targetLane < sourceLane));
            _barsBesideMessage[step] = (Math.Min(Near(sourceLane, sourceDepth), Near(targetLane, targetDepth)), Math.Max(sourceLane + half * sourceDepth, targetLane + half * targetDepth));
            if (message.Deactivates) Close(message.SourceId, step, -1, BarEnd.Message);
            foreach (var id in deaths[step]) while (open[id].Count > 0) Close(id, step, -1, BarEnd.Destroyed);
        }
        foreach (var stack in open.Values) while (stack.Count > 0) _bars.Add(stack.Pop());

        // Nested bars step to the right by half their width.
        double Edge(double lane, int depth, bool toRight) => lane + (depth == 0 ? 0 : (depth - 1) * half + (toRight ? half : -half));
        double Near(double lane, int depth) => depth == 0 ? lane : lane - half;
        Bar Open(string id, int step, int index) {
            var stack = open[id];
            if (stack.Count * half > (Lanes.Count > 1 ? laneWidth : 160) / 3) throw new NotSupportedException("Sequence activation nesting exceeds the available participant lane width.");
            var bar = new Bar { Id = id, X = Lanes[id] - half + stack.Count * half, OpenStep = step, OpenIndex = index };
            stack.Push(bar); return bar;
        }
        Bar Close(string id, int step, int index, BarEnd end) {
            if (open[id].Count == 0) throw new InvalidOperationException("Sequence deactivation has no matching activation: " + id);
            var bar = open[id].Pop(); bar.CloseStep = step; bar.CloseIndex = index; bar.End = end; _bars.Add(bar); return bar;
        }
    }

    /// <summary>Draws the planned bars between the rows that open and close them.</summary>
    private void LayoutActivations(SequenceArtifact model, VisualArtifactInterchangeEnvelope envelope) {
        var width = Presentation.Layout?.ActivationWidth ?? 10;
        var ids = envelope.Annotations.Where(annotation => annotation.Role == VisualArtifactInterchangeAnnotationRole.SequenceActivation).Select(annotation => annotation.Id).ToArray();
        foreach (var bar in _bars) {
            var top = bar.OpenIndex >= 0 ? Written(bar.OpenIndex) : MessageLifetimeEnd(model, bar.OpenStep);
            var bottom = bar.End switch {
                BarEnd.Written => Written(bar.CloseIndex),
                BarEnd.Message => Presentation.MirrorsParticipants && model.Participants.First(item => item.Id == bar.Id).DestroyedAtMessageIndex == bar.CloseStep
                    ? MirroredDeathTop(model, bar.Id, bar.CloseStep) : Messages[bar.CloseStep].Y,
                BarEnd.Destroyed => Presentation.MirrorsParticipants ? MirroredDeathTop(model, bar.Id, bar.CloseStep) : MessageLifetimeEnd(model, bar.CloseStep),
                _ => Bottom
            };
            Activations.Add(new Item { Id = bar.OpenIndex >= 0 ? ids[bar.OpenIndex] : Messages[bar.OpenStep].Id + "-activation", Index = bar.OpenIndex,
                Bounds = new ChartRect(bar.X, top, width, Math.Max(4, bottom - top)), ActivationParticipantId = bar.Id, Text = "activate " + bar.Id });
            if (bar.End is BarEnd.Written or BarEnd.Message)
                Activations.Add(new Item { Id = bar.CloseIndex >= 0 ? ids[bar.CloseIndex] : Messages[bar.CloseStep].Id + "-deactivation", Index = bar.CloseIndex,
                    Bounds = new ChartRect(bar.X, bottom - 2, width, 4), ActivationParticipantId = bar.Id, Text = "deactivate " + bar.Id });
        }
        double Written(int index) => _activationOccurrenceY.TryGetValue(index, out var y) ? y : Steps[Step(model.Activations[index].StepIndex)];
    }
}
