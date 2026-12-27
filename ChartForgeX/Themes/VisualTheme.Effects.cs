using System;

namespace ChartForgeX.Themes;

public sealed partial class VisualTheme {
    private VisualThemeEffects _lightEffects = VisualThemeEffects.None;
    private VisualThemeEffects _darkEffects = VisualThemeEffects.None;

    /// <summary>Gets the effect slots for a mode. <see cref="ThemeMode.Auto"/> resolves to the light slots.</summary>
    public VisualThemeEffects ResolveEffects(ThemeMode mode) => mode switch {
        ThemeMode.Auto or ThemeMode.Light => _lightEffects, ThemeMode.Dark => _darkEffects,
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    /// <summary>Creates a theme with the supplied effects for each mode; colours, typography and geometry stay the same.</summary>
    public VisualTheme WithEffects(VisualThemeEffects light, VisualThemeEffects dark) => Configure(builder => {
        builder.LightEffects = light ?? throw new ArgumentNullException(nameof(light));
        builder.DarkEffects = dark ?? throw new ArgumentNullException(nameof(dark));
    });

    /// <summary>Creates a theme from a preset such as <see cref="VisualThemeEffects.Elevated"/>, resolved once for each mode.</summary>
    /// <example><code>chart.Options.Theme = VisualTheme.Graphite().WithEffects(VisualThemeEffects.Elevated);</code></example>
    public VisualTheme WithEffects(Func<ThemeMode, VisualThemeEffects> preset) {
        if (preset == null) throw new ArgumentNullException(nameof(preset));
        return WithEffects(preset(ThemeMode.Light), preset(ThemeMode.Dark));
    }

    /// <summary>Attaches effects to a theme that has not been published yet.</summary>
    internal VisualTheme AttachEffects(VisualThemeEffects light, VisualThemeEffects dark) {
        _lightEffects = light; _darkEffects = dark;
        return this;
    }
}
