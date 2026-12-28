using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;

namespace ChartForgeX.VisualArtifacts;

internal static partial class SequencePreparedCompiler {
    // Every entry is an ordinary link in SVG and HTML; PNG shows the same list as text.
    private static void Menus(VisualSceneBuilder builder, SequenceArtifact model, SequencePreparedLayout layout, VisualThemeColors colors, VisualTheme theme, SequenceArtifactPaint paint) {
        foreach (var menu in layout.Menus) {
            var participant = model.Participants[menu.Owner.Index];
            var bounds = menu.Bounds;
            var fill = participant.Fill ?? paint.ParticipantFill ?? colors.Surface;
            using (builder.PushGroup(menu.Owner.Id + "-menu", "sequence-menu", new Dictionary<string, string> { ["data-label"] = participant.Label })) {
                builder.Rect(bounds, fill, participant.Border ?? paint.ParticipantBorder ?? colors.Border, theme.AxisStrokeWidth, radius: 4, role: "sequence-menu-panel");
                var ink = paint.ParticipantText ?? InkOn(fill, colors);
                for (var index = 0; index < menu.Rows.Count; index++) {
                    var row = menu.Rows[index];
                    var area = new ChartRect(bounds.X + SequencePreparedLayout.MenuPadding, bounds.Y + row.Top, bounds.Width - SequencePreparedLayout.MenuPadding * 2, row.Height);
                    using (builder.PushGroup(menu.Owner.Id + "-menu-" + (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), "sequence-menu-link", new Dictionary<string, string> { ["data-label"] = row.Link.Label }))
                    using (builder.PushLink(row.Link.Href)) {
                        if (index > 0) builder.Line(bounds.X, area.Y - SequencePreparedLayout.MenuRowGap / 2, bounds.Right, area.Y - SequencePreparedLayout.MenuRowGap / 2, colors.Border, 1, "sequence-menu-divider");
                        Text(builder, row.Text, area, layout, SequenceTextRole.Participant, ink);
                    }
                }
            }
            builder.AddRegion(new VisualSemanticRegion(menu.Owner.Id + "-menu", "sequence-menu", bounds, participant.Label));
        }
    }
}
