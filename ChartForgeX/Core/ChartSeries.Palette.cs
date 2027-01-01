using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

public sealed partial class ChartSeries {
    // Native category filtering keeps the full source's rank, independently of sparse point overrides.
    internal int[]? CategoryPaletteOrdinals { get; private set; }

    /// <summary>Gets the categories of a part-to-whole series, resolved once for a preparation view; null on an authored series.</summary>
    internal ChartCategoryPalette? Categories { get; private set; }

    internal bool NeedsCategories => Categories == null && ChartSeriesKindTraits.IsPieLikeKind(Kind);

    internal ChartSeries WithCategories() {
        if (!NeedsCategories) return this;
        var view = (ChartSeries)MemberwiseClone();
        view.Categories = new ChartCategoryPalette(this);
        return view;
    }
}
