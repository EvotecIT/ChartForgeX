/// <summary>One dependency-free native block retains complete source ancestry in three physical directions.</summary>
public static class GitGraphDepthRecipe {
    /// <summary>Creates compact/wide LR, TB or BT exports; the caller may save the returned block directly as SVG or native PNG.</summary>
    public static GitGraphBlock Create(string variant = "wide-lr", ThemeMode mode = ThemeMode.Light) {
        if (variant is not ("wide-lr" or "compact-lr" or "wide-tb" or "compact-tb" or "wide-bt" or "compact-bt"))
            throw new ArgumentOutOfRangeException(nameof(variant));
        var direction = variant.EndsWith("-tb", StringComparison.Ordinal) ? GitGraphDirection.TopToBottom
            : variant.EndsWith("-bt", StringComparison.Ordinal) ? GitGraphDirection.BottomToTop : GitGraphDirection.LeftToRight;
        return new GitGraphBlock().Title("Release ancestry").Size(variant.StartsWith("compact", StringComparison.Ordinal) ? 390 : 1100, 620)
            .Theme(VisualTheme.Graphite()).ThemeMode(mode).Direction(direction).ParallelCommits()
            .Branch("trunk", 2).Branch("feature", 1).Branch("consumer", 0)
            .Commit("base", "trunk", tag: "v1")
            .Commit("feature-1", "feature", new[] { "base" }, GitGraphCommitType.Highlight)
            .Commit("main-next", "trunk", new[] { "base" })
            .Commit("joined", "trunk", new[] { "main-next", "feature-1" }, GitGraphCommitType.Merge, tag: "v2")
            .Commit("consumer-1", "consumer", new[] { "joined" })
            .Commit("picked", "consumer", new[] { "consumer-1", "joined" }, GitGraphCommitType.CherryPick,
                label: "joined", tag: "picked", sourceCommitId: "joined");
    }
}
