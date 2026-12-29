using System;
using System.Collections.Generic;
namespace ChartForgeX.VisualArtifacts;
public sealed partial class SequenceArtifactParticipant {
    private IReadOnlyList<VisualNavigationLink> _navigationLinks=Array.Empty<VisualNavigationLink>();
    /// <summary>Gets or replaces ordered host navigation links with a detached read-only snapshot.</summary>
    /// <remarks>SVG and PNG draw the links only when <see cref="SequenceArtifact.ShowNavigationLinks"/> is set: a list open under the header, where each SVG entry is a link. Otherwise the optional HTML adapter offers them. Href remains the independent ordinary primary target.</remarks>
    public IReadOnlyList<VisualNavigationLink> NavigationLinks {get=>_navigationLinks;set=>_navigationLinks=VisualNavigationLink.Snapshot(value);}
}
