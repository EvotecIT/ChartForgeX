  const hoverBridge = Symbol.for("ChartForgeX.dataHover"), hoverDrawings = new WeakMap();
  function create(host, input, options = {}, block = null) {
    // The host can belong to another document of the page, such as a frame it prints from; the chart is drawn there.
    if (host?.nodeType !== 1 || typeof host.ownerDocument?.createElementNS !== "function") throw new TypeError("ChartForgeX: a host element is required.");
    if (options.onSelect !== undefined && typeof options.onSelect !== "function")
      throw new TypeError("ChartForgeX: onSelect must be a function.");
    if (options.compact !== undefined && typeof options.compact !== "boolean")
      throw new TypeError("ChartForgeX: compact must be a boolean.");
    if (options.signal !== undefined && !(options.signal instanceof global.AbortSignal))
      throw new TypeError("ChartForgeX: signal must be an AbortSignal.");
    if (options.signal?.aborted) throw new DOMException("Chart rendering cancelled.", "AbortError");
    // `stop` is the mark holding the roving tab stop; `pending` is the chart staged by `batch`, drawn once at its end.
    let data = capture(input), selected = null, stop = null, pending = null, batching = false, disposed = false, frame = 0, svg, marks = [];
    const document = host.ownerDocument, listeners = new AbortController(), gapText = host.getAttribute("data-cfx-hover");
    let hoverData, hoverDrawing, renderedWidth;
    const same = (detail, other) => !!other && detail.seriesId === other.seriesId && detail.categoryId === other.categoryId;
    function requireActive() { if (disposed) throw new Error("ChartForgeX: renderer is destroyed."); }
    function setStop(target) {
      if (stop === target) return;
      stop?.node.setAttribute("tabindex", "-1");
      target.node.setAttribute("tabindex", "0");
      stop = target;
    }
    const hostWidth = () => Math.max(120, host.clientWidth || 640);
    function publishHover() {
      if (gapText === null) return;
      if (hoverDrawing) hoverDrawings.set(host, hoverDrawing); else hoverDrawings.delete(host);
      global.CfxEnhance?.[hoverBridge]?.(host);
    }
    function render(next) {
      const width = hostWidth();
      const hover = gapText !== null && (next.type === "line" || next.type === "area") && next.categories.length > 0;
      const result = drawing(document, next, width, options.onSelect, selected, options.compact === true, hover);
      if (data !== next) { block = null; hoverData = null; }
      if (hover && !hoverData) {
        const source = block, { ink, number } = result;
        hoverData = {
          name: source?.name || next.label, gapText,
          series: next.series.map((series, index) => ({ name: source?.series[index].name ?? series.name, paint: ink(index) })),
          positions: next.categories.map((category, index) => ({ x: index, id: category.id })),
          row({ x }) {
            if (source) return source.row(source.positions[x]);
            return { text: next.categories[x].label, cells: next.series.map(series => series.values[x] === null ? null :
              { text: series.texts?.[x] ?? number.format(series.values[x]) }) };
          }
        };
      }
      const active = host.getRootNode().activeElement;
      const focused = marks.find(mark => mark.node === active)?.detail;
      const emptyFocused = !!svg && active === svg;
      const hadTabStop = stop !== null || svg?.hasAttribute("tabindex");
      if (svg) svg.replaceWith(result.svg); else host.appendChild(result.svg);
      svg = result.svg; marks = result.marks; data = next; renderedWidth = width;
      hoverDrawing = hover ? { svg, h: result.hoverGeometry, data: hoverData } : null;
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
      if (owners.get(host) === controller) publishHover();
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
      frame = global.requestAnimationFrame(() => { frame = 0; if (!disposed && hostWidth() !== renderedWidth) render(data); });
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
        if (owners.get(host) === controller) {
          owners.delete(host);
          hoverDrawing = null;
          publishHover();
        }
      }
    });
    render(data);
    const previous = owners.get(host);
    owners.set(host, controller);
    previous?.destroy();
    publishHover();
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
    // The drawing shows the chart's own title; its accessible name stays on the figure the fragment writes.
    const named = { label: draw.title || data.name, showTitle: !!draw.title, description: draw.desc || null, height: draw.h ? Math.min(20000, Math.max(80, draw.h)) : undefined,
      paint: { text: ink[0], muted: ink[1], grid: ink[2], series: draw.type === "heatmap" ? [] : (data.series || []).map(series => series.paint) } };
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
    return { type: draw.type, ...named, valueTicks: draw.vv || null, valueLabels: draw.vt ? list(draw.vt).map(reference => dictionary[reference]) : null,
      categories: rows.map((row, index) => data.time ? { id: String(index), label: row.text || new Date(row.x).toISOString(), instant: new Date(row.x).toISOString() }
        : { id: String(index), label: row.text || String(row.x) }),
      series: data.series.map((series, index) => ({ id: series.key || String(index), name: series.name || series.key || String(index + 1),
        values: rows.map(row => row.cells[index] ? row.cells[index].value : null),
        texts: rows.map(row => row.cells[index] ? row.cells[index].text : null) })) };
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
      if (!data?.draw || current === data && owners.has(host)) continue;
      try {
        create(host, fromBlock(data), undefined, data);
        mounted.set(host, data);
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
      const chart = owners.get(host);
      if (!chart && !mounted.has(host)) continue;
      chart?.destroy();
      mounted.delete(host);
      released++;
    }
    return released;
  }
  global.ChartForgeXRenderer = Object.freeze({
    create: (host, input, options) => create(host, input, options), mount, unmount,
    [hoverBridge]: host => hoverDrawings.get(host)
  });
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
