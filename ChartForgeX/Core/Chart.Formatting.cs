using System;
using System.Globalization;

namespace ChartForgeX.Core;

public sealed partial class Chart {

    /// <summary>
    /// Localises the chart's dates and times: time-axis labels, tooltips and accessible names use the culture's date and
    /// time patterns. The invariant culture restores ISO dates.
    /// </summary>
    /// <remarks>
    /// Numbers keep their value format; pass the culture to it as well, for example
    /// <c>WithValueFormat(ChartValueFormat.Number("0.#", culture))</c>.
    /// </remarks>
    public Chart Culture(CultureInfo culture) {
        if (culture == null) throw new ArgumentNullException(nameof(culture));
        var copy = culture.Name.Length == 0 ? null : CultureInfo.ReadOnly((CultureInfo)culture.Clone());
        foreach (var axis in new[] { Options.XAxis, Options.YAxis, Options.SecondaryXAxis, Options.SecondaryYAxis }) axis.Culture = copy;
        return this;
    }
}

public sealed partial class ChartOptions {
    private ChartValueFormat _valueFormat = ChartValueFormat.ExistingValue;

    /// <summary>Gets or sets the shared numeric display policy. Existing chart defaults retain grouped values below ten thousand.</summary>
    public ChartValueFormat ValueFormat {
        get => _valueFormat;
        set => _valueFormat = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Gets or sets the unit appended to values in tooltips, readouts and accessible names and to the single reading of a gauge, progress or bullet chart, or null for none.</summary>
    public string? ValueUnit { get; set; }

    /// <summary>Appends <see cref="ValueUnit"/> to a value written by <paramref name="format"/>: "%" and other symbols attach directly, words follow a space; a value that already ends with the unit is unchanged.</summary>
    internal string WithUnit(string formatted, ChartValueFormat? format) => AppendUnit(formatted, ValueUnit, format);

    // The unit must stand on its own: "12 ms" ends with "ms" but not with the unit "s".
    private static bool EndsWithUnit(string text, string unit) =>
        text.EndsWith(unit, StringComparison.Ordinal) && (text.Length == unit.Length || !char.IsLetter(unit[0]) || !char.IsLetter(text[text.Length - unit.Length - 1]));

    // "1B" in a shortened format is a billion, not one byte: its k, M or B belongs to the number.
    private static bool EndsWithMagnitude(string text, string unit, ChartValueFormat? format) => format?.ShortensValues == true
        && (unit is "k" or "M" or "B") && text.Length > 1 && char.IsDigit(text[text.Length - 2]);

    internal static string AppendUnit(string formatted, string? unit, ChartValueFormat? format) {
        // A value format that already writes the unit ("12.5 ms") keeps a single copy.
        // ValueUnit is a public setter and portable data can carry it, so a blank unit means no unit here too.
        if (string.IsNullOrWhiteSpace(unit) || formatted.Length == 0) return formatted;
        unit = unit!.Trim();
        var text = formatted.TrimEnd();
        if (EndsWithUnit(text, unit) && !EndsWithMagnitude(text, unit, format)) return formatted;
        return formatted + (unit.Length == 1 && !char.IsLetterOrDigit(unit[0]) ? unit : " " + unit);
    }
}
