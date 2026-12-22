using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using Precise = ChartForgeX.Rendering.ChartColorMath.PreciseColor;

namespace ChartForgeX.Mermaid;

/// <summary>
/// Derives the family colour roles (section scales, slices, branches, task states and similar) from the same resolved
/// base colours for every diagram kind, following the updateColors assignments of the referenced Mermaid release.
/// </summary>
internal sealed partial class MermaidThemePreset {
    private static readonly int[] ScaleHues = { 0, 0, 0, 30, 60, 90, 120, 150, 210, 270, 300, 330 };
    private static readonly int[] SliceHues = { 0, 0, 0, 0, 0, 0, 60, -60, 120, 60, -60, 120 };
    private static readonly int[] SliceSteps = { 0, 0, 0, -10, -10, -10, -10, -10, 0, -20, -20, -10 };
    private static readonly int[] ForestSliceSteps = { 0, 0, 0, -30, -30, -40, -10, -10, 0, -50, -50, -50 };
    private static readonly int[] DefaultSliceHues = { 0, 0, 0, 0, 0, 0, 60, -60, 120, 60, -90, 120 };
    private static readonly int[] DefaultSliceSteps = { 0, 0, -40, -10, -30, -20, -20, -40, -40, -40, -40, -30 };
    private static readonly int[] BranchHues = { 0, 0, 0, -30, -60, -90, 60, 120 };
    private static readonly string[] Bases = { "primaryColor", "secondaryColor", "tertiaryColor" };
    private static readonly string[] ColorScale = "#f4a8ff #46ecd5 #ffb86a #dab2ff #7bf1a8 #c4b4ff #ffa2a2 #ffdf20 #a3b3ff #bbf451 #74d4ff #ffa1ad".Split(' ');
    private static readonly string[] NeutralScale = "#555 #F4F4F4 #555 #BBB #777 #999 #DDD #FFF #DDD #BBB #999 #777".Split(' ');
    private static readonly string[] JourneyDarkFills = "#701a75 #134e4a #7c2d12 #581c87 #14532d #4c1d95 #7f1d1d #713f12".Split(' ');
    private static readonly string[] NeoDarkBranches = "#0b0000 #4d1037 #3f5258 #4f2f1b #6e0a0a #3b0048 #995a01 #154706".Split(' ');
    internal const string DefaultPlotPalette = "#FFF4DD,#FFD8B1,#FFA07A,#ECEFF1,#D6DBDF,#C3E0A8,#FFB6A4,#FFD74D,#738FA7,#FFFFF0";

    /// <summary>The named preset's ordered plot colours, or null when no preset is selected.</summary>
    internal string? PlotPalette => Name switch {
        null => null,
        "forest" => "#CDE498,#FF6B6B,#A0D2DB,#D7BDE2,#F0F0F0,#FFC3A0,#7FD8BE,#FF9A8B,#FAF3E0,#FFF176",
        "neutral" => "#EEE,#6BB8E4,#8ACB88,#C7ACD6,#E8DCC2,#FFB2A8,#FFF380,#7E8D91,#FFD8B1,#FAF3E0",
        _ => DefaultPlotPalette
    };
    internal static bool IsColorPreset(string? name) => name is "redux-color" or "redux-dark-color";
    private static bool IsMonochromePreset(string? name) => name is "redux" or "redux-dark";
    internal static bool IsDarkPreset(string? name) => name is "neo-dark" or "redux-dark" or "redux-dark-color";

    /// <summary>
    /// Resolves the native palette slots of a family. A slot the source and preset leave open is null and keeps the
    /// native colour; null overall means the family has no source palette. Colours the source names for one slot
    /// replace whatever the preset cycles there.
    /// </summary>
    internal MermaidPaletteSlot?[]? PaletteSlots(MermaidDiagramKind kind) {
        var slots = new List<MermaidPaletteSlot?>();
        // The colour presets cycle their outline array through branches and timeline periods instead of the scale.
        if (kind is MermaidDiagramKind.GitGraph or MermaidDiagramKind.Timeline && _borders is { Length: > 0 }) {
            foreach (var border in _borders) slots.Add(new MermaidPaletteSlot(border, _authoredBorders));
            if (kind == MermaidDiagramKind.GitGraph && TryGet("nodeBorder", out var trunk)) slots[0] = new MermaidPaletteSlot(trunk, _authored.Contains("nodeBorder"));
        } else {
            var roles = MermaidThemeFamilies.PaletteRoles(kind, Name); if (roles == null) return null;
            var array = kind == MermaidDiagramKind.Venn && _authoredBorders || kind == MermaidDiagramKind.Journey && _authoredBackgrounds;
            foreach (var role in roles)
                slots.Add(TryGet(role, out var color) ? new MermaidPaletteSlot(color, _authored.Contains(role) || array && IsColorPreset(Name)) : (MermaidPaletteSlot?)null);
        }
        var names = MermaidThemeFamilies.PaletteNames(kind); var cycle = slots.Count;
        for (var index = 0; names != null && index < names.Length; index++) {
            if (!_authored.Contains(names[index]) || !TryGet(names[index], out var named)) continue;
            // Repeat a short preset cycle over every named slot first, so one override colours only its own slot.
            while (slots.Count < names.Length) slots.Add(slots[slots.Count % cycle]);
            slots[index] = new MermaidPaletteSlot(named, true);
        }
        return slots.Exists(slot => slot.HasValue) ? slots.ToArray() : null;
    }

    /// <summary>
    /// Adds every family role that is not authored. Without a named preset only the slots whose own base colour was
    /// authored are derived, so a diagram without theme colours keeps the native palette.
    /// </summary>
    private static void DeriveFamilyRoles(string? name, Dictionary<string, Precise> colors, bool darkMode, ChartColor[]? backgrounds, ChartColor[]? borders) {
        void Add(string target, Precise value) { if (!colors.ContainsKey(target)) colors.Add(target, value); }
        void Text(string target, string value) => Add(target, Literal(value));
        void Copy(string target, params string[] sources) {
            foreach (var source in sources) if (colors.TryGetValue(source, out var value)) { Add(target, value); return; }
        }
        // The light Neo and Redux presets derive these scales from their own constant bases, not from primaryColor.
        var constant = name is "neo" or "redux" or "redux-color";
        var bases = new Dictionary<string, Precise>(StringComparer.Ordinal);
        foreach (var role in Bases) if (colors.TryGetValue(role, out var value)) bases[role] = value;
        if (constant) {
            bases[Bases[0]] = Literal("#ECECFE"); bases[Bases[1]] = Literal("#E9E9F1");
        }
        void Shift(string target, int slot, double hue, double lightness, double shade) {
            // Their tertiary base is the lavender primary turned by 180 degrees and lightened to white, with its hue kept.
            var lift = 0; if (constant && slot == 2) { slot = 0; hue += 180; lift = 5; }
            if (!bases.TryGetValue(Bases[slot], out var value)) return;
            // The two steps clamp separately while hue and saturation survive a step that reaches white.
            var current = (Math.Max(value.R, Math.Max(value.G, value.B)) + Math.Min(value.R, Math.Min(value.G, value.B))) * 50;
            var start = Math.Min(100, current + lift);
            Add(target, value.AdjustHsl(hue, 0, Math.Max(0, Math.Min(100, start + lightness)) + shade - current));
        }
        var native = name is null or "forest";
        for (var index = 0; index < 12; index++) {
            var scale = "cScale" + index;
            if (IsColorPreset(name)) Text(scale, ColorScale[index]);
            else if (name == "neutral") Text(scale, NeutralScale[index]);
            else if (name == "redux") Text(scale, "#BFBFBF");
            else Shift(scale, Math.Min(index, 2) * (index < 3 ? 1 : 0), ScaleHues[index], !native && index == 8 ? 150 : 0, native ? -10 : darkMode ? -75 : -25);
        }
        for (var index = 0; index < 12; index++) {
            var slice = "pie" + (index + 1); var source = index < 3 ? index : index < 6 ? index - 3 : 0;
            if (IsColorPreset(name)) Copy(slice, "cScale" + index);
            else if (name == "neutral") Copy(slice, index == 11 ? "cScale0" : "cScale" + (index + 1));
            else if (name == null) Shift(slice, source, DefaultSliceHues[index], DefaultSliceSteps[index], 0);
            else if (name == "forest") Shift(slice, source, index == 5 ? 40 : SliceHues[index], ForestSliceSteps[index], 0);
            else Shift(slice, source, SliceHues[index], SliceSteps[index], 0);
        }
        for (var index = 0; index < 8; index++) {
            var branch = "git" + index; var shade = darkMode || name == "neo-dark" ? 25 : -25;
            if (name == "neutral") {
                if (index == 0) { if (colors.TryGetValue("pie1", out var first)) Add(branch, first.AdjustHsl(lightness: -25)); } else Copy(branch, "pie" + (index + 1));
            } else if (name == "neo-dark") Add(branch, Literal(NeoDarkBranches[index]).AdjustHsl(lightness: 25));
            else Shift(branch, Math.Min(index, 2) * (index < 3 ? 1 : 0), BranchHues[index], 0, shade);

            var fill = "fillType" + index;
            if (IsColorPreset(name) && At(backgrounds, index) is { } tint) Add(fill, Precise.FromColor(tint));
            else if (name == "redux-dark-color") Text(fill, JourneyDarkFills[index]);
            else Shift(fill, index % 2, index < 2 ? 0 : index < 4 ? 64 : index < 6 ? -64 : 128, 0, 0);

            if (index > 2) continue; // Native Venn layouts hold at most three sets.
            var set = "venn" + (index + 1);
            if (IsColorPreset(name)) { if (At(borders, index) is { } outline) Add(set, Precise.FromColor(outline)); }
            else if (name == "neutral") Copy(set, "cScale" + index);
            else if (name is null or "base" or "forest") Shift(set, index, 0, name == null && index == 2 ? -40 : -30, 0);
        }
        if (colors.TryGetValue("primaryColor", out var primary))
            for (var index = 0; index < 4; index++) {
                var color = primary.ToColor(); var step = index * 5;
                Add("quadrant" + (index + 1) + "Fill", Precise.FromRgb(color.R + step, color.G + step, color.B + step, color.A / 255d));
            }
        if (name == null) return;

        // Everything below names a mark whose native default already follows the common roles, so it needs a named preset.
        Copy("personBkg", "mainBkg"); Copy("personBorder", "primaryBorderColor");
        if (name == "base") { Text("archEdgeColor", "#777"); Text("archGroupBorderColor", "#000"); }
        else { Copy("archEdgeColor", "lineColor"); Copy("archGroupBorderColor", "primaryBorderColor"); }
        if (constant) Text("requirementBackground", "#ECECFE"); else Copy("requirementBackground", "primaryColor");
        Copy("requirementBorderColor", "primaryBorderColor"); Copy("requirementTextColor", "primaryTextColor");
        Copy("relationColor", "lineColor"); Copy("relationLabelBackground", "edgeLabelBackground"); Copy("relationLabelColor", "actorTextColor");
        Copy("pieTitleTextColor", "text", "textColor"); Copy("pieLegendTextColor", "text", "textColor");
        Text("pieStrokeColor", "black");
        Copy("vennTitleTextColor", "titleColor"); Copy("vennSetTextColor", "textColor");
        Copy("classText", "primaryTextColor");
        DeriveStateRoles(name, colors, Add, Text, Copy);
        DeriveTaskRoles(name, colors, bases, Add, Text, Copy);
        if (name is "base" or "forest" or "neutral") {
            foreach (var pair in "Ui=#ffffff/#dbdada Processor=#edb3f6/#b88cbf ReadModel=#d3f1a2/#a3b732 Command=#bcd6fe/#679ac3 Event=#ffb778/#c19a0f".Split(' ')) {
                var parts = pair.Split('=', '/'); Text("em" + parts[0] + "Fill", parts[1]); Text("em" + parts[0] + "Stroke", parts[2]);
            }
            Text("emSwimlaneBackgroundOdd", "#fafafa"); Text("emSwimlaneBackgroundStroke", "#f0f0f0"); Copy("emRelationStroke", "lineColor");
            Copy("cynefin.boundaryColor", "lineColor"); Copy("cynefin.arrowColor", "lineColor");
            Copy("cynefin.textColor", "textColor"); Copy("cynefin.labelColor", "primaryTextColor");
            if (name == "forest") {
                Text("cynefin.complexBg", "#C8E6C9"); Text("cynefin.complicatedBg", "#DCEDC8"); Text("cynefin.chaoticBg", "#FFE0B2");
                Text("cynefin.clearBg", "#FFF9C4"); Text("cynefin.confusionBg", "#D7CCC8"); Text("cynefin.cliffColor", "#8B4513");
            }
            Text("wardley.evolutionStroke", "#dc3545"); Text("radar.graticuleColor", "#DEDEDE");
        }
    }

    private static void DeriveStateRoles(string name, Dictionary<string, Precise> colors, Action<string, Precise> add, Action<string, string> text, Action<string, string[]> copy) {
        copy("stateLabelColor", new[] { "primaryTextColor" }); copy("stateBkg", new[] { "mainBkg" });
        if (name == "neutral") { text("stateBorder", "#000"); text("transitionColor", "#000"); text("specialStateColor", "#222"); text("altBackground", "#f4f4f4"); }
        else if (name == "base") copy("altBackground", new[] { "tertiaryColor" });
        else if (name is "redux" or "redux-color") text("altBackground", "#F9F9FB");
        else if (name is "redux-dark" or "redux-dark-color") { text("compositeBackground", "#16141F"); text("altBackground", "#16141F"); }
        else text("altBackground", "#f0f0f0");
        copy("stateBorder", new[] { "nodeBorder" }); copy("transitionColor", new[] { "lineColor" }); copy("specialStateColor", new[] { "lineColor" });
        copy("compositeBackground", new[] { "background" }); copy("transitionLabelColor", new[] { "textColor" });
    }

    private static void DeriveTaskRoles(string name, Dictionary<string, Precise> colors, Dictionary<string, Precise> bases,
        Action<string, Precise> add, Action<string, string> text, Action<string, string[]> copy) {
        if (name == "forest") {
            text("taskBkgColor", "#487e3a"); copy("activeTaskBkgColor", new[] { "mainBkg" }); copy("taskBorderColor", new[] { "border1" });
            copy("sectionBkgColor", new[] { "border2" }); copy("sectionBkgColor2", new[] { "border2" }); text("vertLineColor", "#00BFFF");
        } else if (name == "neutral") {
            var contrast = colors["contrast"];
            add("taskBkgColor", contrast); add("taskBorderColor", contrast.AdjustHsl(lightness: -10)); copy("activeTaskBkgColor", new[] { "mainBkg" });
            text("doneTaskBkgColor", "#bbb"); text("critBkgColor", "#d42"); text("todayLineColor", "#d42"); text("vertLineColor", "#d42");
            add("sectionBkgColor", contrast.AdjustHsl(lightness: 30)); add("sectionBkgColor2", contrast.AdjustHsl(lightness: 30)); text("gridColor", "#e6e6e6");
        } else {
            add("taskBkgColor", bases[Bases[0]]); add("activeTaskBkgColor", bases[Bases[0]].AdjustHsl(lightness: 23)); copy("taskBorderColor", new[] { "primaryBorderColor" });
            if (IsDarkPreset(name)) add("doneTaskBkgColor", colors["mainBkg"].AdjustHsl(lightness: 16));
            if (IsColorPreset(name)) { copy("sectionBkgColor", new[] { "cScale0" }); copy("sectionBkgColor2", new[] { "cScale1" }); }
            else { copy("sectionBkgColor", new[] { "tertiaryColor" }); add("sectionBkgColor2", bases[Bases[0]]); }
            if (name == "base") text("vertLineColor", "navy"); else copy("vertLineColor", new[] { "primaryBorderColor" });
        }
        text("doneTaskBkgColor", "lightgrey"); text("critBkgColor", "red"); text("todayLineColor", "red"); text("gridColor", "lightgrey");
        if (name == "redux-dark-color") copy("altSectionBkgColor", new[] { "background" }); else text("altSectionBkgColor", "white");
    }
}

/// <summary>One resolved palette colour and whether the source wrote it, in which case it is painted unchanged.</summary>
internal readonly struct MermaidPaletteSlot {
    internal MermaidPaletteSlot(ChartColor color, bool authored) { Color = color; Authored = authored; }
    internal ChartColor Color { get; }
    internal bool Authored { get; }
}
