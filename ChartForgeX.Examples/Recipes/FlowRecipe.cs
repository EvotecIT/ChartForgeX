/// <summary>Creates a branched assessment workflow with typed lanes and semantic statuses.</summary>
public static class FlowRecipe {
    /// <summary>Creates the expanded workflow model.</summary>
    /// <param name="variant">Use wide or expanded for the workflow.</param>
    /// <param name="mode">The rendering mode; diagram colors are resolved when the model is prepared.</param>
    public static FlowArtifact Create(string variant = "wide", ThemeMode mode = ThemeMode.Light) {
        if (variant is not ("wide" or "expanded"))
            throw new ArgumentOutOfRangeException(nameof(variant), variant, "Use wide or expanded.");

        return new FlowArtifact("assessment-flow").Width(800).Height(533).Padding(24)
            .Lane("service", "Service").Lane("review", "Review")
            .Step("received", "Request received", FlowArtifactStepKind.Start, "service")
            .Step("decision", "Automatic checks pass?", FlowArtifactStepKind.Decision, "service")
            .UpdateStep("decision", step => step.Width = 200)
            .Step("manual", "Review observations", FlowArtifactStepKind.Process, "review", Tone.Warning)
            .Step("complete", "Assessment complete", FlowArtifactStepKind.End, "service", Tone.Success)
            .Connector("received", "decision", "Evaluate")
            .Connector("decision", "manual", "Review required")
            .Connector("decision", "complete", "Passed")
            .Connector("manual", "complete", "Accepted");
    }
}
