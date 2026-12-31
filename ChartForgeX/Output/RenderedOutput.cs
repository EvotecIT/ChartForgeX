using System;
using System.IO;
using System.Text;

namespace ChartForgeX;

/// <summary>One rendered file, held in memory with its format and media type.</summary>
public sealed class RenderedOutput {
    private static readonly UTF8Encoding Utf8 = new(false);
    private readonly string? _text;
    private readonly Action<Stream>? _write;

    /// <summary>Holds a text output such as SVG or HTML.</summary>
    /// <param name="format">The format of the text.</param>
    /// <param name="text">The complete text.</param>
    public RenderedOutput(OutputFormat format, string text) : this(format) => _text = text ?? throw new ArgumentNullException(nameof(text));

    /// <summary>Holds a binary output such as PNG.</summary>
    /// <param name="format">The format of the bytes.</param>
    /// <param name="bytes">The complete file content.</param>
    public RenderedOutput(OutputFormat format, byte[] bytes) : this(format) {
        if (bytes == null) throw new ArgumentNullException(nameof(bytes));
        _write = stream => stream.Write(bytes, 0, bytes.Length);
    }

    // Large images encode straight into the destination instead of through a second buffer.
    internal RenderedOutput(OutputFormat format, Action<Stream> write) : this(format) => _write = write;

    private RenderedOutput(OutputFormat format) {
        Format = format;
        MediaType = format.GetMediaType();
    }

    /// <summary>Gets the format.</summary>
    public OutputFormat Format { get; }

    /// <summary>Gets the media type, such as <c>image/svg+xml</c>.</summary>
    public string MediaType { get; }

    /// <summary>Returns the file content. Text is UTF-8 without a byte order mark.</summary>
    /// <returns>A new array.</returns>
    public byte[] ToBytes() {
        if (_text != null) return Utf8.GetBytes(_text);
        using var buffer = new MemoryStream();
        _write!(buffer);
        return buffer.ToArray();
    }

    /// <summary>Returns the text of an SVG, HTML or plain-text output.</summary>
    /// <returns>The complete text.</returns>
    /// <exception cref="InvalidOperationException">The format is binary.</exception>
    public string ToText() => _text ?? throw new InvalidOperationException(Format + " output is binary; use ToBytes().");

    /// <summary>Writes the content to a stream and leaves the stream open.</summary>
    /// <param name="stream">A writable stream.</param>
    public void Save(Stream stream) {
        if (stream == null) throw new ArgumentNullException(nameof(stream));
        if (_write != null) { _write(stream); return; }
        var bytes = Utf8.GetBytes(_text!);
        stream.Write(bytes, 0, bytes.Length);
    }

    /// <summary>Writes the content to a file, creating its folder when needed.</summary>
    /// <param name="path">The file to create or replace.</param>
    public void Save(string path) {
        if (path == null) throw new ArgumentNullException(nameof(path));
        OutputFiles.CreateFolder(path);
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        Save(stream);
    }
}
