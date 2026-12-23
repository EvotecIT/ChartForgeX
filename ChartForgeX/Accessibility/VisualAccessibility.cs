using System;
using PowerForge.Fluent;

namespace ChartForgeX.Accessibility;

/// <summary>
/// Defines the renderer-independent text alternative and language metadata for a visual.
/// </summary>
[Fluent(Copy = nameof(Clone))]
public sealed class VisualAccessibility {
    private string? _name;
    private string? _untitledName;
    private Func<string?>? _title;
    private string? _description;
    private string? _language;

    /// <summary>Gets or sets the concise accessible name. Renderers use a visual-specific fallback when omitted.</summary>
    public string? Name { get => _name ?? (_title != null && string.IsNullOrWhiteSpace(_title()) ? _untitledName : null); set => _name = OptionalText(value); }

    /// <summary>Gets or sets the longer accessible description. Renderers can derive a data summary when omitted.</summary>
    public string? Description { get => _description; set => _description = OptionalText(value); }

    /// <summary>Gets or sets the optional BCP 47 language tag emitted by capable renderers.</summary>
    public string? Language { get => _language; set => _language = OptionalText(value); }

    /// <summary>Gets or sets a value indicating that the visual is decorative and should be hidden from assistive technology.</summary>
    public bool IsDecorative { get; set; }

    /// <summary>Names the visual while it has neither a name nor a title. The title is read each time, so one added later takes over.</summary>
    internal void NameUntitled(string name, Func<string?> title) { _untitledName = OptionalText(name); _title = title; }

    /// <summary>Copies the name another visual was given, and its untitled name for as long as this one has no title.</summary>
    internal void CopyName(VisualAccessibility source, Func<string?> title) {
        _name = source._name; _untitledName = source._untitledName;
        _title = source._title == null ? null : title;
    }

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
