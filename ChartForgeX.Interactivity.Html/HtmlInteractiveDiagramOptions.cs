using System.Collections.Generic;
using PowerForge.Fluent;

namespace ChartForgeX.Interactivity.Html;

/// <summary>Holds settings for interactive flow and sequence diagram HTML.</summary>
[Fluent]
public sealed class HtmlInteractiveDiagramOptions {
    /// <summary>Gets the control messages and their language; authored diagram text is unchanged.</summary>
    public HtmlChartLocalization Localization { get; } = new HtmlChartLocalization();

    /// <summary>Gets or sets the namespace of the drawing's SVG ids. Null derives it from the drawing, so equal diagrams share their
    /// ids; give each a scope of its own when a page shows the same diagram twice.</summary>
    public string? IdScope { get; set; }

    /// <summary>Gets or sets the name assistive technology announces for the diagram. Null uses the sequence's
    /// <c>Accessibility.Name</c>, then the title, then the model's id.</summary>
    public string? AccessibleName { get; set; }

    /// <summary>Gets or sets whether the title and subtitle show above the drawing. A host that writes its own heading turns them
    /// off; the title still names the diagram. Default: true.</summary>
    public bool ShowTitle { get; set; } = true;

    /// <summary>Gets or sets whether the diagram stands in its own card, with a surface, a border and padding. A host that places it
    /// in a card of its own turns this off. Default: true.</summary>
    public bool ShowCard { get; set; } = true;

    /// <summary>Gets or sets how the HTML supplies the drawing's text. Automatic uses the bundled faces of a complete page. Fragments
    /// and other fonts carry a copy in every diagram, often about 1 MB each; Browser uses the fonts of the page and its reader and adds none.
    /// Default: <see cref="HtmlChartTextPresentation.Automatic"/>.</summary>
    public HtmlChartTextPresentation TextPresentation { get; set; } = HtmlChartTextPresentation.Automatic;

    /// <summary>Gets or sets the WOFF2 file names and SHA-256 hex digests already supplied by the host of complete pages.</summary>
    /// <remarks>Only matching faces are omitted. See <see cref="ChartForgeX.Typography.ChartFontAssets.WebFontHashes"/>.</remarks>
    public IReadOnlyDictionary<string, string>? HostFontHashes { get; set; }

    /// <summary>Gets or sets the content security policy nonce. The script element carries it, and the output has no
    /// <c>style</c> attributes: inline styles and style elements move into one <c>style</c> element with this nonce
    /// (see <see cref="ChartForgeX.Html.HtmlStrictStyles"/>), and the runtime restores the inline styles through the CSS object model.</summary>
    public string? Nonce { get; set; }
}
