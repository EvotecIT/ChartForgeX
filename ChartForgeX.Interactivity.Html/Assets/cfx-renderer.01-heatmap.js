  // Draws a state as native drawings do: its fill, then its hatch lines or dashed outline.
  // In forced colours each state has a texture of its own instead.
  function statePainter(document, svg, states) {
    const forced = forcedInk(document, svg);
    if (forced) return (parent, state, x, y, width, height, rx) =>
      element(document, "rect", { x, y, width, height, rx, fill: forced.fill(states.indexOf(state)), stroke: "CanvasText" }, parent);
    const prefix = "cfx-r" + (++sequence) + "-";
    const defs = element(document, "defs", {}, svg);
    states.forEach((state, index) => {
      if (state.pattern !== "hatched" && state.pattern !== "cross-hatched") return;
      const pattern = element(document, "pattern", { id: prefix + index, patternUnits: "userSpaceOnUse", width: 6, height: 6 }, defs);
      const lines = state.pattern === "hatched" ? "M-1 1L1 -1M0 6L6 0M5 7L7 5" : "M-1 1L1 -1M0 6L6 0M5 7L7 5M-1 5L1 7M0 0L6 6M5 -1L7 1";
      element(document, "path", { d: lines, ...(state.paint?.line ? { stroke: state.paint.line } : { stroke: state.line, "stroke-opacity": .45 }),
        "stroke-width": 1.5, fill: "none" }, pattern);
    });
    return function (parent, state, x, y, w, h, r) {
      // Themed paints carry their opacity; literal colours take it as an attribute.
      element(document, "rect", { x, y, width: w, height: h, rx: r,
        ...(state.paint?.fill ? { fill: state.paint.fill } : { fill: state.color, "fill-opacity": state.fill }) }, parent);
      if (state.pattern === "outlined")
        element(document, "rect", { x, y, width: w, height: h, rx: r, fill: "none",
          ...(state.paint?.outline ? { stroke: state.paint.outline } : { stroke: state.color, "stroke-opacity": state.outline }),
          "stroke-width": 1.5, "stroke-dasharray": "3 2" }, parent);
      else if (state.pattern) element(document, "rect", { x, y, width: w, height: h, rx: r, fill: "url(#" + prefix + states.indexOf(state) + ")" }, parent);
    };
  }
  function clipped(value, room) {
    const length = Math.max(1, Math.floor(room / 7));
    return value.length > length ? value.slice(0, length) + "…" : value;
  }
  function stateLegend(document, svg, legend, paint, width, base) {
    const widths = legend.map(state => 16 + Math.min(width / legend.length - 18, state.label.length * 7));
    const total = widths.reduce((sum, value) => sum + value, 0) + 18 * (legend.length - 1);
    let x = Math.max(0, (width - total) / 2);
    legend.forEach((state, index) => {
      const item = element(document, "g", { "data-cfx-legend": state.id }, svg);
      paint(item, state, x, base, 10, 10, 1.5);
      element(document, "text", { x: x + 16, y: base + 9, fill: "currentColor", "font-size": 12 }, item, clipped(state.label, widths[index] - 16));
      element(document, "title", {}, item, state.label);
      x += widths[index] + 18;
    });
  }
  // A categorical heatmap: one row of state cells per entity, laid out as the native matrix lays it out (ChartForgeX
  // VisualMatrixCompiler): a cell gap of at most half a cell, rounding of at most a fifth of the smaller side unless authored,
  // group headers above their rows, the newest columns kept at 14 pixels or more, and the state legend below.
  function heatmap(document, data, width) {
    const height = data.height || Math.max(160, Math.min(2400, data.rows.length * 18 + 120));
    const svg = element(document, "svg", { xmlns: namespace, viewBox: "0 0 " + width + " " + height, width: "100%", height,
      role: "group", "aria-label": data.label, "data-cfx-renderer": "heatmap", display: "block", "font-family": "inherit",
      color: data.paint?.text || "var(--cfx-color-text,#334155)" });
    const axis = data.paint?.muted ? { fill: data.paint.muted } : {};
    element(document, "title", {}, svg, data.label);
    if (data.description) element(document, "desc", {}, svg, data.description);
    const label = (x, y, value, anchor, extra = {}) => element(document, "text",
      { x, y, fill: "currentColor", "font-size": 12, "text-anchor": anchor, ...extra }, svg, value);
    const legend = data.states.slice(0, data.legend);
    const top = data.showTitle ? 36 : 6, legendHeight = legend.length ? 24 : 0, columnHeight = data.columnLabels ? 22 : 0;
    const longest = data.rowLabels ? data.rows.reduce((most, row) => Math.max(most, row.name.length), 0) : 0;
    const left = data.rowLabels ? Math.min(width * .35, 240, Math.max(40, longest * 7 + 12)) : 0;
    const plot = { x: left, y: top, width: Math.max(1, width - left - 8), height: Math.max(1, height - top - columnHeight - legendHeight - 6) };
    if (data.showTitle) label(0, 22, clipped(data.label, width), "start", { "font-size": 16, "font-weight": 600 });
    const count = data.columns.length;
    let first = 0;
    if (data.latest) {
      const capacity = Math.max(1, Math.floor((plot.width + data.gap) / (14 + data.gap)));
      if (capacity < count) first = count - capacity;
    }
    const visible = count - first, rows = data.rows.length;
    // Group headers come before the first row of each group, and take at most 40% of the plot.
    const headed = data.rows.map((row, index) => !!row.group && (index === 0 || row.group !== data.rows[index - 1].group));
    const headers = headed.filter(Boolean).length;
    const header = headers ? Math.min(18, plot.height * .4 / headers) : 0;
    const gap = Math.max(0, Math.min(data.gap, plot.width / visible * .5, rows > 1 ? Math.max(0, plot.height - headers * header) / rows * .5 : Infinity));
    const cellWidth = Math.max(0, (plot.width - gap * (visible - 1)) / visible);
    const cellHeight = Math.max(0, (plot.height - headers * header - gap * (rows - 1)) / rows);
    const radius = Math.min(data.radius, Math.min(cellWidth, cellHeight) * (data.authoredRadius ? .5 : .2));
    const stride = Math.max(1, Math.ceil(12 * 1.2 / Math.max(.01, cellHeight + gap)));
    const paint = statePainter(document, svg, data.states), forced = forcedColors(document)?.matches;
    const marks = [];
    let y = plot.y;
    data.rows.forEach((row, rowIndex) => {
      if (headed[rowIndex]) {
        if (header >= 8) label(0, y + header * .75, clipped(row.group, width), "start", { "font-weight": 600, "font-size": Math.min(12, header * .75) });
        y += header;
      }
      if (data.rowLabels && rowIndex % stride === 0) {
        const node = label(plot.x - 8, y + cellHeight / 2 + 4, clipped(row.name, plot.x - 12), "end",
          { ...axis, "font-size": Math.min(12, Math.max(8, (cellHeight + gap) * stride * .8)) });
        element(document, "title", {}, node, row.name);
      }
      for (let column = first; column < count; column++) {
        const index = row.cells[column];
        if (index === null) continue;
        const state = data.states[index], x = plot.x + (column - first) * (cellWidth + gap);
        const href = row.links[column], tooltip = row.tooltips[column];
        const caption = row.name + ", " + data.columns[column] + ": " + state.label + (tooltip ? ". " + tooltip : "");
        const node = href ? element(document, "a", { href, "aria-label": caption, tabindex: marks.length ? "-1" : "0" }, svg)
          : element(document, "g", {}, svg);
        node.setAttribute("data-cfx-series", row.id);
        node.setAttribute("data-cfx-category", String(column));
        node.setAttribute("data-cfx-state", state.id);
        paint(node, state, x, y, cellWidth, cellHeight, radius);
        element(document, "title", {}, node, caption);
        const shown = row.texts[column];
        if (shown && cellWidth >= 12 && cellHeight >= 9)
          element(document, "text", { x: x + cellWidth / 2, y: y + cellHeight / 2 + Math.min(11, cellHeight * .7) * .35, "text-anchor": "middle",
            "font-size": Math.min(11, cellHeight * .7), fill: "currentColor", "pointer-events": "none",
            ...(forced && forcedCaption) }, node, clipped(shown, cellWidth));
        if (href) marks.push({ node, row: rowIndex, column, detail: Object.freeze({ seriesId: row.id, categoryId: String(column), value: state.id }) });
      }
      y += cellHeight + gap;
    });
    if (data.columnLabels) {
      const widest = data.columns.slice(first).reduce((most, value) => Math.max(most, value.length), 1);
      const every = Math.max(1, Math.ceil((widest * 7 + 8) / Math.max(1, cellWidth + gap)));
      for (let column = first; column < count; column += every) {
        const node = label(plot.x + (column - first) * (cellWidth + gap) + cellWidth / 2, plot.y + plot.height + 16,
          clipped(data.columns[column], (cellWidth + gap) * every - 4), "middle", axis);
        element(document, "title", {}, node, data.columns[column]);
      }
    }
    if (legend.length) stateLegend(document, svg, legend, paint, width, height - legendHeight + 6);
    return { svg, marks };
  }
