using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.VisualArtifacts;

internal sealed partial class SequencePreparedLayout {
    internal const double MenuPadding = 10, MenuRowGap = 8;

    /// <summary>One participant's list of links, open under its header.</summary>
    internal sealed class Menu {
        internal Menu(Item owner, double width) { Owner = owner; Width = width; }
        internal Item Owner { get; }
        internal double Width { get; }
        internal double Height { get; set; }
        internal List<MenuRow> Rows { get; } = new();
        internal ChartRect Bounds => new(Owner.Bounds.X + (Owner.Bounds.Width - Width) / 2, Owner.Bounds.Bottom, Width, Height);
    }

    internal sealed class MenuRow {
        internal MenuRow(VisualNavigationLink link, string text, double top, double height) { Link = link; Text = text; Top = top; Height = height; }
        internal VisualNavigationLink Link { get; }
        internal string Text { get; }
        internal double Top { get; }
        internal double Height { get; }
    }

    internal readonly List<Menu> Menus = new();

    private void MeasureMenus(SequenceArtifact model, VisualSceneBuilder builder, double laneWidth, double participantSpacing, double size) {
        if (!model.ShowNavigationLinks) return;
        foreach (var item in Participants) {
            var links = model.Participants[item.Index].NavigationLinks;
            if (links.Count == 0) continue;
            var widest = links.Max(link => Presentation.Measure(link.Label, builder, SequenceTextRole.Participant, size).Width);
            var menu = new Menu(item, Math.Min(Math.Max(item.Bounds.Width, laneWidth - participantSpacing), Math.Max(item.Bounds.Width, Math.Ceiling(widest) + 1 + MenuPadding * 2)));
            var top = MenuPadding;
            foreach (var link in links) {
                var text = Presentation.Wrap(link.Label, menu.Width - MenuPadding * 2, builder, SequenceTextRole.Participant, size);
                var height = Presentation.Measure(text, builder, SequenceTextRole.Participant, size).Height;
                menu.Rows.Add(new MenuRow(link, text, top, height));
                top += height + MenuRowGap;
            }
            menu.Height = top - MenuRowGap + MenuPadding;
            Menus.Add(menu);
        }
    }

    // Messages start below the open lists, so no list covers one.
    private double MenuSpace(SequenceArtifact model, int? createdAt) =>
        Menus.Where(menu => model.Participants[menu.Owner.Index].CreatedAtMessageIndex == createdAt).Select(menu => menu.Height).DefaultIfEmpty(0).Max();
}
