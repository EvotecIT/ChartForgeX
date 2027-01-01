  // Forced colours leave one ink, and page tokens then give every series the same one. Each series, category or state takes a
  // texture or a dash instead, in the order native drawings use (VisualSceneSvgRenderer.ForcedColors): the first is plain ink.
  const forcedColors = document => (document.defaultView || global).matchMedia?.("(forced-colors: active)") || null;
  const textureDashes = [null, [8, 5], [2, 5], [6, 4, 1, 4], [4, 4], [11, 5], [5, 4, 1, 4, 1, 4], [1, 8]];
  // Returns null while the page shows its own colours. The patterns belong to `parent`, which a dense chart patches in place.
  function forcedInk(document, parent) {
    if (!forcedColors(document)?.matches) return null;
    const prefix = "cfx-t" + (++sequence) + "-", drawn = new Set(), defs = element(document, "defs", {}, parent);
    return {
      // Areas lie over one another, so their textures are faint, without a background, and the first is a tint: the lines behind them stay visible.
      area(index) { return { fill: this.fill(index, true), ...(!(index % 24) && { "fill-opacity": .2 }) }; },
      fill(index, over) {
        index %= 24;
        if (!index) return "CanvasText";
        const id = prefix + index + (over ? "o" : "");
        if (!drawn.has(id)) {
          drawn.add(id);
          const s = 6 + 4 * Math.floor(index / 8), h = s / 2, kind = index % 8, solid = kind === 0 || kind === 6;
          const pattern = element(document, "pattern", { id, width: s, height: s, patternUnits: "userSpaceOnUse" }, defs);
          if (!over) element(document, "path", { d: "M0 0H" + s + "V" + s + "H0z", fill: "Canvas" }, pattern);
          element(document, "path", { d: ["M0 0H" + s + "V" + s + "H0z",
            "M-1 1L1 -1M0 " + s + "L" + s + " 0M" + (s - 1) + " " + (s + 1) + "L" + (s + 1) + " " + (s - 1),
            "M0 " + h + "H" + s, "M0 0L" + s + " " + s + "M0 " + s + "L" + s + " 0", "M" + h + " 0V" + s,
            "M-1 " + (s - 1) + "L1 " + (s + 1) + "M0 0L" + s + " " + s + "M" + (s - 1) + " -1L" + (s + 1) + " 1",
            "M0 0H" + h + "V" + h + "H0zM" + h + " " + h + "H" + s + "V" + s + "H" + h + "z",
            "M0 " + h + "H" + s + "M" + h + " 0V" + s][kind],
            ...(solid ? { fill: "CanvasText" } : { fill: "none", stroke: "CanvasText", "stroke-width": 1.5 }), ...(over && { opacity: .35 }) }, pattern);
        }
        return "url(#" + id + ")";
      },
      line(index, scale = 1) {
        const dash = textureDashes[index % 8];
        return { stroke: "CanvasText", ...(dash && { "stroke-dasharray": dash.map(length => length * scale).join(" ") }) };
      }
    };
  }
  // A caption on a textured cell.
  const forcedCaption = { stroke: "Canvas", "stroke-width": 3, "paint-order": "stroke" };
