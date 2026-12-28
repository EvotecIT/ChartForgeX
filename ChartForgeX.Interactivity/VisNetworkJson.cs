using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChartForgeX.Interactivity;

/// <summary>
/// A small strict JSON reader for vis-network option documents and saved physics settings. The package has no JSON dependency on .NET Framework
/// and .NET Standard, and these documents only need an ordered tree of objects, arrays, strings, numbers and booleans.
/// </summary>
internal static class VisNetworkJson {
    private const int MaximumDepth = 64;

    internal static object? Parse(string json, string documentName) =>
        Parse(json, "vis-network " + documentName, " JavaScript functions and expressions can't be migrated; pass them as typed cluster commands or C# predicates instead.");

    /// <summary>Reads any strict JSON document, naming <paramref name="subject"/> in errors and ending them with <paramref name="advice"/>.</summary>
    internal static object? Parse(string json, string subject, string advice) {
        if (json == null) throw new ArgumentNullException(nameof(json));
        var reader = new Reader(json, subject, advice);
        reader.SkipWhitespace();
        var value = reader.ReadValue(0);
        reader.SkipWhitespace();
        if (!reader.End) throw reader.Error("unexpected text after the JSON value");
        return value;
    }

    internal static bool IsEmpty(string? json) {
        if (json == null) return true;
        foreach (var ch in json) if (!IsWhitespace(ch)) return false;
        return true;
    }

    private static bool IsWhitespace(char ch) => ch is ' ' or '\t' or '\r' or '\n';

    internal static string Describe(object? value) => value switch {
        null => "null",
        string => "string",
        bool => "boolean",
        double => "number",
        VisJsonObject => "object",
        List<object?> => "array",
        _ => value.GetType().Name
    };

    private sealed class Reader {
        private readonly string _text;
        private readonly string _subject;
        private readonly string _advice;
        private int _position;

        public Reader(string text, string subject, string advice) {
            _text = text;
            _subject = subject;
            _advice = advice;
        }

        public bool End => _position >= _text.Length;

        public FormatException Error(string message) => new($"The {_subject} JSON is invalid at character {_position.ToString(CultureInfo.InvariantCulture)}: {message}.{_advice}");

        public void SkipWhitespace() {
            while (!End && IsWhitespace(_text[_position])) _position++;
        }

        public object? ReadValue(int depth) {
            if (depth > MaximumDepth) throw Error("nesting is too deep");
            if (End) throw Error("a value was expected");
            var ch = _text[_position];
            if (ch == '{') return ReadObject(depth);
            if (ch == '[') return ReadArray(depth);
            if (ch == '"') return ReadString();
            if (ch == '-' || (ch >= '0' && ch <= '9')) return ReadNumber();
            if (Consume("true")) return true;
            if (Consume("false")) return false;
            if (Consume("null")) return null;
            throw Error("a value was expected");
        }

        private VisJsonObject ReadObject(int depth) {
            var result = new VisJsonObject();
            _position++;
            SkipWhitespace();
            if (!End && _text[_position] == '}') { _position++; return result; }
            while (true) {
                SkipWhitespace();
                if (End || _text[_position] != '"') throw Error("a quoted property name was expected");
                var name = ReadString();
                SkipWhitespace();
                if (End || _text[_position] != ':') throw Error("':' was expected");
                _position++;
                SkipWhitespace();
                result.Set(name, ReadValue(depth + 1));
                SkipWhitespace();
                if (End) throw Error("'}' was expected");
                if (_text[_position] == ',') { _position++; continue; }
                if (_text[_position] == '}') { _position++; return result; }
                throw Error("',' or '}' was expected");
            }
        }

        private List<object?> ReadArray(int depth) {
            var result = new List<object?>();
            _position++;
            SkipWhitespace();
            if (!End && _text[_position] == ']') { _position++; return result; }
            while (true) {
                SkipWhitespace();
                result.Add(ReadValue(depth + 1));
                SkipWhitespace();
                if (End) throw Error("']' was expected");
                if (_text[_position] == ',') { _position++; continue; }
                if (_text[_position] == ']') { _position++; return result; }
                throw Error("',' or ']' was expected");
            }
        }

        private string ReadString() {
            _position++;
            var builder = new StringBuilder();
            while (true) {
                if (End) throw Error("the string is not closed");
                var ch = _text[_position++];
                if (ch == '"') return builder.ToString();
                if (ch < ' ') throw Error("control characters must be escaped");
                if (ch != '\\') { builder.Append(ch); continue; }
                if (End) throw Error("the escape is not complete");
                var escape = _text[_position++];
                switch (escape) {
                    case '"': builder.Append('"'); break;
                    case '\\': builder.Append('\\'); break;
                    case '/': builder.Append('/'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u':
                        if (_position + 4 > _text.Length || !int.TryParse(_text.Substring(_position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code)) throw Error("the unicode escape is not valid");
                        builder.Append((char)code);
                        _position += 4;
                        break;
                    default: throw Error("the escape is not valid");
                }
            }
        }

        private double ReadNumber() {
            var start = _position;
            if (_text[_position] == '-') _position++;
            if (!End && _text[_position] == '0') _position++;
            else ReadDigits();
            if (!End && _text[_position] == '.') {
                _position++;
                ReadDigits();
            }
            if (!End && (_text[_position] is 'e' or 'E')) {
                _position++;
                if (!End && (_text[_position] is '+' or '-')) _position++;
                ReadDigits();
            }
            var token = _text.Substring(start, _position - start);
            if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || double.IsNaN(value) || double.IsInfinity(value)) throw Error("the number is not valid");
            return value;
        }

        private void ReadDigits() {
            var start = _position;
            while (!End && _text[_position] is >= '0' and <= '9') _position++;
            if (_position == start) throw Error("a digit was expected");
        }

        private bool Consume(string literal) {
            if (string.CompareOrdinal(_text, _position, literal, 0, literal.Length) != 0) return false;
            _position += literal.Length;
            return true;
        }
    }
}

/// <summary>An ordered JSON object; vis-network option order is kept so diagnostics follow the source document.</summary>
internal sealed class VisJsonObject {
    private readonly List<KeyValuePair<string, object?>> _entries = new();
    private readonly Dictionary<string, int> _index = new(StringComparer.Ordinal);

    public IReadOnlyList<KeyValuePair<string, object?>> Entries => _entries;

    public bool TryGet(string name, out object? value) {
        if (_index.TryGetValue(name, out var position)) {
            value = _entries[position].Value;
            return true;
        }

        value = null;
        return false;
    }

    public void Set(string name, object? value) {
        if (_index.TryGetValue(name, out var position)) {
            _entries[position] = new KeyValuePair<string, object?>(name, value);
            return;
        }

        _index[name] = _entries.Count;
        _entries.Add(new KeyValuePair<string, object?>(name, value));
    }
}

internal static class VisJsonValue {
    internal static string? Text(object? value) => value as string;

    internal static string? Id(object? value) => value switch {
        string text when text.Trim().Length > 0 => text,
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        _ => null
    };

    internal static double? Number(object? value) => value is double number ? number : null;

    internal static bool? Bool(object? value) => value is bool flag ? flag : null;

    internal static string? Color(object? value) => value is string text ? GraphLiteralColor.Parse(text) : null;
}
