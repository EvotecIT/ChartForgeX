/// <summary>Authors retained vector surfaces with native shadows, editable source facts and explicit SVG output profiles.</summary>
public static class SequenceSurfaceShadowRecipe {
    /// <summary>Creates a compact or wide native sequence without a source parser or external assets.</summary>
    public static SequenceArtifact Create(string variant = "wide", ThemeMode mode = ThemeMode.Light) {
        if (variant is not ("compact" or "wide")) throw new ArgumentOutOfRangeException(nameof(variant));
        var compact = variant == "compact";
        var dark = mode == ThemeMode.Dark;
        var model = new SequenceArtifact("sequence-surface-shadows").Width(compact ? 390 : 1100).Height(900)
            .Participant("A", "Review", SequenceArtifactParticipantKind.Actor)
            .Participant("B", "Archive", SequenceArtifactParticipantKind.Control)
            .Message("A", "B", "Save").Message("B", "A", "Stored");
        model.ThemeMode = mode;
        model.Layout = new SequenceLayoutPolicy(participantBands: new SequenceParticipantBands(),
            participantMinimumWidth: compact ? 64 : 150, participantSpacing: compact ? 8 : 50,
            fragmentTabMinimumWidth: 50, fragmentTabMinimumHeight: 35);
        model.Participants[0].Href = "#guide";
        model.Participants[1].SurfaceShadow = new ChartForgeX.Effects.VisualDropShadow(
            dark ? ChartColor.White : ChartColor.Black, 4, 4, 0, opacity: .06,
            relativeRegion: new ChartRect(-.1, -.1, 1.3, 1.3));
        var style = new ChartForgeX.Effects.VisualDropShadow(ChartColor.Black, 1, 2, 2, opacity: .25);
        model.Paint.NoteShadow = style;
        model.Paint.FragmentTabShadow = style;
        model.Paint.BackgroundShadow = style;
        model.Note(SequenceArtifactNotePlacement.Over, new[] { "A", "B" }, "Retain audit facts");
        model.Notes[0].StepIndex = 1;
        model.Block(SequenceArtifactBlockKind.Loop, "Audit", 0, 1);
        return model;
    }
}
