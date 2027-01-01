/// <summary>Creates a native sequence view with retained unused source records and measured participant footers.</summary>
public static class SequenceParticipantViewsRecipe {
    /// <summary>Creates compact or wide native source facts; natural exports retain measured minima and may scroll in a compact host.</summary>
    public static SequenceArtifact Create(string variant="wide",ThemeMode mode=ThemeMode.Light) {
        if(variant is not ("compact" or "wide"))throw new ArgumentOutOfRangeException(nameof(variant));
        var model=new SequenceArtifact("sequence-participant-views").Width(variant=="compact"?390:1000).Height(820)
            .Title("Participant views").Subtitle("Unused records stay editable; footer occurrences share source identity")
            .Participant("A","Review",SequenceArtifactParticipantKind.Actor).Participant("Unused","Retained unused participant")
            .Participant("B","Archive").Participant("Empty","Retained empty-group participant").Participant("N","Audit")
            .Message("A","B","Store").Message("B","A","Saved",SequenceArtifactMessageLineStyle.Dashed,SequenceArtifactMessageKind.Return).Message("A","B","Close")
            .Note(SequenceArtifactNotePlacement.Over,new[]{"N"},"Retained note").Activation("B",true,1).Activation("B",false,2)
            .ParticipantGroup("handlers","Handlers",0,2).ParticipantGroup("empty","Not participating",3,3);
        model.Notes[0].StepIndex=0;model.Participants[2].DestroyedAtMessageIndex=2;
        model.Layout=new SequenceLayoutPolicy(participantMinimumWidth:64,participantMinimumHeight:60,participantSpacing:8,fragmentMargin:10,mirrorParticipants:true,hideUnusedParticipants:true);
        model.Typography=new SequenceTypography(participant:new TextStyleOverride{FontSize=14},message:new TextStyleOverride{FontSize=12},note:new TextStyleOverride{FontSize=12});
        model.Theme=VisualTheme.Graphite();model.ThemeMode=mode;return model;
    }
}
