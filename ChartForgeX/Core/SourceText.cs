using System;
using System.Collections.Generic;
using System.Text;

namespace ChartForgeX.Core;

/// <summary>The spelling rules the text parsers share.</summary>
internal static class SourceText {
    /// <summary>The letters and digits of a keyword in lower case, so <c>x-axis</c>, <c>X Axis</c> and <c>xAxis</c> are one key.</summary>
    internal static string Key(string? value) {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var key = new StringBuilder(value!.Length);
        foreach (var character in value) if (char.IsLetterOrDigit(character)) key.Append(char.ToLowerInvariant(character));
        return key.ToString();
    }

    /// <summary>The text inside one matching pair of double or single quotes, or the text itself.</summary>
    internal static string Unquote(string value) =>
        value.Length >= 2 && (value[0] is '"' or '\'') && value[value.Length - 1] == value[0] ? value.Substring(1, value.Length - 2) : value;

    /// <summary>The words between spaces and tabs.</summary>
    internal static List<string> Words(string value) => new(value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
}
