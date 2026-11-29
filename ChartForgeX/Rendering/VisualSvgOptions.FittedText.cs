namespace ChartForgeX.Rendering;

public sealed partial class VisualSvgOptions {
    internal bool FittedRowText { get; private set; }

    /// <summary>Keeps row labels and the schedule caption at their prepared width, so a browser font that runs wider than
    /// the measured one cannot push their end, or the ellipsis, out of the label's clip.</summary>
    internal VisualSvgOptions WithFittedRowText() {
        var copy = Copy(); copy.FittedRowText = true; return copy;
    }
}
