/// <summary>A complete source-ordered cause tree renders through the native Fishbone owner.</summary>
public static class IshikawaDepthRecipe {
    /// <summary>Creates complete measured cause captions; a compact host may scroll the natural frame.</summary>
    public static FishboneDiagramBlock Create(string variant = "wide", ThemeMode mode = ThemeMode.Light) {
        if (variant is not ("wide" or "compact")) throw new ArgumentOutOfRangeException(nameof(variant));
        var block = new FishboneDiagramBlock("Delayed service release").Title("Measured cause tree")
            .Theme(VisualTheme.Graphite()).ThemeMode(mode).Padding(28);
        var cause0 = block.Cause("People and ownership handoffs");
        var cause1 = cause0.Child("Regional review coordination");
        cause1.Child("Missing reviewer availability");
        cause1.Child("Unclear escalation owner");
        var cause4 = cause0.Child("Onboarding and knowledge transfer");
        cause4.Child("Missing operational runbooks");
        cause4.Child("Incomplete service ownership notes");
        var cause7 = block.Cause("Process and approval checkpoints");
        var cause8 = cause7.Child("Change approval scheduling");
        cause8.Child("Conflicting deployment windows");
        cause8.Child("Late security review evidence");
        var cause11 = cause7.Child("Release communication quality");
        cause11.Child("Missing rollback decision record");
        cause11.Child("Ambiguous completion checklist");
        var cause14 = block.Cause("Platform and build reliability");
        var cause15 = cause14.Child("Repeatable build environment");
        cause15.Child("Unpinned operating environment");
        cause15.Child("Incomplete dependency inventory");
        var cause18 = cause14.Child("Test feedback and diagnostics");
        cause18.Child("Missing failure artifact links");
        cause18.Child("Slow feedback triage routing");
        var cause21 = block.Cause("Measurement and delivery facts");
        var cause22 = cause21.Child("Readiness data collection");
        cause22.Child("Incomplete acceptance evidence");
        cause22.Child("Missing deployment status owner");
        var cause25 = cause21.Child("Outcome and follow-up tracking");
        cause25.Child("Unclear customer impact window");
        cause25.Child("Missing next checkpoint context");
        return block.NaturalSize(variant == "compact" ? 390 : 1100, 520);
    }
}
