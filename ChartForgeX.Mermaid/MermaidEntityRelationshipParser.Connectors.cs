using System;
using System.Text.RegularExpressions;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidEntityRelationshipParser {
    private const string Cardinality = @"one\s+or\s+(?:zero|more|many)|zero\s+or\s+(?:one|more|many)|only\s+one|many(?:\([01]\))?|one|1\+|0\+|1";
    private static readonly Regex SymbolConnector = new(@"(?<left>\|\||\|o|\}o|\}\|)(?<line>--|\.\.|\.-|-\.)(?<right>\|\||o\||o\{|\|\{)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex WordConnector = new(@"(?<=\s)(?<left>" + Cardinality + @")\s+(?<line>optionally\s+to|to)\s+(?<right>" + Cardinality + @")(?=\s)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));

    /// <summary>Finds a relationship in symbol or word notation and reports its canonical symbol form.</summary>
    private static bool TryReadConnector(string text, out int index, out int length, out string connector) {
        index = length = 0; connector = string.Empty;
        var masked = MaskLiterals(text);
        var match = SymbolConnector.Match(masked);
        if (match.Success) connector = match.Groups["left"].Value + (match.Groups["line"].Value == "--" ? "--" : "..") + match.Groups["right"].Value;
        else {
            var label = RelationshipLabelSeparator(text);
            match = WordConnector.Match(label < 0 ? masked : masked.Substring(0, label) + " ");
            if (!match.Success) return false;
            connector = Symbol(match.Groups["left"].Value, source: true)
                + (match.Groups["line"].Value.StartsWith("o", StringComparison.OrdinalIgnoreCase) ? ".." : "--") + Symbol(match.Groups["right"].Value, source: false);
        }
        index = match.Index; length = match.Length;
        return true;
    }

    private static string Symbol(string words, bool source) {
        switch (Regex.Replace(words, @"\s+", " ").ToLowerInvariant()) {
            case "one or zero": case "zero or one": return source ? "|o" : "o|";
            case "one or more": case "one or many": case "1+": case "many(1)": return source ? "}|" : "|{";
            case "only one": case "one": case "1": return "||";
            default: return source ? "}o" : "o{";
        }
    }

    // Quoted names and bracketed aliases are caption text, never relationship notation.
    private static string MaskLiterals(string text) {
        var masked = text.ToCharArray(); var quote = '\0'; var brackets = 0;
        for (var index = 0; index < masked.Length; index++) {
            var ch = text[index];
            if (quote != '\0') {
                masked[index] = '_';
                if (ch == '\\' && index + 1 < masked.Length) masked[++index] = '_';
                else if (ch == quote) quote = '\0';
            } else if (ch is '"' or '`') { quote = ch; masked[index] = '_'; }
            else if (ch == '[') { brackets++; masked[index] = '_'; }
            else if (ch == ']') { brackets--; masked[index] = '_'; }
            else if (brackets > 0) masked[index] = '_';
        }
        return new string(masked);
    }
}
