  // Charts of one range group show the same period. The group keeps it, so a chart that joins later shows it too.
  const rangeGroups = new Map();
  function captureRangeOptions(value) {
    if (value === undefined || value === null || value === false) return null;
    if (value !== true && typeof value !== "object") throw new TypeError("ChartForgeX: range must be true or range options.");
    const { group = null, label = "Reset range", onChange } = value === true ? {} : value;
    if (group !== null) text(group, "range group");
    if (onChange !== undefined && typeof onChange !== "function") throw new TypeError("ChartForgeX: range onChange must be a function.");
    return { group, label: text(label, "range label"), onChange };
  }
  function rangeInstant(value) {
    const instant = value instanceof Date ? value.getTime() : typeof value === "string" ? Date.parse(value) : value;
    if (typeof instant !== "number" || !(Math.abs(instant) <= 8.64e15)) throw new TypeError("ChartForgeX: a range takes two instants.");
    return instant;
  }
  function captureRange(range) {
    if (range === null || range === undefined) return null;
    const from = rangeInstant(range.from), to = rangeInstant(range.to);
    if (!(to > from)) throw new RangeError("ChartForgeX: a range ends after it starts.");
    return [from, to];
  }
  // The part of a scatter to show: from and to across, low and high upwards. A pair left out keeps its whole axis.
  function captureArea(range, data) {
    if (range === null || range === undefined) return null;
    const whole = pointArea(data), area = whole.slice();
    const pair = (at, from, to, read) => {
      if ((from ?? null) === null && (to ?? null) === null) return false;
      const ends = [from, to].map(read);
      if (!(ends[1] > ends[0])) throw new RangeError("ChartForgeX: a range ends after it starts.");
      if (!(ends[1] - ends[0] >= 1e-12 * Math.max(Math.abs(ends[0]), Math.abs(ends[1])) && ends[1] - ends[0] < Infinity))
        throw new RangeError("ChartForgeX: a range needs two ends that can be told apart.");
      [area[at], area[at + 1]] = ends;
      return true;
    };
    const finite = value => { if (!Number.isFinite(value)) throw new TypeError("ChartForgeX: a scatter's range takes finite numbers."); return value; };
    const given = [pair(0, range.from, range.to, data.clock ? rangeInstant : finite), pair(2, range.low, range.high, finite)];
    if (!given.includes(true)) throw new TypeError("ChartForgeX: a scatter's range takes from and to, low and high, or all four.");
    return sameRange(area, whole) ? null : area;
  }
  const sameRange = (a, b) => a === b || !!a && !!b && a.every((value, index) => value === b[index]);
  // Drag across the plot to zoom into a period, or into an area of a scatter; double-click to return. The same moves are on the
  // keyboard: + and - zoom, Shift with an arrow moves, 0 returns. A range is two ends across, then two up when it is an area.
  // `chart` reads and changes the drawing that is current when a gesture needs it.
  function navigateRange(host, chart, signal) {
    const document = host.ownerDocument;
    let drag = null, dragged = false;
    const local = event => {
      const matrix = chart.svg().getScreenCTM();
      return matrix ? new global.DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse()) : null;
    };
    const share = value => Math.max(0, Math.min(1, value));
    // The pointer's place on each axis.
    function values(point) {
      const { plot, span } = chart.drawn(), shares = [share((point.x - plot.x) / plot.width), share((plot.y + plot.height - point.y) / plot.height)];
      return shares.slice(0, span.length / 2).map((part, axis) => span[2 * axis] + part * (span[2 * axis + 1] - span[2 * axis]));
    }
    function cancel() {
      if (!drag) return;
      drag.band?.remove();
      if (host.hasPointerCapture?.(drag.id)) host.releasePointerCapture(drag.id);
      drag = null;
    }
    // The start is kept as data values, so the band stays on its data while live periods move the plot. Returns which axes the
    // band is wide enough to zoom: a drag along one axis of a scatter zooms that one alone.
    function band(point) {
      const { plot, span } = chart.drawn(), at = axis => share((drag.from[axis] - span[2 * axis]) / (span[2 * axis + 1] - span[2 * axis]));
      const flat = span.length > 2, a = plot.x + at(0) * plot.width, b = Math.max(plot.x, Math.min(plot.x + plot.width, point.x));
      const c = flat ? plot.y + plot.height - at(1) * plot.height : plot.y, d = flat ? Math.max(plot.y, Math.min(plot.y + plot.height, point.y)) : c;
      const wide = Math.abs(b - a) >= 8, tall = flat && Math.abs(d - c) >= 8;
      if (drag.band?.parentNode !== chart.svg()) {
        drag.band?.remove();
        drag.band = element(document, "rect", { "data-cfx-range-band": "", "aria-hidden": "true", fill: "var(--cfx-series-1," + surface.palette[0] + ")",
          "fill-opacity": .18, stroke: "var(--cfx-series-1," + surface.palette[0] + ")", "stroke-opacity": .7, "pointer-events": "none" }, chart.svg());
      }
      const box = { ...(tall && !wide ? { x: plot.x, width: plot.width } : { x: Math.min(a, b), width: Math.abs(b - a) }),
        ...(tall ? { y: Math.min(c, d), height: Math.abs(d - c) } : { y: plot.y, height: plot.height }) };
      for (const [name, value] of Object.entries(box)) drag.band.setAttribute(name, value);
      return [wide, tall];
    }
    const on = (type, handler, options) => host.addEventListener(type, handler, { signal, ...options });
    on("pointerdown", event => {
      dragged = false;
      if (drag) { cancel(); return; }
      if (event.button !== 0 || !event.isPrimary || !chart.drawn().span || !chart.svg().contains(event.target) || event.target.closest("[data-cfx-range-reset]")) return;
      const point = local(event), { plot } = chart.drawn();
      if (!point || point.x < plot.x || point.x > plot.x + plot.width || point.y < plot.y || point.y > plot.y + plot.height) return;
      drag = { id: event.pointerId, x: point.x, y: point.y, from: values(point), band: null };
    });
    on("pointermove", event => {
      if (drag?.id !== event.pointerId) return;
      if (chart.drawn().span?.length !== 2 * drag.from.length) { cancel(); return; } // The chart was replaced by one of another kind.
      const point = local(event);
      if (!point || !drag.band && Math.abs(point.x - drag.x) < 5 && !(drag.from.length > 1 && Math.abs(point.y - drag.y) >= 5)) return;
      if (!drag.band) { dragged = true; host.setPointerCapture?.(drag.id); }
      band(point);
    });
    on("pointerup", event => {
      if (drag?.id !== event.pointerId) return;
      const { span } = chart.drawn();
      if (span?.length !== 2 * drag.from.length) { cancel(); return; }
      const point = drag.band && local(event), zoomed = point ? band(point) : [], from = drag.from, to = point && values(point), next = span.slice();
      cancel();
      let changed = false;
      from.forEach((value, axis) => {
        if (!zoomed[axis] || value === to[axis]) return;
        next[2 * axis] = Math.min(value, to[axis]); next[2 * axis + 1] = Math.max(value, to[axis]);
        changed = true;
      });
      if (changed) chart.show(next);
    });
    on("pointercancel", cancel);
    // Before a drag shows its band nothing captures the pointer, so a release outside the chart isn't heard.
    on("pointerleave", event => { if (drag?.id === event.pointerId && !drag.band) cancel(); });
    on("selectstart", event => { if (drag) event.preventDefault(); });
    // A drag that ends over a mark isn't a click on it.
    on("click", event => {
      if (dragged) { dragged = false; event.stopPropagation(); return; }
      if (event.target.closest?.("[data-cfx-range-reset]")) { event.stopPropagation(); chart.show(null); }
    }, { capture: true });
    on("dblclick", event => { if (chart.view() && chart.svg().contains(event.target)) { event.preventDefault(); chart.show(null); } });
    on("keydown", event => {
      if (event.key === "Escape" && drag) { cancel(); event.preventDefault(); event.stopPropagation(); return; }
      if (event.altKey || event.ctrlKey || event.metaKey) return;
      const reset = event.target.closest?.("[data-cfx-range-reset]") && (event.key === "Enter" || event.key === " ");
      if ((reset || event.key === "0") && chart.view()) { event.preventDefault(); event.stopPropagation(); chart.show(null); return; }
      const extent = chart.extent(), shown = chart.view() || extent;
      if (!extent || !(extent[1] > extent[0])) return;
      const axes = Array.from({ length: shown.length / 2 }, (_, index) => 2 * index), next = shown.slice();
      if (event.key === "+" || event.key === "=" || event.key === "-" || event.key === "_") {
        // Zoom keeps the observation being read in view, or the middle of the plot.
        const focus = chart.reading(), closest = chart.closest(), closer = event.key === "+" || event.key === "=";
        for (const at of axes) {
          const from = shown[at], length = shown[at + 1] - from, value = focus?.[at / 2];
          const zoomed = closer ? Math.min(length, Math.max(closest[at / 2], length / 2)) : length * 2;
          const centre = value >= from && value <= shown[at + 1] ? value : from + length / 2, part = (centre - from) / length;
          if (zoomed === length) continue;
          if (zoomed >= extent[at + 1] - extent[at]) { next[at] = extent[at]; next[at + 1] = extent[at + 1]; }
          else { next[at] = centre - zoomed * part; next[at + 1] = centre + zoomed * (1 - part); }
        }
      } else if (event.shiftKey && (event.key === "ArrowLeft" || event.key === "ArrowRight" || axes.length > 1 && (event.key === "ArrowUp" || event.key === "ArrowDown"))) {
        // A period as wide as the data has nowhere to move. Whole milliseconds keep its length.
        const at = event.key === "ArrowUp" || event.key === "ArrowDown" ? 2 : 0, length = shown[at + 1] - shown[at];
        if (!chart.view() || length >= extent[at + 1] - extent[at]) return;
        const move = (chart.timed(at) ? Math.max(1, Math.round(length / 4)) : length / 4) * (event.key === "ArrowLeft" || event.key === "ArrowDown" ? -1 : 1);
        next[at] += move; next[at + 1] += move;
      } else return;
      event.preventDefault(); event.stopPropagation();
      // Stay on the data.
      for (const at of axes) {
        const shift = Math.max(0, extent[at] - next[at]) - Math.max(0, next[at + 1] - extent[at + 1]);
        if (shift) { next[at] += shift; next[at + 1] += shift; }
      }
      const whole = sameRange(next, extent);
      if (!whole || chart.view()) chart.show(whole ? null : next);
    }, { capture: true });
    return { cancel };
  }
