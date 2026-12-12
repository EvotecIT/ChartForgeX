using System;
using System.Collections.Generic;
using ChartForgeX.Typography;

namespace ChartForgeX.Raster;

internal sealed partial class TrueTypeFont {
    private const int MaximumSizedViews = 64;
    private readonly double _opticalSize;
    private readonly double _tracking;
    private Dictionary<double, TrueTypeFont>? _sizedViews;

    /// <summary>Whether the glyphs or their spacing depend on the size the text is drawn at.</summary>
    private bool DependsOnSize => HasAxis("opsz") && !HasSelectedAxis("opsz") || _tableLengths.ContainsKey("trak");

    /// <summary>
    /// The face as browsers draw it at <paramref name="pixelSize"/>: the optical-size axis follows the size, unless the
    /// style selects that axis, and the face's own size-specific tracking applies. San Francisco, the macOS system font,
    /// is about a tenth wider at label sizes than at its default optical size. Other faces return themselves.
    /// </summary>
    internal TrueTypeFont AtSize(double pixelSize) {
        if (pixelSize <= 0 || pixelSize == _opticalSize || !DependsOnSize) return this;
        lock (_viewLock) {
            _sizedViews ??= new Dictionary<double, TrueTypeFont>();
            if (_sizedViews.TryGetValue(pixelSize, out var view)) return view;
            view = new TrueTypeFont(_data, _tables, _tableLengths, _collectionIndex, _root._compact, _root, _fallbackFamilies, _fallbackWeight, _fallbackItalic,
                _languageTag, _variationSettings, _colorPaletteIndex, PaletteContext, SelectedFamily, TabularNumerals, pixelSize);
            if (_sizedViews.Count >= MaximumSizedViews) _sizedViews.Clear();
            return _sizedViews[pixelSize] = view;
        }
    }

    private static FontVariationSettings SizedVariations(FontVariationSettings settings, double pixelSize) =>
        pixelSize <= 0 || settings.ContainsKey("opsz") ? settings : settings.WithAxis("opsz", pixelSize);

    // The normal (zero) track of the horizontal 'trak' data, in font units, interpolated between the sizes the face lists.
    private double ReadTracking(double pixelSize) {
        if (pixelSize <= 0 || VariationTable("trak") is not { } table) return 0;
        try {
            var horizontal = table.U16(6);
            if (horizontal == 0) return 0;
            var tracks = table.U16(horizontal); var sizes = table.U16(horizontal + 2); var sizeTable = (int)table.U32(horizontal + 4);
            if (sizes == 0 || sizeTable < 0) return 0;
            table.Require(sizeTable, sizes * 4);
            for (var track = 0; track < tracks; track++) {
                var entry = horizontal + 8 + track * 8;
                if (table.Fixed(entry) != 0) continue;
                var values = table.U16(entry + 6);
                var upper = 0;
                while (upper < sizes && table.Fixed(sizeTable + upper * 4) < pixelSize) upper++;
                if (upper == 0) return table.I16(values);
                if (upper == sizes) return table.I16(values + (sizes - 1) * 2);
                var from = table.Fixed(sizeTable + (upper - 1) * 4); var to = table.Fixed(sizeTable + upper * 4);
                var before = table.I16(values + (upper - 1) * 2); var after = table.I16(values + upper * 2);
                return before + (after - before) * (pixelSize - from) / (to - from);
            }
        } catch (FontLayoutException) { }
        return 0;
    }
}
