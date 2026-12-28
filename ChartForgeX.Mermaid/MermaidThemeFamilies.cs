using System;
using System.Collections.Generic;

namespace ChartForgeX.Mermaid;

/// <summary>
/// The one list of source theme variables each diagram family applies. Parsing, diagnostics and rendering all read it,
/// so a variable is either mapped to a native mark or reported as not applied.
/// </summary>
internal static class MermaidThemeFamilies {
    private const string Common = "background primaryColor primaryTextColor primaryBorderColor secondaryColor tertiaryColor lineColor textColor darkMode";
    private const string Scale = " cScale0 cScale1 cScale2 cScale3 cScale4 cScale5 cScale6 cScale7 cScale8 cScale9 cScale10 cScale11";
    private const string Boxes = " mainBkg nodeBorder clusterBkg clusterBorder titleColor edgeLabelBackground";
    private static readonly Dictionary<MermaidDiagramKind, string[]> Families = new Dictionary<MermaidDiagramKind, string[]> {
        [MermaidDiagramKind.Flowchart] = List(Common + Boxes + " nodeTextColor"),
        [MermaidDiagramKind.Swimlane] = List(Common + Boxes + " nodeTextColor"),
        [MermaidDiagramKind.Agentflow] = List(Common + Boxes + " nodeTextColor"),
        [MermaidDiagramKind.Class] = List(Common + Boxes + " classText"),
        [MermaidDiagramKind.State] = List(Common + " mainBkg nodeBorder edgeLabelBackground stateBkg stateBorder stateLabelColor compositeBackground altBackground transitionColor transitionLabelColor specialStateColor"),
        [MermaidDiagramKind.EntityRelationship] = List(Common + Boxes + " nodeTextColor"),
        [MermaidDiagramKind.UseCase] = List(Common + Boxes + " actorBkg actorBorder actorTextColor usecaseActorBkg usecaseActorBorder usecaseBkg usecaseBorder usecaseBoundaryBkg usecaseBoundaryBorder usecaseIncludeLine usecaseExtendLine"),
        [MermaidDiagramKind.Requirement] = List(Common + " requirementBackground requirementBorderColor requirementTextColor relationColor relationLabelColor relationLabelBackground"),
        [MermaidDiagramKind.C4] = List(Common + " personBkg personBorder"),
        [MermaidDiagramKind.Architecture] = List(Common + " archEdgeColor archGroupBorderColor"),
        [MermaidDiagramKind.EventModeling] = List(Common + " emUiFill emUiStroke emProcessorFill emProcessorStroke emReadModelFill emReadModelStroke emCommandFill emCommandStroke emEventFill emEventStroke emRelationStroke emSwimlaneBackgroundOdd emSwimlaneBackgroundStroke"),
        [MermaidDiagramKind.MindMap] = List(Common + " git0 nodeBorder" + Scale.Replace(" cScale0", string.Empty)),
        [MermaidDiagramKind.Kanban] = List(Common + " nodeBorder" + Scale.Replace(" cScale0 cScale1 ", " ")),
        [MermaidDiagramKind.Timeline] = List(Common + " nodeBorder" + Scale),
        [MermaidDiagramKind.Treemap] = List(Common + " titleColor" + Scale),
        [MermaidDiagramKind.Radar] = List(Common + " titleColor" + Scale),
        [MermaidDiagramKind.Journey] = List(Common + " fillType0 fillType1 fillType2 fillType3 fillType4 fillType5 fillType6 fillType7"),
        [MermaidDiagramKind.GitGraph] = List(Common + " nodeBorder git0 git1 git2 git3 git4 git5 git6 git7"),
        [MermaidDiagramKind.Pie] = List(Common + " pie1 pie2 pie3 pie4 pie5 pie6 pie7 pie8 pie9 pie10 pie11 pie12 pieTitleTextColor pieLegendTextColor pieStrokeColor"),
        [MermaidDiagramKind.Venn] = List(Common + " venn1 venn2 venn3 vennTitleTextColor vennSetTextColor"),
        [MermaidDiagramKind.Gantt] = List(Common + " taskBkgColor activeTaskBkgColor doneTaskBkgColor critBkgColor todayLineColor vertLineColor gridColor titleColor excludeBkgColor"),
        [MermaidDiagramKind.Block] = List(Common + " mainBkg nodeBorder nodeTextColor"),
        [MermaidDiagramKind.Packet] = List(Common + " packet.blockStrokeColor packet.labelColor"),
        [MermaidDiagramKind.TreeView] = List(Common + " treeView.labelColor treeView.lineColor treeView.descriptionColor treeView.highlightStroke"),
        [MermaidDiagramKind.Railroad] = List(Common + " mainBkg"),
        [MermaidDiagramKind.Ishikawa] = List(Common + " mainBkg"),
        [MermaidDiagramKind.Quadrant] = List(Common), [MermaidDiagramKind.XYChart] = List(Common), [MermaidDiagramKind.Sankey] = List(Common),
        [MermaidDiagramKind.Wardley] = List(Common), [MermaidDiagramKind.Cynefin] = List(Common),
        [MermaidDiagramKind.Sequence] = List(Common + " " + string.Join(" ", MermaidThemePresetInputs.ColorNames)),
        [MermaidDiagramKind.ZenUml] = List(Common)
    };
    internal static readonly string[] BaseColors = Common.Replace(" darkMode", string.Empty).Split(' ');
    private static readonly HashSet<string> Known = Union();

    internal static IEnumerable<string> Variables(MermaidDiagramKind kind) => Families.TryGetValue(kind, out var names) ? names : Array.Empty<string>();
    internal static bool Supports(MermaidDiagramKind kind, string name) => Array.IndexOf((string[])Variables(kind), name) >= 0
        || name == "bkgColorArray" && UsesBackgroundArray(kind) || name == "borderColorArray" && UsesBorderArray(kind);
    internal static bool IsVariable(string name) => Known.Contains(name);

    /// <summary>Families whose colour presets cycle node, boundary or task tints through the source array.</summary>
    internal static bool UsesBackgroundArray(MermaidDiagramKind kind) => kind is MermaidDiagramKind.Sequence or MermaidDiagramKind.Class
        or MermaidDiagramKind.EntityRelationship or MermaidDiagramKind.Requirement or MermaidDiagramKind.UseCase or MermaidDiagramKind.Journey;
    /// <summary>Families whose colour presets cycle outlines, branches or periods through the source array.</summary>
    internal static bool UsesBorderArray(MermaidDiagramKind kind) => kind is MermaidDiagramKind.Sequence or MermaidDiagramKind.Class
        or MermaidDiagramKind.EntityRelationship or MermaidDiagramKind.Requirement or MermaidDiagramKind.State or MermaidDiagramKind.UseCase
        or MermaidDiagramKind.GitGraph or MermaidDiagramKind.Timeline or MermaidDiagramKind.Venn;

    /// <summary>Every colour validated for a kind: the shared base colours plus the family's own names.</summary>
    internal static IEnumerable<string> Inputs(MermaidDiagramKind kind) {
        var names = new HashSet<string>(MermaidThemePresetInputs.ColorNames, StringComparer.Ordinal);
        foreach (var name in Variables(kind)) if (name != "darkMode") names.Add(name);
        return names;
    }

    /// <summary>The ordered native palette slots of a kind. Null means the family has no ordered source palette.</summary>
    internal static string[]? PaletteRoles(MermaidDiagramKind kind, string? preset) {
        var monochrome = preset is "redux" or "redux-dark";
        switch (kind) {
            case MermaidDiagramKind.Pie: return Numbered("pie", 1, 12);
            case MermaidDiagramKind.Venn: return Numbered("venn", 1, 3);
            case MermaidDiagramKind.Journey: return Numbered("fillType", 0, 8);
            case MermaidDiagramKind.Radar: case MermaidDiagramKind.Treemap: return Numbered("cScale", 0, 12);
            case MermaidDiagramKind.Timeline: return monochrome ? new[] { "nodeBorder" } : Numbered("cScale", 0, 12);
            // Mermaid numbers the first column 1, which its stylesheet maps to the third scale colour.
            case MermaidDiagramKind.Kanban: var columns = new string[10]; for (var index = 0; index < 10; index++) columns[index] = "cScale" + (index + 2); return columns;
            case MermaidDiagramKind.MindMap:
                if (monochrome) return new[] { "nodeBorder" };
                var sections = Numbered("cScale", 0, 12); sections[0] = MermaidThemePreset.IsColorPreset(preset) ? "nodeBorder" : "git0"; return sections;
            case MermaidDiagramKind.GitGraph:
                if (monochrome) return new[] { "nodeBorder" };
                var branches = Numbered("git", 0, 8); if (preset is "neo" or "neo-dark" or "redux-color" or "redux-dark-color") branches[0] = "nodeBorder"; return branches;
            case MermaidDiagramKind.Ishikawa: return new[] { "lineColor" };
            case MermaidDiagramKind.Block: return new[] { "nodeBorder" };
            case MermaidDiagramKind.Packet: return new[] { "packet.blockStrokeColor" };
            default: return null;
        }
    }

    /// <summary>The variables that name one palette slot each, for families whose presets fill those slots differently.</summary>
    internal static string[]? PaletteNames(MermaidDiagramKind kind) {
        switch (kind) {
            case MermaidDiagramKind.GitGraph: return Numbered("git", 0, 8);
            case MermaidDiagramKind.Timeline: return Numbered("cScale", 0, 12);
            case MermaidDiagramKind.MindMap: var sections = Numbered("cScale", 0, 12); sections[0] = "git0"; return sections;
            default: return null;
        }
    }

    private static string[] Numbered(string prefix, int first, int count) {
        var names = new string[count]; for (var index = 0; index < count; index++) names[index] = prefix + (first + index); return names;
    }
    private static string[] List(string names) => names.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    private static HashSet<string> Union() {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var family in Families.Values) names.UnionWith(family);
        return names;
    }
}
