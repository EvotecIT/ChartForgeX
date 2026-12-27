using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ChartForgeX.Rendering;

/// <summary>
/// Finds how a reader can write a block's texts again from the raw values: a number rule ("one decimal and ms") or, where no rule
/// writes the exact text, an entry of the shared dictionary. Every rule is checked against every text it replaces.
/// </summary>
internal sealed class ChartDataTexts {
    private const int MaximumRules = 8;
    private readonly Dictionary<string, int> _index = new(StringComparer.Ordinal);
    private readonly List<string> _texts = new();
    private readonly List<ChartDataNumberRule> _rules = new();
    private readonly (string Decimal, string Group)[] _marks;

    internal ChartDataTexts(CultureInfo culture) {
        var format = culture.NumberFormat;
        _marks = new[] { (".", ","), (format.NumberDecimalSeparator, format.NumberGroupSeparator), (".", "") }.Distinct().ToArray();
    }

    internal IReadOnlyList<string> Texts => _texts;
    internal IReadOnlyList<ChartDataNumberRule> Rules => _rules;

    /// <summary>Returns the dictionary entry of a text.</summary>
    internal int Entry(string text) {
        if (_index.TryGetValue(text, out var index)) return index;
        _index.Add(text, index = _texts.Count);
        _texts.Add(text);
        return index;
    }

    /// <summary>Returns a reference for each text: a dictionary entry, or <c>-1 - rule</c>.</summary>
    internal int[] Numbers(IReadOnlyList<double> values, IReadOnlyList<string> texts) {
        var rules = Candidates(values, texts);
        var chosen = new ChartDataNumberRule?[values.Count];
        var uses = new Dictionary<ChartDataNumberRule, int>();
        for (var index = 0; index < chosen.Length; index++)
            foreach (var rule in rules) {
                if (rule.Write(values[index]) != texts[index]) continue;
                chosen[index] = rule;
                uses[rule] = uses.TryGetValue(rule, out var count) ? count + 1 : 1;
                break;
            }
        var references = new int[chosen.Length];
        for (var index = 0; index < chosen.Length; index++)
            references[index] = chosen[index] is { } rule && (uses[rule] > 2 || _rules.Contains(rule)) ? -1 - Rule(rule) : Entry(texts[index]);
        return references;
    }

    private int Rule(ChartDataNumberRule rule) {
        var index = _rules.IndexOf(rule);
        if (index >= 0) return index;
        _rules.Add(rule);
        return _rules.Count - 1;
    }

    private List<ChartDataNumberRule> Candidates(IReadOnlyList<double> values, IReadOnlyList<string> texts) {
        var shapes = new Dictionary<(string Prefix, string Suffix, int Shift, int Marks), Shape>();
        for (var index = 0; index < values.Count; index++) {
            var text = texts[index];
            var first = text.IndexOfAny(Digits);
            if (first < 0 || values[index] == 0) continue;
            var last = text.LastIndexOfAny(Digits);
            var prefixEnd = first > 0 && text[first - 1] == '-' ? first - 1 : first;
            for (var marks = 0; marks < _marks.Length; marks++) {
                var (mark, group) = _marks[marks];
                var core = text.Substring(first, last - first + 1);
                var grouped = group.Length > 0 && core.IndexOf(group, StringComparison.Ordinal) >= 0;
                if (grouped) core = core.Replace(group, string.Empty);
                var point = core.IndexOf(mark, StringComparison.Ordinal);
                var plain = point < 0 ? core : core.Substring(0, point) + "." + core.Substring(point + mark.Length);
                if (!plain.All(character => character is >= '0' and <= '9' or '.')
                    || !double.TryParse(plain, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) || number == 0) continue;
                var shift = Math.Round(Math.Log10(number / Math.Abs(values[index])));
                if (Math.Abs(shift) > 12) continue;
                var key = (text.Substring(0, prefixEnd), text.Substring(last + 1), (int)shift, marks);
                if (!shapes.TryGetValue(key, out var shape)) shapes.Add(key, shape = new Shape());
                var decimals = point < 0 ? 0 : plain.Length - point - 1;
                shape.Count++;
                shape.Minimum = Math.Min(shape.Minimum, decimals);
                shape.Maximum = Math.Max(shape.Maximum, decimals);
                shape.Grouped |= grouped;
            }
        }
        // A rule another series already uses costs nothing more, so it is tried first.
        return _rules.Concat(shapes.Where(entry => entry.Value.Count > 2 && entry.Value.Maximum <= 9).OrderByDescending(entry => entry.Value.Count).ThenBy(entry => entry.Key.Marks)
            .Select(entry => new ChartDataNumberRule(entry.Key.Prefix, entry.Key.Suffix, entry.Value.Maximum, entry.Key.Shift, entry.Value.Minimum < entry.Value.Maximum,
                _marks[entry.Key.Marks].Decimal, entry.Value.Grouped ? _marks[entry.Key.Marks].Group : string.Empty))).Distinct().Take(MaximumRules).ToList();
    }

    private static readonly char[] Digits = "0123456789".ToCharArray();

    private sealed class Shape {
        internal int Count, Maximum;
        internal int Minimum = int.MaxValue;
        internal bool Grouped;
    }
}

/// <summary>Writes a value as the block reader does: shifted by a power of ten, with fixed or trimmed decimals, between two literal texts.</summary>
internal sealed class ChartDataNumberRule : IEquatable<ChartDataNumberRule> {
    internal ChartDataNumberRule(string prefix, string suffix, int decimals, int shift, bool trim, string mark, string group) {
        Prefix = prefix; Suffix = suffix; Decimals = decimals; Shift = shift; Trim = trim;
        // Whole numbers have no decimal mark to keep apart.
        Mark = decimals == 0 ? "." : mark; Group = group;
    }

    internal string Prefix { get; }
    internal string Suffix { get; }
    internal int Decimals { get; }
    internal int Shift { get; }
    internal bool Trim { get; }
    internal string Mark { get; }
    internal string Group { get; }

    /// <summary>Returns the text, or null where a reader's own rounding might differ.</summary>
    internal string? Write(double value) {
        var shifted = Shift < 0 ? value / Power(-Shift) : value * Power(Shift);
        var scaled = Math.Abs(shifted) * Power(Decimals);
        var whole = Math.Round(scaled);
        // A whole number is exact as far as 2^53; a fraction only while its last digit is well above the rounding of the value.
        if (!(scaled < (shifted == Math.Truncate(shifted) ? 9007199254740992 : 1e9)) || Math.Abs(scaled - whole) > .499999) return null;
        var digits = ((long)whole).ToString(CultureInfo.InvariantCulture).PadLeft(Decimals + 1, '0');
        var fraction = digits.Substring(digits.Length - Decimals);
        if (Trim) fraction = fraction.TrimEnd('0');
        var text = new StringBuilder(digits, 0, digits.Length - Decimals, 32);
        if (Group.Length > 0) for (var at = text.Length - 3; at > 0; at -= 3) text.Insert(at, Group);
        if (fraction.Length > 0) text.Append(Mark).Append(fraction);
        return Prefix + (shifted < 0 ? "-" : string.Empty) + text + Suffix;
    }

    /// <summary>Returns an exact power of ten.</summary>
    internal static double Power(int exponent) {
        var result = 1d;
        for (var index = 0; index < exponent; index++) result *= 10;
        return result;
    }

    public bool Equals(ChartDataNumberRule? other) => other != null && Prefix == other.Prefix && Suffix == other.Suffix && Decimals == other.Decimals
        && Shift == other.Shift && Trim == other.Trim && Mark == other.Mark && Group == other.Group;
    public override bool Equals(object? obj) => Equals(obj as ChartDataNumberRule);
    public override int GetHashCode() => unchecked((Prefix.GetHashCode() * 397 ^ Suffix.GetHashCode()) * 397 ^ Decimals * 31 ^ Shift);
}

/// <summary>Writes instants as the block reader does: the zone's offsets, a numeric date pattern, the zone label and, in a repeated hour, the offset.</summary>
internal sealed class ChartDataTimeRule {
    private const long UnixEpochTicks = 621355968000000000;
    private const string Fields = "YMNDEHIms";
    private readonly string _zone;
    private readonly string? _minutes;
    private readonly string? _seconds;

    private ChartDataTimeRule(string zone, IReadOnlyList<(long From, double Minutes)> offsets, string? minutes, string? seconds) {
        _zone = zone; Offsets = offsets; _minutes = minutes; _seconds = seconds;
    }

    /// <summary>Gets each offset in minutes and the Unix milliseconds from which it applies.</summary>
    internal IReadOnlyList<(long From, double Minutes)> Offsets { get; }

    /// <summary>Gets the patterns without and, when an instant needs it, with seconds.</summary>
    internal IReadOnlyList<string> Patterns(bool seconds) => seconds ? new[] { _minutes!, _seconds! } : new[] { _minutes! };

    /// <summary>Returns the Unix time of an instant in tenths of a millisecond, the time axis resolution.</summary>
    internal static long Unix(double value) => (Primitives.ChartDateTime.FromOrderedOaDate(value).Ticks - UnixEpochTicks) / 1000;

    internal static ChartDataTimeRule? Create(Core.ChartAxis axis, double minimum, double maximum) {
        var minutes = Pattern(ChartTimeScale.DateTimePattern(axis, false), axis);
        var seconds = Pattern(ChartTimeScale.DateTimePattern(axis, true), axis);
        if (minutes == null || seconds == null) return null;
        var zone = axis.TimeZone ?? TimeZoneInfo.Utc;
        IReadOnlyList<(long, double)> offsets = Array.Empty<(long, double)>();
        if (!zone.Equals(TimeZoneInfo.Utc)) {
            if (ChartTimeZoneFacts.TryCapture(zone, minimum, maximum) is not { } facts) return null;
            // The offset that applies before the first instant, and every later change near the instants.
            const long margin = 14400000;
            var first = Unix(minimum) / 10 - margin;
            var last = Unix(maximum) / 10 + margin;
            offsets = facts.Offsets.Where((entry, index) => entry.FromMilliseconds <= last
                && (index + 1 == facts.Offsets.Count || facts.Offsets[index + 1].FromMilliseconds > first)).ToArray();
        }
        return new ChartDataTimeRule(ChartTimeScale.ZoneDesignator(axis), offsets, minutes, seconds);
    }

    /// <summary>Returns the text of an instant in tenths of a millisecond.</summary>
    internal string Write(long tenths, out bool seconds) {
        seconds = false;
        if (tenths % 10000 != 0) return string.Empty;
        var milliseconds = tenths / 10;
        var offset = 0d;
        var repeated = false;
        for (var index = 0; index < Offsets.Count; index++) {
            if (index == 0 || Offsets[index].From <= milliseconds) offset = Offsets[index].Minutes;
            var span = index == 0 ? 0 : (Offsets[index - 1].Minutes - Offsets[index].Minutes) * 60000;
            repeated |= span > 0 && milliseconds >= Offsets[index].From - span && milliseconds < Offsets[index].From + span;
        }
        var ticks = UnixEpochTicks + tenths * 1000 + (long)(offset * TimeSpan.TicksPerMinute);
        if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks) return string.Empty;
        var local = new DateTime(ticks);
        seconds = local.Second != 0;
        var text = new StringBuilder();
        foreach (var character in seconds ? _seconds! : _minutes!) {
            switch (character) {
                case 'Y': Append(text, local.Year, 4); break;
                case 'M': Append(text, local.Month, 2); break;
                case 'N': Append(text, local.Month, 1); break;
                case 'D': Append(text, local.Day, 2); break;
                case 'E': Append(text, local.Day, 1); break;
                case 'H': Append(text, local.Hour, 2); break;
                case 'I': Append(text, local.Hour, 1); break;
                case 'm': Append(text, local.Minute, 2); break;
                case 's': Append(text, local.Second, 2); break;
                default: text.Append(character); break;
            }
        }
        text.Append(' ').Append(_zone);
        if (repeated) {
            text.Append(offset < 0 ? " -" : " +");
            Append(text, (int)Math.Abs(offset) / 60, 2); text.Append(':'); Append(text, (int)Math.Abs(offset) % 60, 2);
        }
        return text.ToString();
    }

    private static void Append(StringBuilder text, int number, int width) => text.Append(number.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0'));

    // Numeric fields only; names, designators and other patterns stay in the dictionary.
    private static string? Pattern(string pattern, Core.ChartAxis axis) {
        var format = ChartTimeScale.LabelCulture(axis).DateTimeFormat;
        var result = new StringBuilder();
        for (var index = 0; index < pattern.Length; index++) {
            var character = pattern[index];
            if (character is '\'' or '"') {
                var close = pattern.IndexOf(character, index + 1);
                if (close < 0) return null;
                if (!Literal(result, pattern.Substring(index + 1, close - index - 1))) return null;
                index = close;
            } else if (character == '\\') {
                if (++index == pattern.Length || !Literal(result, pattern[index].ToString())) return null;
            } else if (char.IsLetter(character)) {
                var end = index;
                while (end < pattern.Length && pattern[end] == character) end++;
                var field = pattern.Substring(index, end - index) switch {
                    "yyyy" => "Y", "MM" => "M", "M" => "N", "dd" => "D", "d" => "E", "HH" => "H", "H" => "I", "mm" => "m", "ss" => "s", _ => null
                };
                if (field == null) return null;
                result.Append(field);
                index = end - 1;
            } else if (!Literal(result, character == '/' ? format.DateSeparator : character == ':' ? format.TimeSeparator : character.ToString())) return null;
        }
        return result.ToString();
    }

    private static bool Literal(StringBuilder result, string text) {
        if (text.IndexOfAny(Fields.ToCharArray()) >= 0) return false;
        result.Append(text);
        return true;
    }
}
