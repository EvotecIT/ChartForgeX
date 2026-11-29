using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ChartForgeX.Rendering;

public sealed partial class VisualSvgOptions {
    private bool _compactMarkup;
    internal bool CompactFragment { get; private set; }

    /// <summary>Gets whether the SVG leaves out what only scripts read.</summary>
    public bool CompactMarkup => _compactMarkup;

    /// <summary>Returns a policy that writes a compact static SVG, retaining the other export settings.</summary>
    /// <param name="enabled">Whether to write compact markup.</param>
    /// <returns>An independent export policy.</returns>
    /// <remarks>
    /// For drawings no script reads, such as print copies and email attachments. The SVG paints the same and keeps its name and
    /// description, one tooltip and accessible name per mark, links and their focus, host classes and bundled fonts. It has no
    /// <c>data-*</c> attributes, host ones included, groups without ink or IDs nothing refers to; a hatch is one
    /// path and repeated paints are inherited from a group. The IDs use a short namespace derived from the drawing and scope. Row and legend labels
    /// keep their prepared width where a wider browser font would be cut off or reach the next label.
    /// <see cref="ChartExtensions.ToSvg(ChartForgeX.Core.Chart, VisualSvgOptions, string?)"/> also names the time zone once when
    /// the axis caption shows it in full. Fluid width and enhance hooks throw <see cref="NotSupportedException"/> at export.
    /// </remarks>
    public VisualSvgOptions WithCompactMarkup(bool enabled = true) {
        var copy = Copy(); copy._compactMarkup = enabled; return copy;
    }

    /// <summary>What a compact drawing is emitted with before its markup is reduced.</summary>
    internal VisualSvgOptions ForCompactEmission() {
        if (FluidWidth) throw new NotSupportedException("Compact markup does not support a fluid width; export one or the other.");
        if (EnhanceHooks) throw new NotSupportedException("Compact markup has no enhance hooks; export one or the other.");
        return WithFittedRowText();
    }

    internal VisualSvgOptions ForHtmlFragment() {
        if (!CompactMarkup) return this;
        var copy = Copy();
        copy.CompactFragment = true;
        return copy;
    }

    // Reserve a distinct prefix from ordinary SVG and width sets. The output contains the supplied scope when IDs
    // are needed, and the fragment marker also distinguishes a raw SVG from its equivalent HTML fragment.
    internal static string CompactNamespace(string svg, bool fragment) {
        using var hash = SHA256.Create();
        using var stream = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
        stream.WriteByte(fragment ? (byte)1 : (byte)0);
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true)) writer.Write(svg);
        stream.FlushFinalBlock();
        return FormatNamespace("_cfx-", hash.Hash!);
    }

    /// <summary>A short deterministic namespace for a host identifier of any length.</summary>
    internal static string ShortNamespace(string externalId) {
        using var hash = SHA256.Create();
        return FormatNamespace("cfx-", hash.ComputeHash(Encoding.UTF8.GetBytes(externalId)));
    }

    private static string FormatNamespace(string prefix, byte[] digest) {
        var scope = new StringBuilder(prefix);
        foreach (var value in digest.Take(6)) scope.Append(value.ToString("x2", CultureInfo.InvariantCulture));
        return scope.ToString();
    }
}
