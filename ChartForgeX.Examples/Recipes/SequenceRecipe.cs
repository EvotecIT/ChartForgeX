/// <summary>Creates a request sequence with participant notation, fragments, notes and activation.</summary>
public static class SequenceRecipe {
    /// <summary>Creates the expanded request-processing sequence model.</summary>
    /// <param name="variant">Use wide or expanded for the sequence.</param>
    /// <param name="mode">The rendering mode; diagram colors are resolved when the model is prepared.</param>
    public static SequenceArtifact Create(string variant = "wide", ThemeMode mode = ThemeMode.Light) {
        if (variant is not ("wide" or "expanded"))
            throw new ArgumentOutOfRangeException(nameof(variant), variant, "Use wide or expanded.");

        var model = new SequenceArtifact("request-sequence").Width(800).Height(633)
            .Participant("client", "Client", SequenceArtifactParticipantKind.Actor)
            .Participant("service", "Service", SequenceArtifactParticipantKind.Control)
            .Participant("store", "Store", SequenceArtifactParticipantKind.Database)
            .Participant("queue", "Queue", SequenceArtifactParticipantKind.Queue)
            .Message("client", "service", "Submit request")
            .Message("service", "service", "Validate payload")
            .Message("service", "store", "Persist result")
            .Message("service", "queue", "Publish event", kind: SequenceArtifactMessageKind.Async)
            .Message("service", "client", "Return result", SequenceArtifactMessageLineStyle.Dashed, SequenceArtifactMessageKind.Return)
            .Block(SequenceArtifactBlockKind.Alt, "Validation outcome", 1, 4)
            .Block(SequenceArtifactBlockKind.Loop, "Retry storage", 2, 2, depth: 1)
            .Activation("service", true, 0)
            .Activation("service", false, 5)
            .Note(SequenceArtifactNotePlacement.Over, new[] { "service", "store" }, "Durable result");
        model.Notes[0].StepIndex = 2;
        return model;
    }
}
