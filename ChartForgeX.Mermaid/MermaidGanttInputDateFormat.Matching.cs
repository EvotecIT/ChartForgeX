using System;
using System.Collections.Generic;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidGanttInputDateFormat {
    // No configured date comes near this length. It bounds the work for a letter or Unix field.
    private const int MaximumInputLength = 1024;

    /// <summary>
    /// Splits the input into one text per field, preferring the longest text for earlier fields. Every field and position
    /// is tried once, so the work is bounded by the lengths and the answer never depends on how busy the machine is.
    /// </summary>
    private static string[]? MatchFields(string input, List<Part> fields) {
        if (input.Length > MaximumInputLength) return null;
        var texts = new string[fields.Count]; var failed = new bool[fields.Count * (input.Length + 1)];
        return Match(0, 0) ? texts : null;

        bool Match(int field, int start) {
            if (field == fields.Count) return start == input.Length;
            if (failed[field * (input.Length + 1) + start]) return false;
            var part = fields[field];
            if (part.Token == null) {
                if (string.CompareOrdinal(input, start, part.Text, 0, part.Text.Length) == 0 && Take(part.Text.Length)) return true;
            } else foreach (var length in FieldLengths(input, start, part.Token)) if (Take(length)) return true;
            failed[field * (input.Length + 1) + start] = true;
            return false;

            bool Take(int length) {
                if (!Match(field + 1, start + length)) return false;
                texts[field] = input.Substring(start, length);
                return true;
            }
        }
    }

    /// <summary>The lengths a field can take at a position, longest first.</summary>
    private static IEnumerable<int> FieldLengths(string input, int start, string token) {
        char At(int index) => index < input.Length ? input[index] : '\0';
        bool Digit(int index) => At(index) is >= '0' and <= '9';
        int Digits(int index, int maximum) { var count = 0; while (count < maximum && Digit(index + count)) count++; return count; }
        switch (token) {
            case "MMM": case "MMMM":
                var letters = 0;
                while (At(start + letters) is >= 'A' and <= 'Z' or >= 'a' and <= 'z') letters++;
                for (; letters > 0; letters--) yield return letters;
                break;
            case "Q": if (At(start) is >= '1' and <= '4') yield return 1; break;
            case "Do":
                var day = Digits(start, 2);
                if (day > 0 && start + day + 2 <= input.Length && input.Substring(start + day, 2) is "st" or "nd" or "rd" or "th") yield return day + 2;
                break;
            case "Z": case "ZZ":
                if (At(start) == 'Z') yield return 1;
                else if (At(start) is '+' or '-' && Digits(start + 1, 2) == 2) {
                    var colon = At(start + 3) == ':' ? 1 : 0;
                    if (Digits(start + 3 + colon, 2) == 2) yield return 5 + colon;
                }
                break;
            case "A": if (At(start) is 'A' or 'P' && At(start + 1) == 'M') yield return 2; break;
            case "a": if (At(start) is 'a' or 'p' && At(start + 1) == 'm') yield return 2; break;
            case "X": case "x":
                var sign = At(start) is '+' or '-' ? 1 : 0; var whole = Digits(start + sign, input.Length);
                if (whole == 0) break;
                if (At(start + sign + whole) == '.')
                    for (var fraction = Digits(start + sign + whole + 1, input.Length); fraction > 0; fraction--) yield return sign + whole + 1 + fraction;
                for (; whole > 0; whole--) yield return sign + whole;
                break;
            default:
                var (minimum, maximum) = token switch {
                    "YYYY" => (4, 4), "SSS" => (3, 3), "S" => (1, 1), "DDD" or "DDDD" => (1, 3), _ => token.Length == 2 ? (2, 2) : (1, 2)
                };
                for (var count = Digits(start, maximum); count >= minimum; count--) yield return count;
                break;
        }
    }
}
