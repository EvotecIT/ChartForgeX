using System;

namespace ChartForgeX.Drawio;

/// <summary>Limits for reading draw.io source and for the size of editable image carriers.</summary>
public sealed class DrawioImportOptions
{
    /// <summary>Maximum UTF-16 characters in native or SVG XML, including compressed page text.</summary>
    public int MaximumInputCharacters { get; set; } = 8 * 1024 * 1024;

    /// <summary>Maximum total bytes in an editable SVG or PNG carrier.</summary>
    public int MaximumCarrierBytes { get; set; } = 64 * 1024 * 1024;

    /// <summary>Maximum inflated bytes for one compressed page before URI decoding.</summary>
    public int MaximumExpandedPageBytes { get; set; } = 8 * 1024 * 1024;

    /// <summary>Maximum aggregate inflated bytes across all compressed pages.</summary>
    public int MaximumExpandedBytes { get; set; } = 32 * 1024 * 1024;

    /// <summary>Maximum number of pages in one document.</summary>
    public int MaximumPages { get; set; } = 64;

    /// <summary>Maximum aggregate cell count, including structural cells.</summary>
    public int MaximumCells { get; set; } = 20_000;

    /// <summary>Maximum XML depth and maximum cell-parent depth.</summary>
    public int MaximumDepth { get; set; } = 64;

    internal void Validate()
    {
        ValidateCarrierLimits();
        ValidatePositive(MaximumExpandedPageBytes, nameof(MaximumExpandedPageBytes));
        ValidatePositive(MaximumExpandedBytes, nameof(MaximumExpandedBytes));
        ValidatePositive(MaximumPages, nameof(MaximumPages));
        ValidatePositive(MaximumCells, nameof(MaximumCells));
        ValidatePositive(MaximumDepth, nameof(MaximumDepth));
    }

    internal void ValidateCarrierLimits()
    {
        ValidatePositive(MaximumInputCharacters, nameof(MaximumInputCharacters));
        ValidatePositive(MaximumCarrierBytes, nameof(MaximumCarrierBytes));
    }

    private static void ValidatePositive(int value, string name)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "The limit must be positive.");
        }
    }
}
