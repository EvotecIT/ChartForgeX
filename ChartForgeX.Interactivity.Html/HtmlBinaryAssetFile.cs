using System;
using System.Security.Cryptography;
using System.Text;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// One shared binary asset, such as a font, served beside a page's runtime files. Like <see cref="HtmlAssetFile"/>, the
/// file name carries a content hash, so a changed file never collides with a cached copy.
/// </summary>
public sealed class HtmlBinaryAssetFile {
    private readonly byte[] bytes;

    internal HtmlBinaryAssetFile(string name, string extension, string contentType, byte[] content) {
        bytes = content ?? throw new ArgumentNullException(nameof(content));
        using (var sha256 = SHA256.Create()) FileName = name + "." + Hex(sha256.ComputeHash(bytes), 6) + "." + extension;
        using (var sha384 = SHA384.Create()) Integrity = "sha384-" + Convert.ToBase64String(sha384.ComputeHash(bytes));
        ContentType = contentType;
    }

    /// <summary>Gets the content-addressed file name, for example <c>archivo-pdf.1a2b3c4d5e6f.ttf</c>.</summary>
    public string FileName { get; }

    /// <summary>Gets the MIME type to serve the file with, for example <c>font/ttf</c>.</summary>
    public string ContentType { get; }

    /// <summary>Gets the Subresource Integrity value (<c>sha384-…</c>) of the bytes.</summary>
    public string Integrity { get; }

    /// <summary>Gets the size of the file in bytes.</summary>
    public int Length => bytes.Length;

    /// <summary>Returns the bytes a host writes or serves for this file.</summary>
    /// <returns>A new array on each call.</returns>
    public byte[] GetBytes() => (byte[])bytes.Clone();

    private static string Hex(byte[] value, int count) {
        var builder = new StringBuilder(count * 2);
        for (var i = 0; i < count; i++) builder.Append(value[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        return builder.ToString();
    }
}
