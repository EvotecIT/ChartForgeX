using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChartForgeX.Themes;

/// <summary>
/// Lets HTML output of a <see cref="ThemeMode.Auto"/> model follow the viewer's <c>prefers-color-scheme</c>. The SVG is
/// written with <see cref="Variables"/> (the light colours as <c>--cfx-auto-*</c> properties), and <see cref="StyleSheet"/>
/// defines those properties on the element whose <see cref="ScopeAttribute"/> is <see cref="Id"/>: light colours by default and dark colours inside
/// <c>@media (prefers-color-scheme: dark)</c>. Each property reads the matching shared <c>--hfx-*</c> role first, so a
/// CanopyX or HtmlForgeX page keeps the colours it defines. Renderers add their own mode-dependent chrome with
/// <see cref="WithRule"/>, from the same code that writes it for an explicit mode.
/// </summary>
/// <remarks>The scope is an attribute rather than a class, so the root keeps its documented class. Its value is a hash of the
/// complete stylesheet, so fragments with different themes or chrome on one page never share it, and identical fragments share one rule set.</remarks>
internal sealed class AutoThemeStyle {
    internal const string Attribute = "data-cfx-theme-mode";
    internal const string AttributeValue = "auto";
    /// <summary>The attribute the scoped stylesheet selects; the root of Auto output carries it with <see cref="Id"/>.</summary>
    internal const string ScopeAttribute = "data-cfx-auto-theme";
    /// <summary>The page background a self-contained page reads, defined per mode on the scoped body.</summary>
    internal const string PageBackground = "--cfx-auto-page-background";
    private const string AutoPrefix = "--cfx-auto-";
    private const string SharedPrefix = "--hfx-";
    private const string Placeholder = "\u0001";
    private readonly List<(string Selector, string Light, string Dark)> _rules = new();
    private string _lightVariables;
    private string _darkVariables;
    private readonly bool _surfaceShowsMode;
    private (string Id, string StyleSheet)? _built;

    private AutoThemeStyle(VisualTheme theme) {
        Variables = theme.Resolve(ThemeMode.Light).ToTokens().ToSvgColorVariables(AutoName);
        var dark = new Dictionary<string, ChartForgeX.Primitives.ChartColor>(StringComparer.Ordinal);
        foreach (var variable in theme.Resolve(ThemeMode.Dark).ToTokens().ToSvgColorVariables(AutoName).Variables)
            if (!dark.ContainsKey(variable.Name)) dark.Add(variable.Name, variable.Color);
        var light = new StringBuilder();
        var darkText = new StringBuilder();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var variable in Variables.Variables) {
            if (!seen.Add(variable.Name)) continue;
            var shared = SharedPrefix + variable.Name.Substring(AutoPrefix.Length);
            var lightColor = variable.Color.ToCss();
            light.Append(variable.Name).Append(":var(").Append(shared).Append(',').Append(lightColor).Append(");");
            darkText.Append(variable.Name).Append(":var(").Append(shared).Append(',')
                .Append(dark.TryGetValue(variable.Name, out var darkColor) ? darkColor.ToCss() : lightColor).Append(");");
        }
        // Token-aware renderers (topology) paint by theme role, so each role is bound to its shared token property too.
        var lightColors = theme.Resolve(ThemeMode.Light); var darkColors = theme.Resolve(ThemeMode.Dark);
        foreach (var (token, path, color) in TokenPaths) {
            var name = AutoName(path)!;
            Variables.AddThemeToken(token, name);
            if (!seen.Add(name)) continue;
            var shared = SharedPrefix + name.Substring(AutoPrefix.Length);
            light.Append(name).Append(":var(").Append(shared).Append(',').Append(color(lightColors).ToCss()).Append(");");
            darkText.Append(name).Append(":var(").Append(shared).Append(',').Append(color(darkColors).ToCss()).Append(");");
        }
        // Text on filled marks is black or white, whichever reads better on the fill of each mode. The surface decides the mode
        // where the browser can measure it, so a host page with a theme switch of its own gets the ink of the colours it shows.
        Variables.WithDarkColors(dark);
        _surfaceShowsMode = CanBe(lightColors.Background, light: true) && CanBe(darkColors.Background, light: false);
        light.Append(SvgColorVariables.LightWhiteInk).Append(":#FFFFFF;").Append(SvgColorVariables.LightBlackInk).Append(":#000000;").Append(LightMode).Append(":1;");
        darkText.Append(SvgColorVariables.LightWhiteInk).Append(":#000000;").Append(SvgColorVariables.LightBlackInk).Append(":#FFFFFF;").Append(LightMode).Append(":0;");
        _lightVariables = light.ToString();
        _darkVariables = darkText.ToString();
    }

    /// <summary>Gets the light colours as <c>--cfx-auto-*</c> properties, for rendering the SVG.</summary>
    internal SvgColorVariables Variables { get; }

    /// <summary>Gets the value of <see cref="ScopeAttribute"/> on the root element of the output.</summary>
    internal string Id => (_built ??= Build()).Id;

    /// <summary>Gets the scoped stylesheet: a plain CSS string, emitted in a <c>&lt;style&gt;</c> element.</summary>
    internal string StyleSheet => (_built ??= Build()).StyleSheet;

    /// <summary>Gets the <c>&lt;style&gt;</c> element carrying <see cref="StyleSheet"/>.</summary>
    internal string StyleElement => "<style data-cfx-auto-theme-style=\"" + Id + "\">" + StyleSheet + "</style>";

    /// <summary>Gets the root attributes for renderers that write markup as text, with a leading space.</summary>
    internal string RootAttributes => " " + Attribute + "=\"" + AttributeValue + "\" " + ScopeAttribute + "=\"" + Id + "\"";

    /// <summary>
    /// Returns the style for <paramref name="theme"/> when HTML output of a model in <paramref name="mode"/> should follow the
    /// viewer, which is only for <see cref="ThemeMode.Auto"/> without host colour variables: host colours always win.
    /// </summary>
    internal static AutoThemeStyle? ForHtml(VisualTheme theme, ThemeMode mode, SvgColorVariables? hostVariables) =>
        mode == ThemeMode.Auto && hostVariables == null ? new AutoThemeStyle(theme ?? throw new ArgumentNullException(nameof(theme))) : null;

    /// <summary>
    /// Adds declarations a renderer writes for each mode, such as page backgrounds or chrome custom properties. The renderer
    /// must not also write them inline, because inline declarations win over the stylesheet.
    /// </summary>
    /// <param name="selector">A selector relative to the scoped element: <c>&amp;</c> stands for it, for example <c>&amp;</c> or <c>&amp; .cfx-shell</c>.</param>
    /// <param name="declarations">Returns the declarations for <see cref="ThemeMode.Light"/> or <see cref="ThemeMode.Dark"/>.</param>
    /// <returns>The same instance.</returns>
    internal AutoThemeStyle WithRule(string selector, Func<ThemeMode, string> declarations) {
        if (selector == null || selector.IndexOf('&') < 0) throw new ArgumentException("The selector names the scoped element with '&'.", nameof(selector));
        _rules.Add((selector, declarations(ThemeMode.Light), declarations(ThemeMode.Dark)));
        _built = null;
        return this;
    }

    /// <summary>
    /// Adds a colour the renderer derives outside the theme tokens (for example story syntax colours), so value-mapped
    /// output (<see cref="SvgColorVariables.Apply"/>) follows the viewer for it too. It takes over an equal theme colour,
    /// so its dark value (a readable syntax colour) wins over the theme's.
    /// </summary>
    internal AutoThemeStyle WithColor(string name, ChartForgeX.Primitives.ChartColor light, ChartForgeX.Primitives.ChartColor dark) {
        var property = AutoPrefix + name;
        Variables.AddPreferred(property, light);
        _lightVariables += property + ":" + light.ToCss() + ";";
        _darkVariables += property + ":" + dark.ToCss() + ";";
        _built = null;
        return this;
    }

    /// <summary>Defines <see cref="PageBackground"/> per mode on the scoped element, for a page body that carries the scope.</summary>
    internal AutoThemeStyle WithPageBackground(Func<ThemeMode, string> background) =>
        WithRule("&", mode => PageBackground + ":" + background(mode));

    /// <summary>Writes the Auto property of a theme role, with its light colour as the fallback.</summary>
    internal static string TokenVar(VisualThemeColorToken token, ChartForgeX.Primitives.ChartColor light) {
        foreach (var (candidate, path, _) in TokenPaths) if (candidate == token) return Var(AutoName(path)!, light.ToCss());
        return light.ToCss();
    }

    /// <summary>Writes a reference to a property this style defines, with the light value as the fallback.</summary>
    internal static string Var(string property, string lightFallback) => "var(" + property + "," + lightFallback + ")";

    // Token-aware paints (topology) pass the status fills as their fallbacks, so the tokens name those same fills.
    private static readonly (VisualThemeColorToken Token, string Path, Func<VisualThemeColors, ChartForgeX.Primitives.ChartColor> Color)[] TokenPaths = {
        (VisualThemeColorToken.Background, "surface.page", c => c.Background), (VisualThemeColorToken.Surface, "surface.cardAlt", c => c.Surface),
        (VisualThemeColorToken.ElevatedSurface, "surface.card", c => c.ElevatedSurface), (VisualThemeColorToken.Foreground, "text.primary", c => c.Foreground),
        (VisualThemeColorToken.MutedForeground, "text.secondary", c => c.MutedForeground), (VisualThemeColorToken.Border, "surface.line", c => c.Border),
        (VisualThemeColorToken.Accent, "accent.base", c => c.Accent), (VisualThemeColorToken.Positive, "outcome.pass.fill", c => c.Status.Pass.Fill),
        (VisualThemeColorToken.Warning, "severity.medium.fill", c => c.Status.Medium.Fill), (VisualThemeColorToken.Negative, "severity.critical.fill", c => c.Status.Critical.Fill),
        (VisualThemeColorToken.Neutral, "outcome.neutral.fill", c => c.Status.Neutral.Fill), (VisualThemeColorToken.Maintenance, "state.maintenance.fill", c => c.Status.Maintenance.Fill),
        (VisualThemeColorToken.Info, "status.info", c => c.Info)
    };

    /// <summary>
    /// Returns <paramref name="theme"/> with its light colours naming the properties this style defines. A model prepared with it
    /// writes every theme colour as <c>var(--cfx-auto-*, light)</c> and keeps authored colours as they are, also when one of them
    /// equals a theme colour. A colour the theme sets to the same value in both modes, as Mermaid theme variables do, was chosen
    /// for the drawing and stays as written. Raster output and contrast still use the light channels.
    /// </summary>
    internal static VisualTheme Bind(VisualTheme theme) => theme.Configure(builder => {
        var light = builder.Light; var dark = builder.Dark;
        // The property already has the theme colour's own alpha, so the reference is opaque and its light channels are what the
        // reader sees: the colour over the page or card. A colour that paints nothing stays.
        var page = ChartForgeX.Rendering.ChartColorMath.CompositeOverOpaque(light.Background, ChartForgeX.Primitives.ChartColor.White);
        var card = ChartForgeX.Rendering.ChartColorMath.CompositeOverOpaque(light.Surface, page);
        ChartForgeX.Primitives.ChartColor Named(ChartForgeX.Primitives.ChartColor color, ChartForgeX.Primitives.ChartColor other, string path, ChartForgeX.Primitives.ChartColor? shown = null) =>
            color.A == 0 || color.CssVariable != null || color == other ? color
                : (shown ?? ChartForgeX.Rendering.ChartColorMath.CompositeOverOpaque(color, card)).WithCssVariable(AutoName(path)!);
        light.Background = Named(light.Background, dark.Background, "surface.page", page); light.Surface = Named(light.Surface, dark.Surface, "surface.cardAlt", card);
        light.ElevatedSurface = Named(light.ElevatedSurface, dark.ElevatedSurface, "surface.card"); light.Border = Named(light.Border, dark.Border, "surface.line");
        light.Foreground = Named(light.Foreground, dark.Foreground, "text.primary"); light.MutedForeground = Named(light.MutedForeground, dark.MutedForeground, "text.secondary");
        light.Accent = Named(light.Accent, dark.Accent, "accent.base");
    });

    /// <summary>Whether a colour follows the page, because <see cref="Bind"/> named it.</summary>
    internal static bool Follows(ChartForgeX.Primitives.ChartColor color) => color.CssVariable?.StartsWith(AutoPrefix, StringComparison.Ordinal) == true;

    /// <summary>Makes black or white text switch with the page on a following fill whose light and dark values need different ink.</summary>
    internal static ChartForgeX.Primitives.ChartColor InkOn(ChartForgeX.Primitives.ChartColor fill, ChartForgeX.Primitives.ChartColor ink, ChartForgeX.Primitives.ChartColor darkInk) =>
        !Follows(fill) || ink == darkInk ? ink : ink.WithCssVariable(ink == ChartForgeX.Primitives.ChartColor.White ? SvgColorVariables.LightWhiteInk : SvgColorVariables.LightBlackInk);

    /// <summary>
    /// Returns the style for a diagram that should follow the viewer, or null when the theme's text has one colour for both modes:
    /// such a palette, as in a Mermaid theme, suits a light card only.
    /// </summary>
    internal static AutoThemeStyle? ForDiagram(VisualTheme theme, bool followsViewer) =>
        followsViewer && theme.Resolve(ThemeMode.Light).Foreground != theme.Resolve(ThemeMode.Dark).Foreground ? new AutoThemeStyle(theme) : null;

    private static string? AutoName(string path) => AutoPrefix + SvgColorVariables.SharedRoleName(path).Substring(SharedPrefix.Length);

    private (string Id, string StyleSheet) Build() {
        var scope = "[" + ScopeAttribute + "=\"" + Placeholder + "\"]";
        var css = new StringBuilder();
        css.Append(scope).Append("{color-scheme:light dark;").Append(_lightVariables).Append('}');
        foreach (var rule in _rules) css.Append(rule.Selector.Replace("&", scope)).Append('{').Append(rule.Light).Append('}');
        css.Append("@media (prefers-color-scheme:dark){").Append(scope).Append('{').Append(_darkVariables).Append('}');
        foreach (var rule in _rules) css.Append(rule.Selector.Replace("&", scope)).Append('{').Append(rule.Dark).Append('}');
        css.Append('}');
        if (_surfaceShowsMode) css.Append("@supports (color:color(from red srgb-linear r g b)){").Append(scope).Append('{')
            .Append(SvgColorVariables.LightWhiteInk).Append(':').Append(SurfaceInk("(0.2126*r + 0.7152*g + 0.0722*b - 0.1791)", "var(" + LightMode + ")"))
            .Append(SvgColorVariables.LightBlackInk).Append(':').Append(SurfaceInk("(0.1791 - 0.2126*r - 0.7152*g - 0.0722*b)", "(1 - var(" + LightMode + "))")).Append("}}");
        var text = css.ToString();
        var name = "cfx-auto-" + Hash(text);
        return (name, text.Replace(Placeholder, name));
    }

    // White while the measure is positive, otherwise black. 0.1791 is the luminance on which both have the same contrast. A
    // transparent surface has no colour to measure, so the viewer's scheme decides there.
    private static string SurfaceInk(string measure, string whiteInScheme) {
        var channel = "clamp(0," + measure + "*alpha*1e6 + " + whiteInScheme + "*(1 - alpha),1)";
        return "color(from var(" + AutoName("surface.page") + ") srgb-linear " + channel + " " + channel + " " + channel + " / 1);";
    }

    // A theme whose pages are equally light in both modes does not tell them apart by its surface, so the viewer's scheme decides.
    private static bool CanBe(ChartForgeX.Primitives.ChartColor page, bool light) =>
        page.A == 0 || ChartForgeX.Rendering.ChartColorMath.AccessibleTextOnBackground(page).Equals(ChartForgeX.Primitives.ChartColor.Black) == light;

    // 1 in the light scheme and 0 in the dark one.
    private const string LightMode = AutoPrefix + "light-mode";

    internal static string Hash(string text) {
        unchecked {
            var hash = 14695981039346656037UL;
            foreach (var ch in text) { hash ^= ch; hash *= 1099511628211UL; }
            return hash.ToString("x16", CultureInfo.InvariantCulture).Substring(0, 12);
        }
    }
}
