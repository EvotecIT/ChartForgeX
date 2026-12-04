namespace ChartForgeX.Rendering;

public sealed partial class VisualSvgOptions {
    /// <summary>Whether row labels, the schedule caption and the names of a tight legend keep their prepared width, so a
    /// browser font that runs wider than the measured one cannot push their end, or the ellipsis, out of the label's
    /// clip or into the next name. Every static drawing does; a page whose script lays the labels out again does not.</summary>
    internal bool FittedRowText { get; private set; } = true;

    /// <summary>Leaves label widths to the browser, for drawings whose script fits the labels again.</summary>
    internal VisualSvgOptions WithBrowserRowText() {
        var copy = Copy(); copy.FittedRowText = false; return copy;
    }
}
