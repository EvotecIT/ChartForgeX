using System;
using System.Globalization;

namespace ChartForgeX.Primitives;

/// <summary>
/// Represents an RGBA color with an optional page CSS custom property used by SVG rendering.
/// </summary>
public readonly partial struct ChartColor {
    /// <summary>
    /// Gets the red channel.
    /// </summary>
    public readonly byte R;

    /// <summary>
    /// Gets the green channel.
    /// </summary>
    public readonly byte G;

    /// <summary>
    /// Gets the blue channel.
    /// </summary>
    public readonly byte B;

    /// <summary>
    /// Gets the alpha channel.
    /// </summary>
    public readonly byte A;

    /// <summary>Gets the explicitly named CSS custom property, or null for a literal color.</summary>
    public string? CssVariable { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChartColor"/> struct.
    /// </summary>
    /// <param name="r">The red channel.</param>
    /// <param name="g">The green channel.</param>
    /// <param name="b">The blue channel.</param>
    /// <param name="a">The alpha channel.</param>
    public ChartColor(byte r, byte g, byte b, byte a = 255) { R = r; G = g; B = b; A = a; CssVariable = null; }

    /// <summary>
    /// Creates an opaque RGB color.
    /// </summary>
    /// <param name="r">The red channel.</param>
    /// <param name="g">The green channel.</param>
    /// <param name="b">The blue channel.</param>
    /// <returns>An opaque chart color.</returns>
    public static ChartColor FromRgb(byte r, byte g, byte b) => new(r, g, b, 255);

    /// <summary>
    /// Creates a color from explicit alpha, red, green, and blue channels.
    /// </summary>
    /// <param name="a">The alpha channel.</param>
    /// <param name="r">The red channel.</param>
    /// <param name="g">The green channel.</param>
    /// <param name="b">The blue channel.</param>
    /// <returns>A chart color.</returns>
    public static ChartColor FromArgb(byte a, byte r, byte g, byte b) => new(r, g, b, a);

    /// <summary>
    /// Creates a color from a packed 0xAARRGGBB value.
    /// </summary>
    /// <param name="argb">The packed ARGB color.</param>
    /// <returns>A chart color.</returns>
    public static ChartColor FromArgb(uint argb) => new((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24));

    /// <summary>
    /// Creates a color from a packed 0xAARRGGBB value.
    /// </summary>
    /// <param name="argb">The packed ARGB color.</param>
    /// <returns>A chart color.</returns>
    public static ChartColor FromArgb(int argb) => FromArgb(unchecked((uint)argb));

    /// <summary>
    /// Creates a color with an explicit alpha channel.
    /// </summary>
    /// <param name="r">The red channel.</param>
    /// <param name="g">The green channel.</param>
    /// <param name="b">The blue channel.</param>
    /// <param name="a">The alpha channel.</param>
    /// <returns>A chart color.</returns>
    public static ChartColor FromRgba(byte r, byte g, byte b, byte a) => new(r, g, b, a);

    /// <summary>
    /// Creates a color from a packed 0xRRGGBBAA value.
    /// </summary>
    /// <param name="rgba">The packed RGBA color.</param>
    /// <returns>A chart color.</returns>
    public static ChartColor FromRgba(uint rgba) => new((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba);

    /// <summary>
    /// Creates a copy of this color with a different alpha channel, retaining its CSS custom property if present.
    /// </summary>
    /// <param name="alpha">The alpha channel.</param>
    /// <returns>A chart color with the requested alpha channel.</returns>
    public ChartColor WithAlpha(byte alpha) => new(R, G, B, alpha, CssVariable);

    /// <summary>
    /// Creates a copy of this color with opacity expressed as a unit interval.
    /// </summary>
    /// <param name="opacity">The opacity from zero to one.</param>
    /// <returns>A chart color with the requested opacity.</returns>
    public ChartColor WithOpacity(double opacity) {
        if (double.IsNaN(opacity) || double.IsInfinity(opacity) || opacity < 0 || opacity > 1) throw new ArgumentOutOfRangeException(nameof(opacity), opacity, "Opacity must be between zero and one.");
        return WithAlpha((byte)Math.Round(opacity * 255));
    }

    /// <summary>
    /// Creates a color from #RGB, #RGBA, #RRGGBB, or #RRGGBBAA notation.
    /// </summary>
    /// <param name="hex">The hexadecimal color string.</param>
    /// <returns>A chart color.</returns>
    public static ChartColor FromHex(string hex) {
        if (string.IsNullOrWhiteSpace(hex)) throw new ArgumentException("Hex color must not be empty.", nameof(hex));
        var value = hex.Trim();
        int start = value[0] == '#' ? 1 : 0;
        int length = value.Length - start;
        if (length is 3 or 4 or 6 or 8) {
            int stride = length <= 4 ? 1 : 2;
            byte Channel(int offset) {
                int index = start + offset * stride;
                return ParseHexByte(value[index], value[index + stride - 1], nameof(hex));
            }
            return new ChartColor(Channel(0), Channel(1), Channel(2), length is 4 or 8 ? Channel(3) : (byte)255);
        }

        throw new ArgumentException("Hex color must use #RGB, #RGBA, #RRGGBB, or #RRGGBBAA notation.", nameof(hex));
    }

    /// <summary>
    /// Attempts to create a color from #RGB, #RGBA, #RRGGBB, or #RRGGBBAA notation.
    /// </summary>
    /// <param name="hex">The hexadecimal color string.</param>
    /// <param name="color">The parsed chart color.</param>
    /// <returns>True when parsing succeeds.</returns>
    public static bool TryFromHex(string? hex, out ChartColor color) {
        color = default;
        if (string.IsNullOrWhiteSpace(hex)) return false;
        return TryFromHexCore(hex!.Trim(), out color);
    }

    // Decides without an exception whenever the answer is certain: a length FromHex rejects, a short form with a
    // non-hex digit, or a channel with no hex digit at all. Only a channel that mixes one hex digit with another
    // character, which the framework parser may accept as padding, still takes the original parsing path.
    private static bool TryFromHexCore(string trimmed, out ChartColor color) {
        color = default;
        var start = trimmed[0] == '#' ? 1 : 0;
        var length = trimmed.Length - start;
        if (length is not (3 or 4 or 6 or 8)) return false;
        var certain = true;
        if (length is 3 or 4) {
            for (var i = start; i < trimmed.Length; i++) {
                if (!IsHexDigit(trimmed[i])) return false;
            }
        } else {
            for (var i = start; i < trimmed.Length; i += 2) {
                var first = IsHexDigit(trimmed[i]);
                var second = IsHexDigit(trimmed[i + 1]);
                if (!first && !second) return false;
                certain &= first && second;
            }
        }

        if (certain) {
            color = FromHex(trimmed);
            return true;
        }

        try {
            color = FromHex(trimmed);
            return true;
        } catch (ArgumentException) {
            return false;
        }
    }

    private static bool IsHexDigit(char value) => value is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';

    /// <summary>
    /// Parses a named color or a hexadecimal color string.
    /// </summary>
    /// <param name="value">The named color or hexadecimal color string.</param>
    /// <returns>A chart color.</returns>
    public static ChartColor Parse(string value) {
        if (TryParse(value, out var color)) return color;
        throw new ArgumentException("Color must be a known ChartForgeX color name or use #RGB, #RGBA, #RRGGBB, or #RRGGBBAA notation.", nameof(value));
    }

    /// <summary>
    /// Attempts to parse a named color or a hexadecimal color string.
    /// </summary>
    /// <param name="value">The named color or hexadecimal color string.</param>
    /// <param name="color">The parsed chart color.</param>
    /// <returns>True when parsing succeeds.</returns>
    public static bool TryParse(string? value, out ChartColor color) {
        color = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var trimmed = value!.Trim();
        if (ChartColors.TryGet(trimmed, out color)) return true;
        return TryFromHexCore(trimmed, out color);
    }

    /// <summary>
    /// Converts the fallback color to a hexadecimal RGB string, without its CSS custom property.
    /// </summary>
    /// <returns>A CSS-compatible hexadecimal color string.</returns>
    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

    /// <summary>
    /// Converts the fallback color to a hexadecimal RGBA string, without its CSS custom property.
    /// </summary>
    /// <returns>A CSS-compatible hexadecimal color string with alpha.</returns>
    public string ToHexRgba() => $"#{R:X2}{G:X2}{B:X2}{A:X2}";

    /// <summary>
    /// Converts the color to a packed 0xAARRGGBB value.
    /// </summary>
    /// <returns>The packed ARGB color.</returns>
    public uint ToArgb() => ((uint)A << 24) | ((uint)R << 16) | ((uint)G << 8) | B;

    /// <summary>
    /// Converts the color to a packed 0xAARRGGBB signed integer.
    /// </summary>
    /// <returns>The packed ARGB color as a signed integer.</returns>
    public int ToArgbInt32() => unchecked((int)ToArgb());

    /// <summary>
    /// Converts the color to a packed 0xRRGGBBAA value.
    /// </summary>
    /// <returns>The packed RGBA color.</returns>
    public uint ToRgba() => ((uint)R << 24) | ((uint)G << 16) | ((uint)B << 8) | A;

    /// <summary>
    /// Deconstructs the color into red, green, blue, and alpha channels.
    /// </summary>
    /// <param name="r">The red channel.</param>
    /// <param name="g">The green channel.</param>
    /// <param name="b">The blue channel.</param>
    /// <param name="a">The alpha channel.</param>
    public void Deconstruct(out byte r, out byte g, out byte b, out byte a) {
        r = R;
        g = G;
        b = B;
        a = A;
    }

    /// <summary>
    /// Converts the color to a CSS color string.
    /// </summary>
    /// <returns>A hexadecimal or rgba CSS color string, or the directly named custom property with its fallback.</returns>
    public string ToCss() => CssVariable == null ? FallbackCss() : VariableCss();

    /// <summary>
    /// Gets a fully transparent color.
    /// </summary>
    public static ChartColor Transparent => new(0,0,0,0);

    /// <summary>
    /// Gets opaque white.
    /// </summary>
    public static ChartColor White => new(255,255,255);

    /// <summary>
    /// Gets opaque black.
    /// </summary>
    public static ChartColor Black => new(0,0,0);

    private static byte ParseHexByte(char first, char second, string parameterName) {
        static int Digit(char c) => c switch {
            >= '0' and <= '9' => c - '0',
            >= 'a' and <= 'f' => c - 'a' + 10,
            >= 'A' and <= 'F' => c - 'A' + 10,
            _ => -1
        };
        int high = Digit(first), low = Digit(second);
        if ((high | low) >= 0) return (byte)((high << 4) | low);

        // Preserve the framework parser's handling of padded channels on every target.
        string value = new string(new[] { first, second });
        if (!byte.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsed)) {
            throw new ArgumentException("Hex color contains invalid characters.", parameterName);
        }

        return parsed;
    }
}
