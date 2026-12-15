/*! ChartForgeX data renderer. MIT. Loads independently of the prepared-markup interaction runtime. */
(function (global) {
  "use strict";
  if (global.ChartForgeXRenderer) return;
  const namespace = "http://www.w3.org/2000/svg";
  const kinds = new Set(["line", "area", "stacked-area", "bar", "column", "stacked", "win-loss", "bullet", "donut", "gauge", "state-timeline"]);
  // Types drawn as series paths over the categories, which may be spaced by time and may step.
  const paths = new Set(["line", "area", "stacked-area"]), steps = new Set(["start", "middle", "end"]);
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
  // Links open from the cell: relative, fragment, http, https and mailto links only, as in native drawings. Browsers drop tabs,
  // line breaks and leading control characters from a URL, so a link with any of them could hide its scheme and is refused.
  function link(value) {
    if (value === null) return null;
    if (/[\u0000-\u001f\u007f]/.test(value)) throw new TypeError("ChartForgeX: heatmap links can't contain control characters.");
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
    if (!Array.isArray(columns) || !columns.length || columns.length > 1000 || !Array.isArray(rows) || !rows.length || rows.length > 5000 ||
        rows.length * columns.length > 250000)
      throw new RangeError("ChartForgeX: heatmaps take 1 to 5000 rows, 1 to 1000 columns and at most 250000 cells.");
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
      // Optional readouts of the values as their chart formats them; a live update draws plain numbers again.
      if (item.texts != null && (!Array.isArray(item.texts) || item.texts.length !== categories.length
          || item.texts.some(value => value !== null && (typeof value !== "string" || value.length > 2000))))
        throw new TypeError("ChartForgeX: series texts need one string or null per category.");
      return Object.freeze({ id, name, values: Object.freeze(item.values.slice()), texts: item.texts == null ? null : Object.freeze(item.texts.slice()) });
    });
    if (input.type === "bullet" && series.length > 2)
      throw new TypeError("ChartForgeX: bullet charts accept a measure series and an optional target series.");
    const captured = { type: input.type, label: text(input.label, "chart label"), temporal,
      categories: Object.freeze(categories), series: Object.freeze(series) };
    // The value axis can take the ticks the native drawing uses, so both read the same clean steps. Charts drawn on a fixed
    // scale, such as win/loss by sign, keep their own.
    if (input.valueTicks != null && !paths.has(input.type) && !["column", "bar", "stacked"].includes(input.type))
      throw new TypeError("ChartForgeX: value ticks apply to line, area, stacked area, column, bar and stacked charts.");
    if (input.valueTicks != null && (!Array.isArray(input.valueTicks) || input.valueTicks.length < 2 || input.valueTicks.length > 21
        || input.valueTicks.some((value, index) => !Number.isFinite(value) || index > 0 && !(value > input.valueTicks[index - 1]))))
      throw new TypeError("ChartForgeX: value ticks need two to twenty-one increasing finite numbers.");
    captured.valueTicks = input.valueTicks == null ? null : Object.freeze(input.valueTicks.slice());
    const tickCount = captured.valueTicks ? captured.valueTicks.length : 5;
    if (input.valueLabels != null && (!Array.isArray(input.valueLabels) || input.valueLabels.length !== tickCount
        || input.valueLabels.some(value => typeof value !== "string" || value.length > 2000)))
      throw new TypeError("ChartForgeX: value labels need one string per value tick.");
    captured.valueLabels = input.valueLabels == null ? null : Object.freeze(input.valueLabels.slice());
    // Lines and areas step where the native path steps: at the start, middle or end of each interval.
    if (input.step != null && (!paths.has(input.type) || !steps.has(input.step)))
      throw new TypeError("ChartForgeX: line, area and stacked-area charts step at the start, middle or end.");
    captured.step = input.step ?? null;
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
    if (data.step) result.step = data.step;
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
    if (data.type === "donut" || data.type === "state-timeline" || data.type === "heatmap") return [0, 1];
    let low = 0, high = 0;
    if (data.type === "stacked" || data.type === "stacked-area") {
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
    // Given ticks span the axis; the data still fits inside it.
    if (data.valueTicks) { low = Math.min(low, data.valueTicks[0]); high = Math.max(high, data.valueTicks[data.valueTicks.length - 1]); }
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
  function drawing(document, data, width, onSelect, selected, compact, hover) {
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
      height: Math.max(1, height - inset.top - inset.bottom) };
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
      if (data.temporal && count > 1 && paths.has(data.type))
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
      const ticks = data.valueTicks || [0, 1, 2, 3, 4].map(tick => low + (high - low) * (tick / 4));
      for (let tick = 0; tick < ticks.length; tick++) {
        const value = ticks[tick], position = valueCoordinate(value);
        element(document, "line", horizontal ? { x1: position, x2: position, y1: plot.y, y2: plot.y + plot.height,
          stroke: grid } : { x1: plot.x, x2: plot.x + plot.width, y1: position, y2: position, stroke: grid }, svg);
        const text = data.valueLabels ? data.valueLabels[tick] : number.format(value);
        if (horizontal) label(position, plot.y + plot.height + 23, text, "middle", axis);
        else label(plot.x - 10, position + 4, text, "end", axis);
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
    const marks = [];
    function mark(name, attributes, seriesIndex, categoryIndex) {
      const series = data.series[seriesIndex], category = data.categories[categoryIndex];
      const value = series.values[categoryIndex];
      const node = element(document, "g", { "data-cfx-series": series.id,
        "data-cfx-category": category.id }, svg);
      const { target, ...paint } = attributes;
      const ink = element(document, name, { ...paint, "data-cfx-ink": "" }, node);
      const caption = series.name + ", " + category.label + ": " + ((series.texts && series.texts[categoryIndex]) ?? number.format(value));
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
    // A stacked area stacks each category's values in series order, positive values up from zero and negative values down, as
    // the native stack layout does; a series without a value leaves the stack to the others.
    const bases = data.type === "stacked-area" ? data.series.map(() => Array(count).fill(0)) : null;
    if (bases) for (let category = 0; category < count; category++) {
      let up = 0, down = 0;
      data.series.forEach((series, seriesIndex) => {
        const value = series.values[category];
        if (value === null) return;
        if (value >= 0) { bases[seriesIndex][category] = up; up += value; } else { bases[seriesIndex][category] = down; down += value; }
      });
    }
    const right = plot.x + plot.width;
    // The outer tread a step leaves undrawn ends half its neighbouring interval away, inside the plot (ChartPathBuilder).
    function tread(x, neighbour) {
      if (x < plot.x || x > right) return null;
      const end = Math.max(plot.x, Math.min(right, x + (x - neighbour) / 2));
      return Math.abs(end - x) >= .5 ? end : null;
    }
    // A segment's vertices as the native path joins them: straight, or stepping at the start, middle or end of each interval.
    // A series' first segment opens with a start step's tread and its last closes with an end step's.
    function trace(points, first, last) {
      const step = data.step, out = [];
      const opening = step === "start" && first && points.length > 1 ? tread(points[0][0], points[1][0]) : null;
      if (opening !== null) out.push([opening, points[0][1]]);
      out.push(points[0]);
      for (let index = 1; index < points.length; index++) {
        const [x0, y0] = points[index - 1], [x1, y1] = points[index];
        const at = step === "start" ? x0 : step === "middle" ? x0 / 2 + x1 / 2 : x1;
        if (step && step !== "start") out.push([at, y0]);
        if (step && step !== "end") out.push([at, y1]);
        out.push(points[index]);
      }
      const end = points.length - 1, closing = step === "end" && last && end > 0 ? tread(points[end][0], points[end - 1][0]) : null;
      if (closing !== null) out.push([closing, points[end][1]]);
      return out;
    }
    const pathData = vertices => "M" + vertices.map(point => point.join(" ")).join("L");
    data.series.forEach((series, seriesIndex) => {
      if (paths.has(data.type)) {
        const segments = [];
        let points = [];
        series.values.forEach((value, categoryIndex) => {
          if (value === null) { if (points.length) segments.push(points); points = []; return; }
          const base = bases ? bases[seriesIndex][categoryIndex] : 0, x = categoryCoordinate(categoryIndex);
          points.push([x, valueCoordinate(base + value), valueCoordinate(base)]);
        });
        if (points.length) segments.push(points);
        segments.forEach((segment, index) => {
          const first = index === 0, last = index === segments.length - 1;
          const upper = trace(segment.map(([x, y]) => [x, y]), first, last), lower = segment.map(([x, , y]) => [x, y]);
          if (data.type !== "line") element(document, "path", {
            d: pathData(upper.concat(trace(lower, first, last).reverse())) + "Z",
            fill: ink(seriesIndex), "fill-opacity": surface.areaOpacity, stroke: "none" }, svg);
          element(document, "path", { d: pathData(upper), fill: "none", stroke: ink(seriesIndex), "stroke-width": surface.lineWidth }, svg);
        });
      }
      series.values.forEach((raw, categoryIndex) => {
        if (raw === null) return;
        const value = data.type === "win-loss" ? Math.sign(raw) : raw;
        const middle = categoryCoordinate(categoryIndex), position = valueCoordinate(bases ? bases[seriesIndex][categoryIndex] + value : value);
        if (paths.has(data.type)) {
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
    const hoverGeometry = hover ? [width, plot.x, plot.y, plot.width, plot.height, data.categories.map((_, index) => categoryCoordinate(index))] : null;
    return { svg, marks, hoverGeometry, ink, number };
  }
