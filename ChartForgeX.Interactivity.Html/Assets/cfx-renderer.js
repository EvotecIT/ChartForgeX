/*! ChartForgeX data renderer. MIT. Loads independently of the prepared-markup interaction runtime. */
(function (global) {
  "use strict";
  if (global.ChartForgeXRenderer) return;
  const namespace = "http://www.w3.org/2000/svg";
  const kinds = new Set(["line", "area", "bar", "column", "stacked", "win-loss", "bullet", "donut", "gauge", "state-timeline"]);
  const owners = new WeakMap(), mounted = new WeakMap(), hex = /^#(?:[0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})$/i;
  let sequence = 0;
  const surface = __CFX_NATIVE_SURFACE__;

  function text(value, field) {
    if (typeof value !== "string" || !value.trim() || value.length > 2000)
      throw new TypeError("ChartForgeX: " + field + " must be a nonempty string of at most 2000 characters.");
    return value;
  }
  function categoryInstant(value) {
    const instant = Date.parse(text(value, "category instant"));
    if (!Number.isFinite(instant)) throw new TypeError("ChartForgeX: invalid category instant.");
    return instant;
  }
  function captureCategory(category, ids) {
    const id = text(category?.id, "category id"), label = text(category?.label, "category label");
    if (ids.has(id)) throw new TypeError("ChartForgeX: category ids must be unique.");
    ids.add(id);
    const source = category.instant ?? null;
    return Object.freeze({ id, label, instant: source === null ? null : categoryInstant(source), source });
  }
  function validateValues(values, count) {
    if (!Array.isArray(values) || values.length !== count ||
        Array.from(values).some(value => value !== null && (typeof value !== "number" || !Number.isFinite(value))))
      throw new TypeError("ChartForgeX: each series requires one finite number or null per category.");
  }
  function validateValueKind(type, values, stateCount) {
    if (type === "donut" && values.some(value => value < 0))
      throw new TypeError("ChartForgeX: donut charts accept one series of nonnegative values, one per slice.");
    if (type === "gauge" && values.includes(null))
      throw new TypeError("ChartForgeX: gauges accept one category, a value series and an optional target series.");
    if (type === "state-timeline" && values.some(value => value !== null && (!Number.isInteger(value) || value < 0 || value >= stateCount)))
      throw new TypeError("ChartForgeX: state timeline values are state indexes or null.");
  }
  // Sizes and names every type accepts: the drawing height, whether the label is drawn as a title, and a description. A chart's
  // generated description names its rows, so a large heatmap's runs past the limit for other text.
  function frame(input, captured) {
    if (input.height !== undefined && (typeof input.height !== "number" || !(input.height >= 80 && input.height <= 20000)))
      throw new RangeError("ChartForgeX: height must be a number from 80 to 20000.");
    if (input.description !== undefined && input.description !== null && (typeof input.description !== "string" || input.description.length > 1000000))
      throw new TypeError("ChartForgeX: description must be a string of at most 1000000 characters.");
    captured.height = input.height ?? null;
    captured.showTitle = input.showTitle !== false;
    captured.description = input.description || null;
    captured.paint = capturePaint(input.paint);
    return captured;
  }
  function optionalTexts(values, count, field) {
    if (values === undefined || values === null) return Object.freeze(Array(count).fill(null));
    if (!Array.isArray(values) || values.length !== count || values.some(value => value !== null && (typeof value !== "string" || value.length > 2000)))
      throw new TypeError("ChartForgeX: heatmap " + field + " need one string or null per column.");
    return Object.freeze(values.slice());
  }
  // Links open from the cell: relative, fragment, http, https and mailto links only, as in native drawings.
  function link(value) {
    if (value === null) return null;
    const scheme = /^\s*([a-z][a-z0-9+.-]*):/i.exec(value);
    if (scheme && !/^(?:https?|mailto)$/i.test(scheme[1])) throw new TypeError("ChartForgeX: heatmap links must be relative, fragment, http, https or mailto links.");
    return value;
  }
  // Paints are colours a page's theme may change: a hexadecimal colour, or an expression of colour functions and custom
  // properties such as var(--cfx-auto-color-text-primary, #16181C). They are written as presentation attributes, which
  // resolve custom properties like any other paint and need no style attribute, so strict content security policies allow them.
  const paintFunctions = /^(?:var|color-mix|rgba?|hsla?|okl(?:ch|ab))$/i;
  function paintValue(value, field) {
    if (value === undefined || value === null) return null;
    if (typeof value !== "string" || value.length > 600 || !/^[-\w\s#.,%()/]+$/.test(value)
        || Array.from(value.matchAll(/([a-z-]+)\s*\(/gi)).some(match => !paintFunctions.test(match[1])))
      throw new TypeError("ChartForgeX: " + field + " must be a colour or a colour expression.");
    return value;
  }
  function capturePaint(paint) {
    if (paint === undefined || paint === null) return null;
    if (typeof paint !== "object" || paint.series !== undefined && paint.series !== null && (!Array.isArray(paint.series) || paint.series.length > 32))
      throw new TypeError("ChartForgeX: paint holds text, muted and grid colours and up to 32 series colours.");
    return Object.freeze({ text: paintValue(paint.text, "the text paint"), muted: paintValue(paint.muted, "the muted text paint"),
      grid: paintValue(paint.grid, "the grid paint"), series: Object.freeze((paint.series || []).map(value => paintValue(value, "a series paint"))) });
  }
  function captureHeatmap(input) {
    const columns = input.columns, rows = input.rows;
    if (!Array.isArray(columns) || !columns.length || columns.length > 1000 || !Array.isArray(rows) || !rows.length || rows.length > 5000)
      throw new RangeError("ChartForgeX: heatmaps take 1 to 5000 rows and 1 to 1000 columns.");
    if (columns.some(label => typeof label !== "string" || label.length > 2000))
      throw new TypeError("ChartForgeX: heatmap columns are labels of at most 2000 characters.");
    if (!Array.isArray(input.states) || !input.states.length || input.states.length > 64)
      throw new TypeError("ChartForgeX: heatmaps require 1 to 64 states.");
    const stateIds = new Set();
    const states = Object.freeze(input.states.map(state => {
      const id = text(state?.id, "state id"), label = text(state?.label, "state label");
      if (stateIds.has(id)) throw new TypeError("ChartForgeX: state ids must be unique.");
      stateIds.add(id);
      // Colours are data, never markup: only hexadecimal colours are accepted.
      if (!hex.test(state.color) || state.line !== undefined && !hex.test(state.line))
        throw new TypeError("ChartForgeX: state colours must be hexadecimal.");
      const fill = state.fill ?? 1, outline = state.outline ?? 0, pattern = state.pattern || "";
      if (typeof fill !== "number" || !(fill >= 0 && fill <= 1) || typeof outline !== "number" || !(outline >= 0 && outline <= 1)
          || !["", "hatched", "cross-hatched", "outlined"].includes(pattern))
        throw new TypeError("ChartForgeX: state fills and outlines are opacities, and patterns are hatched, cross-hatched or outlined.");
      const paints = state.paint === undefined || state.paint === null ? null : Object.freeze({ fill: paintValue(state.paint.fill, "a state fill"),
        outline: paintValue(state.paint.outline, "a state outline"), line: paintValue(state.paint.line, "a state line") });
      return Object.freeze({ id, label, color: state.color, fill, outline, pattern, line: state.line || "#ffffff", paint: paints });
    }));
    const rowIds = new Set();
    const captured = rows.map(row => {
      const id = text(row?.id, "row id"), name = text(row?.name, "row name");
      if (rowIds.has(id)) throw new TypeError("ChartForgeX: row ids must be unique.");
      rowIds.add(id);
      if (row.group !== undefined && row.group !== null && (typeof row.group !== "string" || row.group.length > 2000))
        throw new TypeError("ChartForgeX: a row group is a string of at most 2000 characters.");
      if (!Array.isArray(row.cells) || row.cells.length !== columns.length
          || row.cells.some(value => value !== null && (!Number.isInteger(value) || value < 0 || value >= states.length)))
        throw new TypeError("ChartForgeX: heatmap cells are state indexes or null, one per column.");
      return Object.freeze({ id, name, group: row.group || null, cells: Object.freeze(row.cells.slice()),
        tooltips: optionalTexts(row.tooltips, columns.length, "tooltips"),
        links: Object.freeze(optionalTexts(row.links, columns.length, "links").map(link)),
        texts: optionalTexts(row.texts, columns.length, "texts") });
    });
    const number = (value, fallback) => typeof value === "number" && Number.isFinite(value) && value >= 0 ? value : fallback;
    return Object.freeze(frame(input, { type: "heatmap", label: text(input.label, "chart label"), columns: Object.freeze(columns.slice()),
      states, rows: Object.freeze(captured), gap: number(input.gap, 2), radius: number(input.radius, 2), authoredRadius: input.authoredRadius === true,
      latest: input.latest === true, columnLabels: input.columnLabels !== false, rowLabels: input.rowLabels !== false,
      legend: Math.min(states.length, Math.max(0, Math.floor(number(input.legend, states.length)))) }));
  }
  function capture(input) {
    if (input?.type === "heatmap") return captureHeatmap(input);
    if (!input || !kinds.has(input.type) || !Array.isArray(input.categories) || !Array.isArray(input.series))
      throw new TypeError("ChartForgeX: a supported type, categories and numeric series are required.");
    if (input.categories.length > 10000 || !input.series.length || input.series.length > 32)
      throw new RangeError("ChartForgeX: at most 10000 categories and 1 to 32 series are supported.");
    const categoryIds = new Set(), seriesIds = new Set();
    const categories = Array.from(input.categories, category => captureCategory(category, categoryIds));
    const temporal = categories.some(category => category.instant !== null);
    if (temporal && categories.some((category, index) => category.instant === null ||
        index > 0 && category.instant <= categories[index - 1].instant))
      throw new TypeError("ChartForgeX: temporal categories require strictly increasing instants.");
    const series = Array.from(input.series, item => {
      const id = text(item?.id, "series id"), name = text(item?.name, "series name");
      if (seriesIds.has(id)) throw new TypeError("ChartForgeX: series ids must be unique.");
      seriesIds.add(id);
      validateValues(item.values, categories.length);
      return Object.freeze({ id, name, values: Object.freeze(item.values.slice()) });
    });
    if (input.type === "bullet" && series.length > 2)
      throw new TypeError("ChartForgeX: bullet charts accept a measure series and an optional target series.");
    const captured = { type: input.type, label: text(input.label, "chart label"), temporal,
      categories: Object.freeze(categories), series: Object.freeze(series) };
    if (input.type === "donut") {
      if (series.length !== 1) throw new TypeError("ChartForgeX: donut charts accept one series of nonnegative values, one per slice.");
      validateValueKind(input.type, series[0].values);
      if (!Number.isFinite(series[0].values.reduce((sum, value) => sum + (value || 0), 0)))
        throw new RangeError("ChartForgeX: the donut total exceeds the supported finite range.");
    }
    if (input.type === "gauge") {
      if (categories.length !== 1 || series.length > 2)
        throw new TypeError("ChartForgeX: gauges accept one category, a value series and an optional target series.");
      for (const item of series) validateValueKind(input.type, item.values);
      const minimum = input.minimum ?? 0, maximum = input.maximum ?? Math.max(1, ...series.map(item => item.values[0]));
      if (typeof minimum !== "number" || typeof maximum !== "number" || !Number.isFinite(minimum) || !Number.isFinite(maximum) || maximum <= minimum
          || !Number.isFinite(maximum - minimum))
        throw new RangeError("ChartForgeX: a gauge requires finite minimum < maximum.");
      captured.range = Object.freeze([minimum, maximum]);
    }
    if (input.type === "state-timeline") {
      if (!Array.isArray(input.states) || !input.states.length || input.states.length > 32)
        throw new TypeError("ChartForgeX: state timelines require 1 to 32 states.");
      const stateIds = new Set();
      captured.states = Object.freeze(Array.from(input.states, state => {
        const id = text(state?.id, "state id"), label = text(state?.label, "state label");
        if (stateIds.has(id)) throw new TypeError("ChartForgeX: state ids must be unique.");
        stateIds.add(id);
        // Colours are data, never markup: only hexadecimal colours are accepted.
        if (state.color !== undefined && (typeof state.color !== "string" || !/^#(?:[0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})$/i.test(state.color)))
          throw new TypeError("ChartForgeX: state colours must be hexadecimal.");
        return Object.freeze({ id, label, color: state.color ?? null });
      }));
      for (const item of series) validateValueKind(input.type, item.values, captured.states.length);
    }
    return Object.freeze(frame(input, captured));
  }
  // The descriptor a captured chart was created from, so live changes can be validated as a complete chart again.
  function descriptor(data) {
    const result = { type: data.type, label: data.label,
      categories: data.categories.map(category => category.source === null ? { id: category.id, label: category.label }
        : { id: category.id, label: category.label, instant: category.source }),
      series: data.series.map(series => ({ id: series.id, name: series.name, values: series.values.slice() })) };
    if (data.range) { result.minimum = data.range[0]; result.maximum = data.range[1]; }
    if (data.states) result.states = data.states.map(state => state.color === null ? { id: state.id, label: state.label } : { ...state });
    if (data.height !== null) result.height = data.height;
    if (!data.showTitle) result.showTitle = false;
    if (data.description) result.description = data.description;
    if (data.paint) result.paint = data.paint;
    return result;
  }
  function element(document, name, attributes, parent, content) {
    const node = document.createElementNS(namespace, name);
    for (const [key, value] of Object.entries(attributes)) node.setAttribute(key, String(value));
    if (content !== undefined) node.textContent = content;
    if (parent) parent.appendChild(node);
    return node;
  }
  function domain(data) {
    if (data.type === "win-loss") return [-1, 1];
    if (data.type === "gauge") return data.range;
    if (data.type === "donut" || data.type === "state-timeline") return [0, 1];
    let low = 0, high = 0;
    if (data.type === "stacked") {
      for (let category = 0; category < data.categories.length; category++) {
        let positive = 0, negative = 0;
        for (const series of data.series) {
          const value = series.values[category];
          if (value > 0) positive += value;
          else if (value < 0) negative += value;
        }
        low = Math.min(low, negative); high = Math.max(high, positive);
      }
    } else {
      for (const series of data.series) for (const value of series.values) {
        if (value === null) continue;
        low = Math.min(low, value); high = Math.max(high, value);
      }
    }
    if (!Number.isFinite(low) || !Number.isFinite(high) || !Number.isFinite(high - low))
      throw new RangeError("ChartForgeX: the numeric domain exceeds the supported finite range.");
    return low === high ? [0, 1] : [low, high];
  }
  function color(index) {
    return "var(--cfx-series-" + (index + 1) + "," + surface.palette[index % surface.palette.length] + ")";
  }
  function stateColor(data, index) {
    return data.states[index].color || "var(--cfx-state-" + (index + 1) + "," + surface.palette[index % surface.palette.length] + ")";
  }
  function sector(cx, cy, outer, inner, start, end) {
    const sweep = Math.min(end - start, Math.PI * 2 - 1e-6), finish = start + sweep, large = sweep > Math.PI ? 1 : 0;
    const point = (radius, angle) => (cx + Math.cos(angle) * radius) + " " + (cy + Math.sin(angle) * radius);
    return "M" + point(outer, start) + "A" + outer + " " + outer + " 0 " + large + " 1 " + point(outer, finish)
      + "L" + point(inner, finish) + "A" + inner + " " + inner + " 0 " + large + " 0 " + point(inner, start) + "Z";
  }
  function drawing(document, data, width, onSelect, selected, compact) {
    if (data.type === "heatmap") return heatmap(document, data, width);
    const lanes = data.type === "state-timeline", radial = data.type === "donut" || data.type === "gauge";
    const horizontal = data.type === "bar" || data.type === "bullet";
    const height = compact ? 64 : data.height ? data.height : horizontal ? Math.max(300, Math.min(640, data.categories.length * 32 + 100))
      : lanes ? Math.min(640, data.series.length * 28 + 120) : 360;
    // Without a drawn title the legend moves up into its place.
    const head = data.showTitle ? 0 : 26;
    const inset = compact ? { left: 4, top: 4, right: 4, bottom: 4 } :
      { left: horizontal || lanes ? Math.min(150, width * .3) : radial ? 24 : 66, top: 68 - head, right: 24, bottom: lanes ? 40 : radial ? 24 : 58 };
    const plot = { x: inset.left, y: inset.top, width: Math.max(1, width - inset.left - inset.right),
      height: height - inset.top - inset.bottom };
    const [low, high] = domain(data), count = data.categories.length, seriesCount = data.series.length;
    let number;
    try { number = new Intl.NumberFormat(document.documentElement.lang || undefined, { maximumSignificantDigits: 6 }); }
    catch { number = new Intl.NumberFormat(undefined, { maximumSignificantDigits: 6 }); }
    const svg = element(document, "svg", { xmlns: namespace, viewBox: "0 0 " + width + " " + height,
      width: "100%", height, role: "group", "aria-label": data.label, "data-cfx-renderer": data.type,
      display: "block", "font-family": "inherit", color: data.paint?.text || "var(--cfx-color-text,#334155)" });
    element(document, "title", {}, svg, data.label);
    if (data.description) element(document, "desc", {}, svg, data.description);
    const ink = index => data.paint?.series[index] || color(index);
    const grid = data.paint?.grid || "var(--cfx-color-border,#e2e8f0)", axis = data.paint?.muted ? { fill: data.paint.muted } : {};
    const valueCoordinate = value => horizontal ? plot.x + (value - low) / (high - low) * plot.width :
      plot.y + plot.height - (value - low) / (high - low) * plot.height;
    const band = (horizontal ? plot.height : plot.width) / Math.max(1, count);
    const categoryCoordinate = index => {
      if (horizontal) return plot.y + (index + .5) * band;
      if (data.temporal && count > 1 && (data.type === "line" || data.type === "area"))
        return plot.x + (data.categories[index].instant - data.categories[0].instant) /
          (data.categories[count - 1].instant - data.categories[0].instant) * plot.width;
      return plot.x + (index + .5) * band;
    };
    // Lanes divide time across the plot: temporal categories by instant, otherwise one equal period each.
    const laneStart = index => {
      if (!data.temporal || count < 2) return plot.x + index / Math.max(1, count) * plot.width;
      const first = data.categories[0].instant, last = data.categories[count - 1].instant, pitch = (last - first) / (count - 1);
      return plot.x + (data.categories[index].instant - first) / (last - first + pitch) * plot.width;
    };
    const label = (x, y, value, anchor = "start", extra = {}) => element(document, "text",
      { x, y, fill: "currentColor", "font-size": 12, "text-anchor": anchor, ...extra }, svg, value);
    if (!compact) {
      const titleLength = Math.max(1, Math.floor(plot.width / 9));
      if (data.showTitle) label(plot.x, 23, data.label.length > titleLength ? data.label.slice(0, titleLength) + "…" : data.label,
        "start", { "font-size": 16, "font-weight": 600 });
      const entries = data.type === "donut" ? data.categories.map((category, index) => [category.label, color(index)])
        : lanes ? data.states.map((state, index) => [state.label, stateColor(data, index)])
        : data.type === "gauge" ? [] : data.series.map((series, index) => [series.name, ink(index)]);
      const legendWidth = plot.width / Math.max(1, entries.length);
      entries.forEach(([name, fill], index) => {
        const x = (radial ? 24 : plot.x) + index * (radial ? (width - 48) / entries.length : legendWidth);
        element(document, "rect", { x, y: 39 - head, width: 10, height: 10, rx: 2, fill }, svg);
        const shown = Math.max(1, Math.floor(((radial ? (width - 48) / entries.length : legendWidth) - 22) / 7));
        const legend = label(x + 16, 49 - head, name.length > shown ? name.slice(0, shown) + "…" : name);
        element(document, "title", {}, legend, name);
      });
    }
    if (!compact && !radial && !lanes) {
      for (let tick = 0; tick <= 4; tick++) {
        const value = low + (high - low) * (tick / 4), position = valueCoordinate(value);
        element(document, "line", horizontal ? { x1: position, x2: position, y1: plot.y, y2: plot.y + plot.height,
          stroke: grid } : { x1: plot.x, x2: plot.x + plot.width, y1: position, y2: position, stroke: grid }, svg);
        if (horizontal) label(position, plot.y + plot.height + 23, number.format(value), "middle", axis);
        else label(plot.x - 10, position + 4, number.format(value), "end", axis);
      }
    }
    if (!compact && !radial) {
      const stride = horizontal ? Math.max(1, Math.ceil(count / 16)) : Math.max(1, Math.ceil(count / Math.max(1, plot.width / 90)));
      if (lanes) data.series.forEach((series, index) => {
        const length = Math.max(1, Math.floor((inset.left - 15) / 7));
        const node = label(plot.x - 10, plot.y + (index + .5) * plot.height / seriesCount + 4,
          series.name.length > length ? series.name.slice(0, length) + "…" : series.name, "end");
        element(document, "title", {}, node, series.name);
      });
      data.categories.forEach((category, index) => {
        if (index % stride) return;
        const position = categoryCoordinate(index), room = horizontal ? inset.left - 15 : plot.width / Math.ceil(count / stride);
        const length = Math.max(1, Math.floor(room / 7));
        const shown = category.label.length > length ? category.label.slice(0, length) + "…" : category.label;
        const node = horizontal ? label(plot.x - 10, position + 4, shown, "end", axis) :
          label(lanes ? laneStart(index) : position, plot.y + plot.height + 25, shown, lanes ? "start" : "middle", axis);
        element(document, "title", {}, node, category.label);
      });
    }
    const marks = [], zero = valueCoordinate(0);
    function mark(name, attributes, seriesIndex, categoryIndex) {
      const series = data.series[seriesIndex], category = data.categories[categoryIndex];
      const value = series.values[categoryIndex];
      const node = element(document, "g", { "data-cfx-series": series.id,
        "data-cfx-category": category.id }, svg);
      const { target, ...paint } = attributes;
      const ink = element(document, name, { ...paint, "data-cfx-ink": "" }, node);
      const caption = series.name + ", " + category.label + ": " + number.format(value);
      element(document, "title", {}, node, caption);
      if (onSelect) {
        node.setAttribute("role", "button"); node.setAttribute("aria-label", caption);
        node.setAttribute("aria-pressed", String(selected?.seriesId === series.id && selected?.categoryId === category.id));
        node.setAttribute("tabindex", marks.length ? "-1" : "0");
        node.setAttribute("cursor", "pointer");
        // Zero remains zero ink. A separate target keeps it reachable with a pointer.
        if (name === "rect" && (!attributes.width || !attributes.height))
          element(document, "rect", { x: attributes.x - (!attributes.width ? 4 : 0),
            y: attributes.y - (!attributes.height ? 4 : 0), width: Math.max(8, attributes.width),
            height: Math.max(8, attributes.height), fill: "transparent", "pointer-events": "all", "data-cfx-target": "",
            stroke: selected?.seriesId === series.id && selected?.categoryId === category.id ? "currentColor" : "none",
            "stroke-width": 2, "stroke-dasharray": "2 2" }, node);
        // A zero arc has no area either; a small target at its start keeps it reachable.
        if (name === "path" && attributes.target)
          element(document, "circle", { cx: attributes.target[0], cy: attributes.target[1], r: 5, fill: "transparent", "pointer-events": "all", "data-cfx-target": "",
            stroke: selected?.seriesId === series.id && selected?.categoryId === category.id ? "currentColor" : "none", "stroke-width": 2, "stroke-dasharray": "2 2" }, node);
        if (selected?.seriesId === series.id && selected?.categoryId === category.id) {
          ink.setAttribute("stroke", "currentColor"); ink.setAttribute("stroke-width", "2");
        }
        marks.push({ node, detail: Object.freeze({ seriesId: series.id, categoryId: category.id, value }) });
      }
      return node;
    }
    if (data.type === "donut") {
      const series = data.series[0], total = series.values.reduce((sum, value) => sum + (value || 0), 0);
      const cx = width / 2, cy = plot.y + plot.height / 2, outer = Math.max(1, Math.min(plot.width, plot.height) / 2), inner = outer * surface.donutInner;
      let angle = -Math.PI / 2;
      const zeros = [];
      series.values.forEach((value, categoryIndex) => {
        if (value === null || !total) return;
        const sweep = value / total * Math.PI * 2, middle = (outer + inner) / 2;
        const node = mark("path", { d: sector(cx, cy, outer, inner, angle, angle + sweep), fill: color(categoryIndex),
          target: sweep ? undefined : [cx + Math.cos(angle) * middle, cy + Math.sin(angle) * middle] }, 0, categoryIndex);
        if (!sweep) zeros.push(node);
        angle += sweep;
      });
      // A zero slice's target lies on its neighbour's edge; drawing it last keeps it on top.
      for (const node of zeros) svg.appendChild(node);
      if (!compact) label(cx, cy + 6, number.format(total), "middle", { "font-size": 18, "font-weight": 600 });
      return { svg, marks };
    }
    if (data.type === "gauge") {
      const [minimum, maximum] = data.range, start = surface.gaugeStart * Math.PI / 180, sweep = surface.gaugeSweep * Math.PI / 180;
      const cx = width / 2, outer = Math.max(1, Math.min(plot.width / 2, plot.height / (1 + Math.max(0, Math.sin(start))))), cy = plot.y + outer;
      const inner = outer * surface.donutInner, ratio = value => Math.max(0, Math.min(1, (value - minimum) / (maximum - minimum)));
      element(document, "path", { d: sector(cx, cy, outer, inner, start, start + sweep), fill: "var(--cfx-color-border,#e2e8f0)" }, svg);
      const value = data.series[0].values[0];
      mark("path", { d: sector(cx, cy, outer, inner, start, start + sweep * ratio(value)), fill: color(0),
        target: ratio(value) ? undefined : [cx + Math.cos(start) * (outer + inner) / 2, cy + Math.sin(start) * (outer + inner) / 2] }, 0, 0);
      if (data.series[1]) {
        const at = start + sweep * ratio(data.series[1].values[0]);
        mark("line", { x1: cx + Math.cos(at) * (inner - 4), y1: cy + Math.sin(at) * (inner - 4), x2: cx + Math.cos(at) * (outer + 4),
          y2: cy + Math.sin(at) * (outer + 4), stroke: "var(--cfx-color-text,#334155)", "stroke-width": 3 }, 1, 0);
      }
      if (!compact) {
        label(cx, cy + 6, number.format(value), "middle", { "font-size": 22, "font-weight": 600 });
        label(cx, cy + 26, data.categories[0].label, "middle");
        label(cx + Math.cos(start) * (outer + inner) / 2, cy + Math.sin(start) * (outer + inner) / 2 + 18, number.format(minimum), "middle");
        label(cx + Math.cos(start + sweep) * (outer + inner) / 2, cy + Math.sin(start + sweep) * (outer + inner) / 2 + 18, number.format(maximum), "middle");
      }
      return { svg, marks };
    }
    if (lanes) {
      const laneHeight = plot.height / seriesCount, end = index => index + 1 < count ? laneStart(index + 1) : plot.x + plot.width;
      data.series.forEach((series, seriesIndex) => {
        // Consecutive periods in one state form one mark; its identity is the first period.
        for (let first = 0; first < count;) {
          let last = first;
          while (last + 1 < count && series.values[last + 1] === series.values[first]) last++;
          const state = series.values[first];
          if (state !== null) {
            const node = mark("rect", { x: laneStart(first), y: plot.y + seriesIndex * laneHeight + 2, width: Math.max(.5, end(last) - laneStart(first)),
              height: Math.max(1, laneHeight - 4), fill: stateColor(data, state) }, seriesIndex, first);
            const caption = series.name + ", " + data.categories[first].label + (last > first ? " – " + data.categories[last].label : "") + ": " + data.states[state].label;
            node.querySelector("title").textContent = caption;
            if (onSelect) node.setAttribute("aria-label", caption);
          }
          first = last + 1;
        }
      });
      return { svg, marks };
    }
    const positive = Array(count).fill(0), negative = Array(count).fill(0);
    const totals = Array.from({ length: count }, (_, index) => data.series.reduce((sum, item) => {
      const value = item.values[index] || 0;
      sum[value >= 0 ? 1 : 0] += value; return sum;
    }, [0, 0]));
    data.series.forEach((series, seriesIndex) => {
      if (data.type === "line" || data.type === "area") {
        let points = [];
        const flush = () => {
          if (!points.length) return;
          const path = "M" + points.map(point => point.join(" ")).join("L");
          if (data.type === "area") element(document, "path", {
            d: path + "L" + points[points.length - 1][0] + " " + zero + "L" + points[0][0] + " " + zero + "Z",
            fill: ink(seriesIndex), "fill-opacity": surface.areaOpacity, stroke: "none" }, svg);
          element(document, "path", { d: path, fill: "none", stroke: ink(seriesIndex), "stroke-width": surface.lineWidth }, svg);
          points = [];
        };
        series.values.forEach((value, categoryIndex) => {
          if (value === null) { flush(); return; }
          points.push([categoryCoordinate(categoryIndex), valueCoordinate(value)]);
        });
        flush();
      }
      series.values.forEach((raw, categoryIndex) => {
        if (raw === null) return;
        const value = data.type === "win-loss" ? Math.sign(raw) : raw;
        const middle = categoryCoordinate(categoryIndex), position = valueCoordinate(value);
        if (data.type === "line" || data.type === "area") {
          mark("circle", { cx: middle, cy: position, r: surface.markerRadius, fill: ink(seriesIndex) }, seriesIndex, categoryIndex);
        } else if (data.type === "bullet" && seriesIndex === 1) {
          mark("line", { x1: position, x2: position, y1: middle - band * .28, y2: middle + band * .28,
            stroke: "var(--cfx-color-text,#334155)", "stroke-width": 3 }, seriesIndex, categoryIndex);
        } else {
          const slots = data.type === "stacked" || data.type === "bullet" ? 1 : seriesCount;
          const occupied = band * surface.bandFill;
          const gap = slots > 1 ? Math.min(surface.gap, occupied / (slots * 4)) : 0;
          const thickness = Math.max(.1, Math.min(horizontal ? surface.barMaximum : surface.columnMaximum,
            (occupied - gap * (slots - 1)) / slots));
          let start = 0, end = value, offset = (seriesIndex - (slots - 1) / 2) * (thickness + gap);
          if (data.type === "stacked") {
            const sums = value >= 0 ? positive : negative;
            start = sums[categoryIndex]; end = start + value; sums[categoryIndex] = end; offset = 0;
          } else if (data.type === "bullet") {
            offset = 0;
          }
          const a = valueCoordinate(start), b = valueCoordinate(end);
          let top = Math.min(a, b), bottom = Math.max(a, b);
          if (data.type === "stacked") {
            const envelope = totals[categoryIndex].map(valueCoordinate);
            const cutTop = top > Math.min(...envelope) + .001 ? surface.separator / 2 : 0;
            const cutBottom = bottom < Math.max(...envelope) - .001 ? surface.separator / 2 : 0;
            if (bottom - top - cutTop - cutBottom >= surface.minimumSegment) {
              top += cutTop; bottom -= cutBottom;
            }
          }
          mark("rect", horizontal ? { x: Math.min(a, b), y: middle + offset - thickness / 2,
            width: Math.abs(b - a), height: thickness, fill: ink(seriesIndex) } :
            { x: middle + offset - thickness / 2, y: top, width: thickness,
              height: bottom - top, fill: ink(seriesIndex) }, seriesIndex, categoryIndex);
        }
      });
    });
    return { svg, marks };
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
    const clip = (value, room) => {
      const length = Math.max(1, Math.floor(room / 7));
      return value.length > length ? value.slice(0, length) + "…" : value;
    };
    const legend = data.states.slice(0, data.legend);
    const top = data.showTitle ? 36 : 6, legendHeight = legend.length ? 24 : 0, columnHeight = data.columnLabels ? 22 : 0;
    const longest = data.rowLabels ? data.rows.reduce((most, row) => Math.max(most, row.name.length), 0) : 0;
    const left = data.rowLabels ? Math.min(width * .35, 240, Math.max(40, longest * 7 + 12)) : 0;
    const plot = { x: left, y: top, width: Math.max(1, width - left - 8), height: Math.max(1, height - top - columnHeight - legendHeight - 6) };
    if (data.showTitle) label(0, 22, clip(data.label, width), "start", { "font-size": 16, "font-weight": 600 });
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
    const prefix = "cfx-r" + (++sequence) + "-";
    const defs = element(document, "defs", {}, svg);
    data.states.forEach((state, index) => {
      if (state.pattern !== "hatched" && state.pattern !== "cross-hatched") return;
      const pattern = element(document, "pattern", { id: prefix + index, patternUnits: "userSpaceOnUse", width: 6, height: 6 }, defs);
      const lines = state.pattern === "hatched" ? "M-1 1L1 -1M0 6L6 0M5 7L7 5" : "M-1 1L1 -1M0 6L6 0M5 7L7 5M-1 5L1 7M0 0L6 6M5 -1L7 1";
      element(document, "path", { d: lines, ...(state.paint?.line ? { stroke: state.paint.line } : { stroke: state.line, "stroke-opacity": .45 }),
        "stroke-width": 1.5, fill: "none" }, pattern);
    });
    function paint(parent, state, x, y, w, h, r) {
      // Themed paints carry their opacity; literal colours take it as an attribute.
      element(document, "rect", { x, y, width: w, height: h, rx: r,
        ...(state.paint?.fill ? { fill: state.paint.fill } : { fill: state.color, "fill-opacity": state.fill }) }, parent);
      if (state.pattern === "outlined")
        element(document, "rect", { x, y, width: w, height: h, rx: r, fill: "none",
          ...(state.paint?.outline ? { stroke: state.paint.outline } : { stroke: state.color, "stroke-opacity": state.outline }),
          "stroke-width": 1.5, "stroke-dasharray": "3 2" }, parent);
      else if (state.pattern) element(document, "rect", { x, y, width: w, height: h, rx: r, fill: "url(#" + prefix + data.states.indexOf(state) + ")" }, parent);
    }
    const marks = [];
    let y = plot.y;
    data.rows.forEach((row, rowIndex) => {
      if (headed[rowIndex]) {
        if (header >= 8) label(0, y + header * .75, clip(row.group, width), "start", { "font-weight": 600, "font-size": Math.min(12, header * .75) });
        y += header;
      }
      if (data.rowLabels && rowIndex % stride === 0) {
        const node = label(plot.x - 8, y + cellHeight / 2 + 4, clip(row.name, plot.x - 12), "end",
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
            "font-size": Math.min(11, cellHeight * .7), fill: "currentColor", "pointer-events": "none" }, node, clip(shown, cellWidth));
        if (href) marks.push({ node, row: rowIndex, column, detail: Object.freeze({ seriesId: row.id, categoryId: String(column), value: state.id }) });
      }
      y += cellHeight + gap;
    });
    if (data.columnLabels) {
      const widest = data.columns.slice(first).reduce((most, value) => Math.max(most, value.length), 1);
      const every = Math.max(1, Math.ceil((widest * 7 + 8) / Math.max(1, cellWidth + gap)));
      for (let column = first; column < count; column += every) {
        const node = label(plot.x + (column - first) * (cellWidth + gap) + cellWidth / 2, plot.y + plot.height + 16,
          clip(data.columns[column], (cellWidth + gap) * every - 4), "middle", axis);
        element(document, "title", {}, node, data.columns[column]);
      }
    }
    if (legend.length) {
      const widths = legend.map(state => 16 + Math.min(width / legend.length - 18, state.label.length * 7));
      const total = widths.reduce((sum, value) => sum + value, 0) + 18 * (legend.length - 1);
      let x = Math.max(0, (width - total) / 2);
      const base = height - legendHeight + 6;
      legend.forEach((state, index) => {
        const item = element(document, "g", { "data-cfx-legend": state.id }, svg);
        paint(item, state, x, base, 10, 10, 1.5);
        element(document, "text", { x: x + 16, y: base + 9, fill: "currentColor", "font-size": 12 }, item, clip(state.label, widths[index] - 16));
        element(document, "title", {}, item, state.label);
        x += widths[index] + 18;
      });
    }
    return { svg, marks };
  }
  function create(host, input, options = {}) {
    if (!(host instanceof global.Element)) throw new TypeError("ChartForgeX: a host element is required.");
    if (options.onSelect !== undefined && typeof options.onSelect !== "function")
      throw new TypeError("ChartForgeX: onSelect must be a function.");
    if (options.compact !== undefined && typeof options.compact !== "boolean")
      throw new TypeError("ChartForgeX: compact must be a boolean.");
    if (options.signal !== undefined && !(options.signal instanceof global.AbortSignal))
      throw new TypeError("ChartForgeX: signal must be an AbortSignal.");
    if (options.signal?.aborted) throw new DOMException("Chart rendering cancelled.", "AbortError");
    // `stop` is the mark holding the roving tab stop; `pending` is the chart staged by `batch`, drawn once at its end.
    let data = capture(input), selected = null, stop = null, pending = null, batching = false, disposed = false, frame = 0, svg, marks = [];
    const document = host.ownerDocument, listeners = new AbortController();
    const same = (detail, other) => !!other && detail.seriesId === other.seriesId && detail.categoryId === other.categoryId;
    function requireActive() { if (disposed) throw new Error("ChartForgeX: renderer is destroyed."); }
    function setStop(target) {
      if (stop === target) return;
      stop?.node.setAttribute("tabindex", "-1");
      target.node.setAttribute("tabindex", "0");
      stop = target;
    }
    function render(next) {
      const width = Math.max(120, host.clientWidth || 640);
      const result = drawing(document, next, width, options.onSelect, selected, options.compact === true);
      const active = host.getRootNode().activeElement;
      const focused = marks.find(mark => mark.node === active)?.detail;
      const emptyFocused = !!svg && active === svg;
      const hadTabStop = stop !== null || svg?.hasAttribute("tabindex");
      if (svg) svg.replaceWith(result.svg); else host.appendChild(result.svg);
      svg = result.svg; marks = result.marks; data = next;
      // A selection that left the chart, such as an old period of a sliding window, is released.
      if (selected && !marks.some(mark => same(mark.detail, selected))) selected = null;
      // A removed mark hands its tab stop to the first remaining mark of its series, then to the first mark.
      const remembered = focused || stop?.detail;
      const target = remembered && (marks.find(mark => same(mark.detail, remembered))
        || marks.find(mark => mark.detail.seriesId === remembered.seriesId)) || marks[0];
      stop = marks[0] || null;
      if (target) setStop(target);
      else if (hadTabStop) svg.setAttribute("tabindex", "0");
      if (focused || emptyFocused) {
        if (target) target.node.focus({ preventScroll: true });
        else svg.focus({ preventScroll: true });
      }
    }
    // Validated changes draw immediately, or once when the enclosing `batch` finishes.
    function commit(next) {
      if (batching) {
        domain(next);
        pending = next;
      } else render(next);
      return controller;
    }
    function select(event) {
      if (!options.onSelect || data.type === "heatmap") return;
      const item = marks.find(mark => mark.node === event.target.closest?.("[data-cfx-category]"));
      if (!item) return;
      selected = item.detail;
      setStop(item);
      render(data);
      options.onSelect(item.detail);
    }
    function keyboard(event) {
      const index = marks.findIndex(mark => mark.node === event.target);
      if (index < 0) return;
      // A heatmap cell is a link, which Enter follows.
      if (data.type !== "heatmap" && (event.key === "Enter" || event.key === " ")) { event.preventDefault(); select(event); return; }
      if (event.altKey || event.ctrlKey || event.metaKey) return;
      let next = index;
      // In a heatmap the arrows move through the grid: up and down to the nearest cell of the neighbouring rows.
      if (data.type === "heatmap" && (event.key === "ArrowUp" || event.key === "ArrowDown")) {
        const from = marks[index], step = event.key === "ArrowUp" ? -1 : 1;
        let best = -1;
        for (let row = from.row + step; row >= 0 && row < data.rows.length && best < 0; row += step) {
          let distance = Infinity;
          marks.forEach((mark, at) => {
            if (mark.row === row && Math.abs(mark.column - from.column) < distance) { distance = Math.abs(mark.column - from.column); best = at; }
          });
        }
        event.preventDefault();
        if (best >= 0) { setStop(marks[best]); marks[best].node.focus(); }
        return;
      }
      if (event.key === "Home") next = 0;
      else if (event.key === "End") next = marks.length - 1;
      else if (event.key === "ArrowRight" || event.key === "ArrowDown") next = Math.min(index + 1, marks.length - 1);
      else if (event.key === "ArrowLeft" || event.key === "ArrowUp") next = Math.max(index - 1, 0);
      else return;
      event.preventDefault();
      setStop(marks[next]);
      marks[next].node.focus();
    }
    const observer = new ResizeObserver(() => {
      if (frame || disposed) return;
      frame = global.requestAnimationFrame(() => { frame = 0; if (!disposed) render(data); });
    });
    const controller = Object.freeze({
      update(next) { requireActive(); return commit(capture(next)); },
      // Live data: append periods to every series (missing series get null). `maximum` keeps at most that many
      // periods and `span` drops periods older than the newest instant minus that many milliseconds.
      append(change, settings = {}) {
        requireActive();
        if (data.type === "heatmap") throw new TypeError("ChartForgeX: heatmaps are replaced with update.");
        if (!change || !Array.isArray(change.categories) || !change.values || typeof change.values !== "object")
          throw new TypeError("ChartForgeX: append requires categories and values by series id.");
        const { maximum, span } = settings ?? {};
        if (maximum !== undefined && (!Number.isInteger(maximum) || maximum < 1)) throw new RangeError("ChartForgeX: maximum must be a positive integer.");
        if (span !== undefined && (typeof span !== "number" || !Number.isFinite(span) || span <= 0))
          throw new RangeError("ChartForgeX: span must be a positive number of milliseconds.");
        const current = pending || data;
        const next = descriptor(current), added = change.categories.length;
        for (const key of Object.keys(change.values))
          if (!next.series.some(series => series.id === key)) throw new TypeError("ChartForgeX: unknown series id " + key + ".");
        next.categories.push(...change.categories);
        for (const series of next.series) {
          const values = Object.prototype.hasOwnProperty.call(change.values, series.id) ? change.values[series.id] : Array(added).fill(null);
          if (span !== undefined) {
            validateValues(values, added);
            validateValueKind(current.type, values, current.states?.length);
          } else if (!Array.isArray(values) || values.length !== added)
            throw new TypeError("ChartForgeX: append requires one value per new category.");
          series.values.push(...values);
        }
        let drop = maximum === undefined ? 0 : Math.max(0, next.categories.length - maximum);
        if (span !== undefined && next.categories.length) {
          const existing = current.categories.length;
          if (existing && !current.temporal) throw new TypeError("ChartForgeX: span requires temporal categories.");
          let newest = current.categories[existing - 1]?.instant ?? -Infinity;
          const categoryIds = new Set(current.categories.map(category => category.id));
          const appended = Array.from(change.categories, category => {
            const { instant } = captureCategory(category, categoryIds);
            if (instant === null) throw new TypeError("ChartForgeX: span requires temporal categories.");
            if (instant <= newest) throw new TypeError("ChartForgeX: temporal categories require strictly increasing instants.");
            newest = instant;
            return instant;
          });
          while (drop < next.categories.length) {
            const instant = drop < existing ? current.categories[drop].instant : appended[drop - existing];
            if (instant >= newest - span) break;
            drop++;
          }
        }
        if (drop) { next.categories.splice(0, drop); for (const series of next.series) series.values.splice(0, drop); }
        return commit(capture(next));
      },
      // Replaces one series' name or values, or adds it when the id is new.
      replaceSeries(series) {
        requireActive();
        if (data.type === "heatmap") throw new TypeError("ChartForgeX: heatmaps are replaced with update.");
        const next = descriptor(pending || data), index = next.series.findIndex(item => item.id === series?.id);
        if (index < 0) next.series.push(series); else next.series[index] = series;
        return commit(capture(next));
      },
      // Runs several changes and draws the result once. A change that throws is not staged; when the callback
      // throws, nothing it staged is drawn.
      batch(callback) {
        requireActive();
        if (typeof callback !== "function") throw new TypeError("ChartForgeX: batch requires a function.");
        if (batching) { callback(controller); return controller; }
        batching = true; pending = null;
        try { callback(controller); }
        catch (error) { pending = null; throw error; }
        finally { batching = false; }
        const next = pending; pending = null;
        if (next && !disposed) render(next);
        return controller;
      },
      // The selected mark with its current value, or null when nothing is selected.
      selection() {
        requireActive();
        return selected && marks.find(mark => same(mark.detail, selected))?.detail || null;
      },
      destroy() {
        if (disposed) return;
        disposed = true; observer.disconnect(); listeners.abort(); global.cancelAnimationFrame(frame);
        options.signal?.removeEventListener("abort", controller.destroy);
        svg?.remove(); marks = []; stop = null;
        if (owners.get(host) === controller) owners.delete(host);
      }
    });
    render(data);
    owners.get(host)?.destroy(); owners.set(host, controller);
    host.addEventListener("click", select, { signal: listeners.signal });
    host.addEventListener("keydown", keyboard, { signal: listeners.signal });
    options.signal?.addEventListener("abort", controller.destroy, { once: true });
    observer.observe(host);
    return controller;
  }
  // Charts written as their data (HtmlChartRenderer.TryRenderData) are hosts of this class with an inert data block, which
  // the data reader (cfx-chart-data.js, CfxEnhance.data) decodes. The renderer draws each host once per block.
  const DATA_HOST = ".chartforgex-data";
  // The block's drawing member (ChartDataBlock.Drawing): texts are dictionary references, cell lists are packed by the writer.
  function fromBlock(data) {
    const draw = data.draw, dictionary = data.texts, list = data.list;
    const ink = draw.ink || [];
    const named = { label: data.name, showTitle: !!draw.title, description: draw.desc || null, height: draw.h ? Math.min(20000, Math.max(80, draw.h)) : undefined,
      paint: { text: ink[0], muted: ink[1], grid: ink[2], series: (data.series || []).map(series => series.paint) } };
    if (draw.type === "heatmap") {
      const columns = list(draw.cols).map(reference => dictionary[reference]), count = columns.length;
      const texts = packed => {
        const references = packed ? list(packed) : [];
        return columns.map((_, index) => references[index] != null && references[index] >= 0 ? dictionary[references[index]] : null);
      };
      return { type: "heatmap", ...named, columns, gap: draw.gap, radius: draw.r, authoredRadius: !!draw.rr, latest: !!draw.latest,
        columnLabels: !draw.nocols, rowLabels: !draw.norows, legend: draw.legend || 0,
        states: draw.states.map(state => ({ id: state[0], label: state[1], color: state[2], fill: state[3],
          pattern: ["", "hatched", "cross-hatched", "outlined"][state[4]] || "", outline: state[5], line: state[6],
          paint: state.length > 7 ? { fill: state[7], outline: state[8], line: state[9] } : null })),
        rows: draw.rows.map((row, index) => {
          const cells = list(row.k);
          while (cells.length < count) cells.push(null);
          return { id: String(index), name: row.n, group: row.g == null ? null : dictionary[row.g], cells,
            tooltips: texts(row.tt), links: texts(row.hr), texts: texts(row.x) };
        }) };
    }
    const rows = (data.positions || []).map(data.row);
    return { type: draw.type, ...named,
      categories: rows.map((row, index) => data.time ? { id: String(index), label: row.text || new Date(row.x).toISOString(), instant: new Date(row.x).toISOString() }
        : { id: String(index), label: row.text || String(row.x) }),
      series: data.series.map((series, index) => ({ id: series.key || String(index), name: series.name || series.key || String(index + 1),
        values: rows.map(row => row.cells[index] ? row.cells[index].value : null) })) };
  }
  function hosts(scope) {
    const found = scope?.querySelectorAll ? Array.from(scope.querySelectorAll(DATA_HOST)) : [];
    return scope?.matches?.(DATA_HOST) ? [scope].concat(found) : found;
  }
  // Draws every data chart in scope that isn't drawn yet, or whose block changed, and returns how many it drew. Detached hosts
  // are left alone. Needs the data reader on the page.
  function mount(scope) {
    const read = global.CfxEnhance?.data;
    if (!read) return 0;
    let drawn = 0;
    for (const host of hosts(scope || global.document)) {
      if (!host.isConnected) continue;
      const data = read(host), current = mounted.get(host);
      if (!data?.draw || current?.data === data) continue;
      try {
        const chart = create(host, fromBlock(data));
        mounted.set(host, { data, chart });
        drawn++;
      } catch (error) {
        global.console?.warn("ChartForgeX: a data chart could not be drawn. " + error.message);
      }
    }
    return drawn;
  }
  // Releases the data charts in scope, which a page removes or replaces.
  function unmount(scope) {
    let released = 0;
    for (const host of hosts(scope)) {
      const current = mounted.get(host);
      if (!current) continue;
      current.chart.destroy();
      mounted.delete(host);
      released++;
    }
    return released;
  }
  global.ChartForgeXRenderer = Object.freeze({ create, mount, unmount });
  function start() {
    mount(global.document);
    // Deferred sections and refreshed regions add data charts after the page loads, and remove them.
    new MutationObserver(records => {
      for (const record of records) {
        for (const node of record.removedNodes) if (node.nodeType === 1 && !node.isConnected) unmount(node);
        for (const node of record.addedNodes) if (node.nodeType === 1 && node.isConnected) mount(node);
      }
    }).observe(global.document.documentElement, { childList: true, subtree: true });
  }
  if (global.document.readyState === "loading") global.document.addEventListener("DOMContentLoaded", start, { once: true });
  else start();
})(window);
