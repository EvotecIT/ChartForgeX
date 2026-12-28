using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChartForgeX.Svg;

internal sealed class SvgMarkupWriter {
    private readonly StringBuilder _builder;
    private readonly int _maximumCharacters;
    private readonly Func<long, Exception>? _overflowFactory;
    private readonly Stack<string> _elements = new();
    private string? _pendingElement;

    public SvgMarkupWriter() : this(1024) { }

    public SvgMarkupWriter(int capacity, int maximumCharacters = int.MaxValue) : this(capacity, maximumCharacters, null) { }

    internal SvgMarkupWriter(int capacity, int maximumCharacters, Func<long, Exception>? overflowFactory) {
        _overflowFactory = overflowFactory;
        if (maximumCharacters < 1) throw new ArgumentOutOfRangeException(nameof(maximumCharacters));
        _maximumCharacters = maximumCharacters;
        _builder = new StringBuilder(Math.Min(maximumCharacters, Math.Max(16, capacity)));
    }

    /// <summary>Writes straight into <paramref name="target"/>; finish with <see cref="Complete"/> instead of <see cref="Build"/>.</summary>
    public SvgMarkupWriter(StringBuilder target) {
        _builder = target ?? throw new ArgumentNullException(nameof(target));
        _maximumCharacters = int.MaxValue;
    }

    /// <summary>
    /// Writes the markup as an XML writer serializes the parsed document: a space before <c>/&gt;</c>, hexadecimal references
    /// for attribute whitespace and the platform's line ends in text.
    /// </summary>
    internal bool WritesParsedForm { get; set; }

    public SvgMarkupWriter StartElement(string name) {
        EnsureNoPendingStartTag();
        ValidateName(name, nameof(name));
        ReserveCharacters(_builder, _maximumCharacters, name.Length + 1L);
        _builder.Append('<').Append(name);
        _elements.Push(name);
        _pendingElement = name;
        return this;
    }

    public SvgMarkupWriter EndStartElement() {
        EnsurePendingStartTag();
        ReserveCharacters(_builder, _maximumCharacters, 1);
        _builder.Append('>');
        _pendingElement = null;
        return this;
    }

    public SvgMarkupWriter EndEmptyElement() {
        EnsurePendingStartTag();
        ReserveCharacters(_builder, _maximumCharacters, WritesParsedForm ? 3 : 2);
        _builder.Append(WritesParsedForm ? " />" : "/>");
        _elements.Pop();
        _pendingElement = null;
        return this;
    }

    public SvgMarkupWriter EndElement() {
        EnsureOpenElement();
        var name = _elements.Pop();
        ReserveCharacters(_builder, _maximumCharacters, name.Length + 3L + (_pendingElement != null ? 1 : 0));
        if (_pendingElement != null) {
            _builder.Append('>');
            _pendingElement = null;
        }

        _builder.Append("</").Append(name).Append('>');
        return this;
    }

    public SvgMarkupWriter Attribute(string name, string? value) {
        if (value == null) return this;
        // Every SVG font stack ends in a generic family, so a missing named face never falls back to serif.
        if (name == "font-family") value = Typography.TypographyCss.FamilyWithGenericFallback(value);
        AppendAttributeName(name);
        ReserveCharacters(_builder, _maximumCharacters, 3);
        _builder.Append("=\"");
        AppendEscapedAttribute(value);
        ReserveCharacters(_builder, _maximumCharacters, 1);
        _builder.Append('"');
        return this;
    }

    /// <summary>
    /// Writes a paint attribute. A typed paint is a token the renderer resolves against its colour variables when the
    /// SVG is finished (see <see cref="Themes.SvgPaint.Resolve"/>), so it is written without escaping.
    /// </summary>
    public SvgMarkupWriter Paint(string name, Themes.SvgPaint paint) {
        if (!paint.IsRaw || paint.Value == null) return Attribute(name, paint.Value);
        AppendAttributeName(name);
        ReserveCharacters(_builder, _maximumCharacters, paint.Value.Length + 3L);
        _builder.Append("=\"").Append(paint.Value).Append('"');
        return this;
    }

    /// <summary>Writes an attribute whose value this writer has already escaped.</summary>
    internal SvgMarkupWriter EscapedAttribute(string name, string value) {
        AppendAttributeName(name);
        ReserveCharacters(_builder, _maximumCharacters, value.Length + 3L);
        _builder.Append("=\"").Append(value).Append('"');
        return this;
    }

    public SvgMarkupWriter Attribute(string name, double value) {
        EnsureFinite(value, nameof(value));
        AppendAttributeName(name);
        var isDataValue = name == "data-cfx-value" || name == "data-cfx-y" || name == "data-cfx-x" || name == "data-cfx-category" || name == "data-cfx-base";
        var formatted = isDataValue ? value.ToString("R", CultureInfo.InvariantCulture) : FormatNumber(value);
        ReserveCharacters(_builder, _maximumCharacters, formatted.Length + 3L);
        _builder.Append("=\"").Append(formatted).Append('"');
        return this;
    }

    public SvgMarkupWriter Attribute(string name, int value) {
        AppendAttributeName(name);
        var formatted = value.ToString(CultureInfo.InvariantCulture);
        ReserveCharacters(_builder, _maximumCharacters, formatted.Length + 3L);
        _builder.Append("=\"").Append(formatted).Append('"');
        return this;
    }

    public SvgMarkupWriter Attribute(string name, bool value) {
        AppendAttributeName(name);
        ReserveCharacters(_builder, _maximumCharacters, value ? 7 : 8);
        _builder.Append(value ? "=\"true\"" : "=\"false\"");
        return this;
    }

    public SvgMarkupWriter OptionalAttribute(string name, double? value) =>
        value.HasValue ? Attribute(name, value.Value) : this;

    public SvgMarkupWriter OptionalAttribute(string name, int? value) =>
        value.HasValue ? Attribute(name, value.Value) : this;

    public SvgMarkupWriter Text(string? value) {
        EnsureTextCanBeWritten();
        if (value != null) AppendEscapedText(WritesParsedForm ? ParsedLineEnds(value) : value);
        return this;
    }

    public SvgMarkupWriter Raw(string? value) {
        EnsureTextCanBeWritten();
        if (value != null) {
            ReserveCharacters(_builder, _maximumCharacters, value.Length);
            _builder.Append(value);
        }
        return this;
    }

    public SvgMarkupWriter Comment(string? value) {
        EnsureTextCanBeWritten();
        value ??= string.Empty;
        if (value.IndexOf("--", StringComparison.Ordinal) >= 0 || value.EndsWith("-", StringComparison.Ordinal)) {
            throw new ArgumentException("SVG comments cannot contain '--' or end with '-'.", nameof(value));
        }

        ReserveCharacters(_builder, _maximumCharacters, value.Length + 7L);
        _builder.Append("<!--").Append(value).Append("-->");
        return this;
    }

    public SvgMarkupWriter Line() {
        EnsureNoPendingStartTag();
        ReserveCharacters(_builder, _maximumCharacters, Environment.NewLine.Length);
        _builder.AppendLine();
        return this;
    }

    public string Build() {
        Complete();
        return _builder.ToString();
    }

    /// <summary>Checks that every element is closed, as <see cref="Build"/> does, without copying the markup.</summary>
    public void Complete() {
        if (_pendingElement != null) {
            throw new InvalidOperationException("Cannot build SVG markup while a start tag is still open.");
        }

        if (_elements.Count != 0) {
            throw new InvalidOperationException("Cannot build SVG markup while elements are still open.");
        }
    }

    public override string ToString() => _builder.ToString();

    internal static string EscapeText(string value) {
        if (value == null) throw new ArgumentNullException(nameof(value));
        var builder = new StringBuilder(value.Length);
        AppendEscapedText(builder, value, escapeQuotes: false);
        return builder.ToString();
    }

    internal static string EscapeAttribute(string value) {
        if (value == null) throw new ArgumentNullException(nameof(value));
        var builder = new StringBuilder(value.Length);
        AppendEscapedText(builder, value, escapeQuotes: true);
        return builder.ToString();
    }

    /// <summary>The text a reader gets back after this writer escaped it: characters markup cannot hold become U+FFFD.</summary>
    internal static string MarkupText(string value) {
        StringBuilder? kept = null;
        for (var i = 0; i < value.Length; i++) {
            var pair = char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]);
            var valid = IsMarkupScalar(pair ? char.ConvertToUtf32(value[i], value[i + 1]) : value[i]);
            if (!valid && kept == null) kept = new StringBuilder(value.Length).Append(value, 0, i);
            if (valid) kept?.Append(value, i, pair ? 2 : 1); else kept!.Append('\uFFFD');
            if (pair) i++;
        }
        return kept?.ToString() ?? value;
    }

    internal static string FormatNumber(double value) {
        EnsureFinite(value, nameof(value));
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private void EnsureTextCanBeWritten() {
        if (_pendingElement != null) EndStartElement();
    }

    private void AppendAttributeName(string name) {
        EnsurePendingStartTag();
        ValidateName(name, nameof(name));
        ReserveCharacters(_builder, _maximumCharacters, name.Length + 1L);
        _builder.Append(' ').Append(name);
    }

    private static string ParsedLineEnds(string value) => value.IndexOfAny(LineEnds) < 0 ? value
        : value.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", Environment.NewLine);
    private static readonly char[] LineEnds = { '\r', '\n' };

    private void AppendEscapedText(string value) =>
        AppendEscapedText(_builder, value, escapeQuotes: false, _maximumCharacters, _overflowFactory);

    private void AppendEscapedAttribute(string value) =>
        AppendEscapedText(_builder, value, escapeQuotes: true, _maximumCharacters, _overflowFactory, WritesParsedForm);

    private static void AppendEscapedText(StringBuilder builder, string value, bool escapeQuotes, int maximumCharacters = int.MaxValue, Func<long, Exception>? overflowFactory = null, bool parsedForm = false) {
        void Reserve(long count) => ReserveCharactersCore(builder, maximumCharacters, count, overflowFactory);
        var run = 0;
        for (var i = 0; i < value.Length; i++) {
            var ch = value[i];
            // Characters written unchanged are copied in runs; every other character takes the cases below.
            if (ch >= 0x20 && ch < 0x7F ? ch != '&' && ch != '<' && ch != '>' && (ch != '"' || !escapeQuotes)
                : !escapeQuotes && ch is ('\t' or '\n' or '\r') || ch >= 0xA0 && ch < 0xD800 || ch >= 0xE000 && ch < 0xFDD0 || ch > 0xFDEF && ch < 0xFFFE) continue;
            Reserve(i - run);
            builder.Append(value, run, i - run);
            run = i + 1;
            if (char.IsHighSurrogate(ch)) {
                if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) {
                    var next = value[i + 1];
                    if (IsMarkupScalar(char.ConvertToUtf32(ch, next))) {
                        Reserve(2);
                        builder.Append(ch).Append(next);
                    } else {
                        AppendBounded(builder, "\uFFFD", maximumCharacters, overflowFactory);
                    }
                    i++;
                    run = i + 1;
                } else {
                    AppendBounded(builder, "\uFFFD", maximumCharacters, overflowFactory);
                }
                continue;
            }
            if (!IsMarkupScalar(ch)) {
                AppendBounded(builder, "\uFFFD", maximumCharacters, overflowFactory);
                continue;
            }
            switch (ch) {
                // XML normalizes literal attribute whitespace; references preserve source alternatives exactly.
                case '\t' when escapeQuotes:
                    AppendBounded(builder, parsedForm ? "&#x9;" : "&#9;", maximumCharacters, overflowFactory);
                    break;
                case '\n' when escapeQuotes:
                    AppendBounded(builder, parsedForm ? "&#xA;" : "&#10;", maximumCharacters, overflowFactory);
                    break;
                case '\r' when escapeQuotes:
                    AppendBounded(builder, parsedForm ? "&#xD;" : "&#13;", maximumCharacters, overflowFactory);
                    break;
                case '&':
                    AppendBounded(builder, "&amp;", maximumCharacters, overflowFactory);
                    break;
                case '<':
                    AppendBounded(builder, "&lt;", maximumCharacters, overflowFactory);
                    break;
                case '>':
                    AppendBounded(builder, "&gt;", maximumCharacters, overflowFactory);
                    break;
                case '"' when escapeQuotes:
                    AppendBounded(builder, "&quot;", maximumCharacters, overflowFactory);
                    break;
                default:
                    Reserve(1);
                    builder.Append(ch);
                    break;
            }
        }

        Reserve(value.Length - run);
        builder.Append(value, run, value.Length - run);
    }

    private static void AppendBounded(StringBuilder builder, string value, int maximumCharacters, Func<long, Exception>? overflowFactory = null) {
        ReserveCharactersCore(builder, maximumCharacters, value.Length, overflowFactory);
        builder.Append(value);
    }

    private void ReserveCharacters(StringBuilder builder, int maximumCharacters, long count) =>
        ReserveCharactersCore(builder, maximumCharacters, count, _overflowFactory);

    private static void ReserveCharactersCore(StringBuilder builder, int maximumCharacters, long count, Func<long, Exception>? overflowFactory) {
        if (builder.Length + count > maximumCharacters) {
            if (overflowFactory != null) throw overflowFactory(count > long.MaxValue - builder.Length ? long.MaxValue : builder.Length + count);
            throw new InvalidOperationException("SVG document exceeds its " + maximumCharacters + "-character safety limit. Reduce text or embedded media.");
        }
    }

    internal static bool IsMarkupScalar(int scalar) =>
        scalar == '\t' ||
        scalar == '\n' ||
        scalar == '\r' ||
        scalar >= 0x20 &&
        scalar <= 0x10FFFF &&
        !(scalar >= 0xD800 && scalar <= 0xDFFF) &&
        !(scalar >= 0x7F && scalar <= 0x9F) &&
        !(scalar >= 0xFDD0 && scalar <= 0xFDEF) &&
        (scalar & 0xFFFF) != 0xFFFE &&
        (scalar & 0xFFFF) != 0xFFFF;

    private void EnsurePendingStartTag() {
        if (_pendingElement == null) {
            throw new InvalidOperationException("Attributes can only be written while a start tag is open.");
        }
    }

    private void EnsureNoPendingStartTag() {
        if (_pendingElement != null) {
            throw new InvalidOperationException("Close the current start tag before writing another element.");
        }
    }

    private void EnsureOpenElement() {
        if (_elements.Count == 0) {
            throw new InvalidOperationException("No SVG element is currently open.");
        }
    }

    internal static void ValidateName(string name, string parameterName) {

        if (string.IsNullOrWhiteSpace(name)) {
            throw new ArgumentException("SVG element and attribute names cannot be empty.", parameterName);
        }

        if (!IsNameStart(name[0])) {
            throw new ArgumentException("SVG names must start with a letter, underscore, or colon.", parameterName);
        }

        for (var i = 1; i < name.Length; i++) {
            if (!IsNameCharacter(name[i])) {
                throw new ArgumentException("SVG names can only contain letters, digits, underscores, hyphens, periods, and colons.", parameterName);
            }
        }
    }

    private static bool IsNameStart(char ch) => char.IsLetter(ch) || ch == '_' || ch == ':';

    private static bool IsNameCharacter(char ch) =>
        IsNameStart(ch) || char.IsDigit(ch) || ch == '-' || ch == '.';

    private static void EnsureFinite(double value, string parameterName) {
        if (double.IsNaN(value) || double.IsInfinity(value)) {
            throw new ArgumentOutOfRangeException(parameterName, "SVG numeric values must be finite.");
        }
    }
}
