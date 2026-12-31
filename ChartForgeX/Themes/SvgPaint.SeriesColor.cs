using System;
using System.Text;
using ChartForgeX.Primitives;

namespace ChartForgeX.Themes;

internal readonly partial struct SvgPaint {
    /// <summary>Gets the role a plain or opaque token was written for.</summary>
    internal bool HasRole(SvgColorRole role) => Value is { Length: > 3 } value && value[0] == Start && (value[1] is 'P' or 'R' && value[2] == Digit(role)
        || value[1] == 'T' && value.Length > 10 && value[10] == Digit(role));

    /// <summary>Finds the categorical colour behind a paint, through opacity wrappers and tints, so a legend key, a line and its wash agree.</summary>
    internal bool TrySeriesColor(out ChartColor color) => TryRoleColor(Value, SvgColorRole.Series, 0, out color);

    /// <summary>Finds the severity, outcome or state colour behind a paint, through opacity wrappers and tints.</summary>
    internal bool TryStatusColor(out ChartColor color) => TryRoleColor(Value, SvgColorRole.Status, 0, out color);

    private static bool TryRoleColor(string? token, SvgColorRole role, int depth, out ChartColor color) {
        color = default;
        if (token == null || token.Length < 3 || depth > 32 || token[0] != Start || TokenLength(token, 0) != token.Length) return false;
        var body = token.Substring(2, token.Length - 3);
        switch (token[1]) {
            case 'S': color = Color(body, 0); return role == SvgColorRole.Series;
            case 'P':
            case 'R': color = Color(body, 1); return Role(body[0]) == role;
            case 'V': color = Color(body, 0); return role == SvgColorRole.Series;
            case 'O': return TryRoleColor(Decode(body.Substring(8, body.IndexOf(':') - 8)), role, depth + 1, out color);
            case 'M':
                if (Role(body[8]) == role) { color = Color(body, 9); return true; }
                if (Role(body[17]) == role) { color = Color(body, 18); return true; }
                return false;
            case 'N':
                var parts = body.Substring(8).Split(':');
                return TryRoleColor(Decode(parts[0]), role, depth + 1, out color) || TryRoleColor(Decode(parts[1]), role, depth + 1, out color);
            default: return false;
        }
    }

    private static string? Decode(string source) {
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(source)); }
        catch (FormatException) { return null; }
    }
}
