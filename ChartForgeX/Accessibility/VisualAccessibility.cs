using System;
using PowerForge.Fluent;

namespace ChartForgeX.Accessibility;

/// <summary>
/// Defines the renderer-independent text alternative and language metadata for a visual.
/// </summary>
[Fluent(Copy = nameof(Clone))]
public sealed class VisualAccessibility {
    private string? _name;
    private Func<string?>? _defaultName;
    private string? _description;
    private string? _language;

    /// <summary>Gets or sets the concise accessible name. Renderers use a visual-specific fallback when omitted.</summary>
    public string? Name { get => _name ?? OptionalText(_defaultName?.Invoke()); set { _name = OptionalText(value); _defaultName = null; } }

    /// <summary>Gets or sets the longer accessible description. Renderers can derive a data summary when omitted.</summary>
    public string? Description { get => _description; set => _description = OptionalText(value); }

    /// <summary>Gets or sets the optional BCP 47 language tag emitted by capable renderers.</summary>
    public string? Language { get => _language; set => _language = OptionalText(value); }

    /// <summary>Gets or sets a value indicating that the visual is decorative and should be hidden from assistive technology.</summary>
    public bool IsDecorative { get; set; }

    /// <summary>Names the visual while no name is set. The source is read each time, so it can give way to a title added later.</summary>
    internal void DefaultName(Func<string?> name) => _defaultName = name;

    /// <summary>Creates an independent copy of this accessibility metadata.</summary>
    public VisualAccessibility Clone() => new() {
        Name = Name,
        Description = Description,
        Language = Language,
        IsDecorative = IsDecorative
    };

    /// <summary>Sets the accessible name and optional description and language.</summary>
    public VisualAccessibility TextAlternative(string name, string? description = null, string? language = null) {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Accessible name must not be empty.", nameof(name));
        Name = name;
        Description = description;
        Language = language;
        IsDecorative = false;
        return this;
    }

    private static string? OptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value!.Trim();
}
