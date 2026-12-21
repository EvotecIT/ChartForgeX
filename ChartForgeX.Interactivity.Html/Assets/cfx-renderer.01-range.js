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
  // Drag across the plot to zoom into a period, double-click to return. The same moves are on the keyboard: + and - zoom,
  // Shift with an arrow moves, 0 returns. `chart` reads and changes the drawing that is current when a gesture needs it.
  function navigateRange(host, chart, signal) {
    const document = host.ownerDocument;
    let drag = null, dragged = false;
    const local = event => {
      const matrix = chart.svg().getScreenCTM();
      return matrix ? new global.DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse()) : null;
    };
    function instant(x) {
      const { plot, span } = chart.drawn();
      return span[0] + Math.max(0, Math.min(1, (x - plot.x) / plot.width)) * (span[1] - span[0]);
    }
    function cancel() {
      if (!drag) return;
      drag.band?.remove();
      if (host.hasPointerCapture?.(drag.id)) host.releasePointerCapture(drag.id);
      drag = null;
    }
    // The start is kept as an instant, so the band stays on its data while live periods move the plot.
    function band(x) {
      const { plot, span } = chart.drawn(), at = value => plot.x + Math.max(0, Math.min(1, (value - span[0]) / (span[1] - span[0]))) * plot.width;
      const a = at(drag.from), b = Math.max(plot.x, Math.min(plot.x + plot.width, x));
      if (drag.band?.parentNode !== chart.svg()) {
        drag.band?.remove();
        drag.band = element(document, "rect", { "data-cfx-range-band": "", "aria-hidden": "true", fill: "var(--cfx-series-1," + surface.palette[0] + ")",
          "fill-opacity": .18, stroke: "var(--cfx-series-1," + surface.palette[0] + ")", "stroke-opacity": .7, "pointer-events": "none" }, chart.svg());
      }
      for (const [name, value] of Object.entries({ x: Math.min(a, b), y: plot.y, width: Math.abs(b - a), height: plot.height })) drag.band.setAttribute(name, value);
      return Math.abs(b - a);
    }
    const on = (type, handler, options) => host.addEventListener(type, handler, { signal, ...options });
    on("pointerdown", event => {
      dragged = false;
      if (drag) { cancel(); return; }
      if (event.button !== 0 || !event.isPrimary || !chart.drawn().span || !chart.svg().contains(event.target) || event.target.closest("[data-cfx-range-reset]")) return;
      const point = local(event), { plot } = chart.drawn();
      if (!point || point.x < plot.x || point.x > plot.x + plot.width || point.y < plot.y || point.y > plot.y + plot.height) return;
      drag = { id: event.pointerId, x: point.x, from: instant(point.x), band: null };
    });
    on("pointermove", event => {
      if (drag?.id !== event.pointerId) return;
      if (!chart.drawn().span) { cancel(); return; } // The chart was replaced by one without time.
      const point = local(event);
      if (!point || !drag.band && Math.abs(point.x - drag.x) < 5) return;
      if (!drag.band) { dragged = true; host.setPointerCapture?.(drag.id); }
      band(point.x);
    });
    on("pointerup", event => {
      if (drag?.id !== event.pointerId) return;
      if (!chart.drawn().span) { cancel(); return; }
      const point = drag.band && local(event), wide = point && band(point.x) >= 8, from = drag.from, to = point && instant(point.x);
      cancel();
      if (wide && from !== to) chart.show([Math.min(from, to), Math.max(from, to)]);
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
      const length = shown[1] - shown[0];
      let next;
      if (event.key === "+" || event.key === "=" || event.key === "-" || event.key === "_") {
        // Zoom keeps the observation being read in view, or the middle of the plot.
        const focus = chart.reading(), centre = focus !== null && focus >= shown[0] && focus <= shown[1] ? focus : shown[0] + length / 2;
        const closer = event.key === "+" || event.key === "=";
        const zoomed = closer ? Math.min(length, Math.max(chart.closest(), length / 2)) : length * 2, share = (centre - shown[0]) / length;
        next = zoomed === length ? chart.view() : zoomed >= extent[1] - extent[0] ? null : [centre - zoomed * share, centre + zoomed * (1 - share)];
      } else if (event.shiftKey && (event.key === "ArrowLeft" || event.key === "ArrowRight")) {
        // A period as wide as the data has nowhere to move. Whole milliseconds keep its length.
        if (!chart.view() || length >= extent[1] - extent[0]) return;
        const move = Math.max(1, Math.round(length / 4)) * (event.key === "ArrowLeft" ? -1 : 1);
        next = [shown[0] + move, shown[1] + move];
      } else return;
      event.preventDefault(); event.stopPropagation();
      if (next) {
        // Stay on the data.
        const shift = Math.max(0, extent[0] - next[0]) - Math.max(0, next[1] - extent[1]);
        next = [next[0] + shift, next[1] + shift];
      }
      if (next || chart.view()) chart.show(next);
    }, { capture: true });
    return { cancel };
  }
