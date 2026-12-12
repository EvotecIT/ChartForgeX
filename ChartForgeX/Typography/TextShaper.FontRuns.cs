using System;
using System.Collections.Generic;
using ChartForgeX.Raster;

namespace ChartForgeX.Typography;

internal static partial class TextShaper {
    private static readonly string[] TabularSubstitution = { "tnum" };
    private static readonly string[] VariationSubstitution = { "rvrn" };
    private static readonly string[] CommonSubstitution = { "ccmp", "locl" };
    private static readonly string[] ArabicForms = { "isol", "fina", "init", "medi" };
    private static readonly string[] StandardSubstitution = { "rlig", "rclt", "calt", "liga", "clig" };
    private static readonly string[] SpacedSubstitution = { "rlig", "rclt", "calt" };
    private static readonly string[] StandardPositioning = { "kern", "dist", "abvm", "blwm", "curs", "mark", "mkmk" };

    private static bool TryShapeAscii(TrueTypeFont face, string text, double pixelSize, out ShapedGlyph[] shaped) {
        var script = "DFLT";
        foreach (var cp in text) {
            if (cp < 32 || cp > 126 || !face.HasGlyph(cp)) { shaped = Array.Empty<ShapedGlyph>(); return false; }
            if (cp >= 'A' && cp <= 'Z' || cp >= 'a' && cp <= 'z') script = "latn";
        }
        var run = new FontRun(face, script, 0, 0, pixelSize);
        for (var i = 0; i < text.Length; i++) run.Glyphs.Add(new LayoutGlyph(face.MapGlyph(text[i]), text[i], i));
        var result = new List<ShapedGlyph>(text.Length); FinishRun(run, result); shaped = result.ToArray();
        return true;
    }

    private static bool UsesArabicLayout(TrueTypeFont face) => face.Layout.HasFeature("arab", "init") || face.Layout.HasFeature("arab", "medi") || face.Layout.HasFeature("arab", "fina");

    private static void RetainJoiners(List<int> codePoints, Cluster cluster) {
        var hasJoiner = false;
        for (var i = cluster.Start; i < cluster.Start + cluster.Count; i++) if (codePoints[i] == 0x200d || codePoints[i] == 0x200c) hasJoiner = true;
        if (!hasJoiner) return;
        // Preserve logical joiner glyphs until GSUB can consume a ZWJ ligature. Coverage and fallback still use visible characters.
        var visible = new List<int>();
        for (var i = cluster.Start; i < cluster.Start + cluster.Count; i++) if (!IsIgnorable(codePoints[i])) visible.Add(codePoints[i]);
        var same = visible.Count == cluster.Output.Count;
        for (var i = 0; same && i < visible.Count; i++) same = visible[i] == cluster.Output[i];
        if (!same) {
            // Keep normalized/composed visible text; a hidden joiner must not undo a covered composed glyph.
            for (var i = cluster.Start; i < cluster.Start + cluster.Count; i++) if (codePoints[i] == 0x200d || codePoints[i] == 0x200c) cluster.Output.Add(codePoints[i]);
            return;
        }
        cluster.Output.Clear();
        for (var i = cluster.Start; i < cluster.Start + cluster.Count; i++) {
            var cp = codePoints[i];
            if (!IsIgnorable(cp) || cp == 0x200d || cp == 0x200c) cluster.Output.Add(cp);
        }
    }
    private static ShapedGlyph[] ShapeFontRuns(List<int> codePoints, List<Cluster> clusters, byte[]? levels, double pixelSize, IReadOnlyList<double>? pixelSizes, IReadOnlyList<double>? letterSpacings, int[]? trackingGroups) {
        if (clusters.Count == 0) return Array.Empty<ShapedGlyph>();
        var forms = ArabicShaping.MayJoin(codePoints) ? ArabicShaping.ResolveForms(codePoints) : null;
        var runs = new List<FontRun>(); FontRun? current = null; var script = "DFLT";
        // Common punctuation follows the surrounding script; leading punctuation adopts the first strong script.
        foreach (var cluster in clusters) { var candidate = ClusterScript(cluster); if (candidate != "DFLT") { script = candidate; break; } }
        foreach (var cluster in clusters) {
            var candidate = ClusterScript(cluster);
            if (candidate != "DFLT") script = candidate;
            var level = levels == null ? (byte)0 : levels[cluster.Start];
            if (current == null || !ReferenceEquals(current.Face, cluster.Face) || current.Owner != cluster.Owner || current.Script != script || current.Level != level) {
                current = new FontRun(cluster.Face!, script, cluster.Owner, level, pixelSizes == null ? pixelSize : NormalizePixelSize(pixelSizes[cluster.Start]),
                    letterSpacings != null && letterSpacings[cluster.Start] != 0, trackingGroups); runs.Add(current);
            }
            foreach (var cp in cluster.Output) {
                var glyph = new LayoutGlyph(cluster.Face!.MapGlyph(cp), cp, cluster.Start);
                if (glyph.Glyph == 0 && SpaceAdvance(cluster.Face, cp) is { } spaceAdvance) {
                    glyph.Glyph = cluster.Face.MapGlyph(0x20); glyph.SpaceAdvance = spaceAdvance;
                }
                if (forms != null && script == "arab") {
                    glyph.Features &= ~15u;
                    glyph.Features |= 1u << (int)forms[cluster.Start];
                }
                current.Glyphs.Add(glyph);
            }
        }
        var runLevels = new byte[runs.Count];
        for (var i = 0; i < runs.Count; i++) runLevels[i] = runs[i].Level;
        var order = UnicodeBidi.VisualOrder(runLevels); var output = new List<ShapedGlyph>(codePoints.Count);
        foreach (var r in order) FinishRun(runs[r], output);
        return output.ToArray();
    }
    private static void FinishRun(FontRun run, List<ShapedGlyph> output) {
        var face = run.Face.AtSize(run.PixelSize); var glyphs = run.Glyphs; var layout = face.Layout;
        var budget = new OpenTypeLayout.LayoutExecution(glyphs.Count, (run.Level & 1) != 0, run.PixelSize, face.UnitsPerEm);
        var tag = ScriptShaper.SelectTag(layout, run.Script);
        var positioningTag = ScriptShaper.SelectTag(layout, run.Script, positioning: true);
        if (run.Script == "arab") foreach (var glyph in glyphs) glyph.SkipForSubstitution = glyph.CodePoint == 0x200d;
        layout.Apply(glyphs, tag, VariationSubstitution, budget: budget);
        var complex = ScriptShaper.Shape(face, glyphs, run.Script, tag, budget);
        var positioned = layout.HasLayout(tag) || layout.HasLayout(positioningTag);
        if (positioned && !complex) {
            layout.Apply(glyphs, run.Script, CommonSubstitution, required: true, budget: budget);
            if (run.Script == "arab") layout.Apply(glyphs, run.Script, ArabicForms, budget: budget);
            layout.Apply(glyphs, run.Script, run.Spaced ? SpacedSubstitution : StandardSubstitution, budget: budget);
        }
        if (face.TabularNumerals) layout.Apply(glyphs, tag, TabularSubstitution, budget: budget);
        glyphs.RemoveAll(glyph => glyph.Ignorable);
        // A space taken from the face's own glyphs is as wide as they are at this size.
        foreach (var glyph in glyphs) if (glyph.SpaceAdvance.HasValue) glyph.SpaceAdvance = SpaceAdvance(face, glyph.CodePoint);
        foreach (var glyph in glyphs) glyph.XAdvance = glyph.SpaceAdvance
            ?? (complex && (run.Script == "mymr" || run.Script == "sinh") && layout.IsMarkGlyph(glyph) ? 0 : face.AdvanceWidth(glyph.Glyph));
        if (positioned) {
            if (!layout.HasFeature(positioningTag, "kern", positioning: true)) {
                for (var i = 1; i < glyphs.Count; i++) glyphs[i - 1].XAdvance += face.Kerning(glyphs[i - 1].Glyph, glyphs[i].Glyph);
            }
            layout.Apply(glyphs, positioningTag, StandardPositioning, positioning: true, required: true, rightToLeft: (run.Level & 1) != 0, budget: budget);
        }
        if ((run.Level & 1) != 0) ReverseClusters(glyphs);
        if (positioned) OpenTypeLayout.ResolveAttachments(glyphs);
        var tracking = run.TrackingGroups == null ? null : RunTrackingGroups(glyphs, run.TrackingGroups);
        var advanceY = 0.0; var outputIndex = 0;
        foreach (var glyph in glyphs) {
            output.Add(new ShapedGlyph(face, glyph.Glyph, glyph.Cluster,
                positioned || glyph.SpaceAdvance.HasValue ? glyph.XAdvance : null, glyph.XOffset, glyph.YOffset + advanceY, tracking == null ? -1 : tracking[outputIndex++]));
            advanceY += glyph.YAdvance;
        }
    }
    private static void ReverseClusters(List<LayoutGlyph> glyphs) {
        var reversed = new List<LayoutGlyph>(glyphs.Count);
        for (var last = glyphs.Count - 1; last >= 0;) {
            var first = last;
            while (first > 0 && glyphs[first - 1].Cluster == glyphs[last].Cluster) first--;
            for (var i = first; i <= last; i++) reversed.Add(glyphs[i]);
            last = first - 1;
        }
        glyphs.Clear(); glyphs.AddRange(reversed);
    }
    private static string ScriptOf(int cp) => OpenTypeScriptData.Script(cp);
    private static string ClusterScript(Cluster cluster) {
        var script = ScriptOf(cluster.Base);
        if (script != "DFLT") return script;
        foreach (var cp in cluster.Output) { script = ScriptOf(cp); if (script != "DFLT") return script; }
        return "DFLT";
    }
    private sealed class FontRun {
        internal FontRun(TrueTypeFont face, string script, int owner, byte level, double pixelSize, bool spaced = false, int[]? trackingGroups = null) {
            Face = face; Script = script; Owner = owner; Level = level; PixelSize = pixelSize; Spaced = spaced; TrackingGroups = trackingGroups;
        }
        internal readonly bool Spaced;
        internal readonly int[]? TrackingGroups;
        internal readonly TrueTypeFont Face;
        internal readonly string Script;
        internal readonly int Owner;
        internal readonly byte Level;
        internal readonly double PixelSize;
        internal readonly List<LayoutGlyph> Glyphs = new();
    }
}
