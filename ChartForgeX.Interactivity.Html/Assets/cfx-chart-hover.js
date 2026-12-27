/*! ChartForgeX hover values: CfxEnhance.mount(scope) shows series at the nearest sample of a width set or data-rendered chart,
    at the pointer and for the keyboard. Needs cfx-shared.js and cfx-chart-data.js. */
(function (w, d) {
  "use strict";
  var E = w.CfxEnhance = w.CfxEnhance || {}, S = w.CfxShared, WIDTHS = ".chartforgex-widths", DATA = ".chartforgex-data[data-cfx-hover]",
    SET = WIDTHS + ", " + DATA, bridge = Symbol.for("ChartForgeX.dataHover"), charts = new WeakMap(), paused = new WeakSet(), active = null;
  if (E.mount || !S) return;
  var manual = d.currentScript && d.currentScript.hasAttribute("data-cfx-manual");
  function near(value, low, high) { return Math.max(low, Math.min(high, value)); }
  function enclosingFrames(document, outerDocument) {
    var frames = [], frame;
    while (document !== outerDocument && (frame = document.defaultView?.frameElement)) {
      frames.push(frame);
      document = frame.ownerDocument;
    }
    return frames;
  }

  // Use SVG paint and CSS attribute values to keep hover free of inline styles.
  var presentation = {
    key: function (line, color) {
      var swatch = S.set(S.make("svg", "cfx-e-tip-key", line), { "aria-hidden": "true" });
      if (color) S.set(S.make("rect", null, swatch), { width: 8, height: 8, fill: color });
    },
    point: function (anchor, tip, x, y) {
      // The parent page can supply the tooltip and stylesheet for a chart in a same-origin frame.
      enclosingFrames(anchor.ownerDocument, tip.ownerDocument).forEach(function (frame) {
        var bounds = frame.getBoundingClientRect();
        x = bounds.left + (frame.clientLeft + x) * (bounds.width / frame.offsetWidth || 1);
        y = bounds.top + (frame.clientTop + y) * (bounds.height / frame.offsetHeight || 1);
      });
      return [x, y];
    },
    position: function (tip, x, y) {
      if (tip.hasAttribute("style")) tip.removeAttribute("style");
      // Older browsers dock the tip away from the pointer using the same stylesheet.
      var document = tip.ownerDocument;
      tip.classList.toggle("cfx-h-tip-start", x > document.documentElement.clientWidth / 2);
      tip.classList.toggle("cfx-h-tip-top", y > document.documentElement.clientHeight / 2);
      if (!document.defaultView.CSS.supports("left", "attr(data-cfx-left px, 0px)")) return null;
      return {
        get left() { return tip.getAttribute("data-cfx-left"); },
        set left(value) { tip.setAttribute("data-cfx-left", parseFloat(value)); },
        get top() { return tip.getAttribute("data-cfx-top"); },
        set top(value) { tip.setAttribute("data-cfx-top", parseFloat(value)); }
      };
    }
  };

  function Chart(set, data, rendered) {
    var stops, index, stop, line, title, markTitle, colors, byKey = false, pointer = null, width = 0, watch, abort = new AbortController(), live;
    // A data-rendered chart names its stops on request, so a long one makes no list of them.
    function readStops() {
      if (rendered) { index = data.count - 1; return; }
      stops = [];
      data.positions.forEach(function (row) {
        var same = stops[stops.length - 1];
        if (same && same.x === row.x) same.rows.push(row); else stops.push({ x: row.x, rows: [row] });
      });
      index = stops.length - 1;
    }
    readStops();
    function count() { return rendered ? data.count : stops.length; }
    // A live scatter can hold no reading for a while, and then has no stop to name.
    function id(i) { return i < 0 ? "" : rendered ? data.id(i) : stops[i].rows[0].id; }

    // The drawing the container shows, with the plot it was prepared with.
    function drawing() {
      if (rendered) {
        var matrix = rendered.svg.getScreenCTM();
        return matrix && rendered.svg.getClientRects().length ? { svg: rendered.svg, h: rendered.h, matrix: matrix } : null;
      }
      for (var i = 0; i < data.drawings.length; i++) {
        var h = data.drawings[i], svg = set.querySelector('[data-cfx-width="' + h[0] + '"] svg');
        if (!svg || !svg.getClientRects().length) continue;
        var box = svg.getBoundingClientRect(), view = svg.viewBox.baseVal;
        return { svg: svg, h: h, box: box, sx: box.width / view.width, sy: box.height / view.height };
      }
      return null;
    }
    function px(h, i) {
      if (h.x) return h.x(i);
      var list = h[5], first = stops[0].x;
      return list.length === stops.length ? list[i] : list[0] + (list[1] - list[0]) * (stops[i].x - first) / (stops[stops.length - 1].x - first);
    }
    function inside(h, i) { var x = px(h, i); return Number.isFinite(x) && x >= h[1] - .5 && x <= h[1] + h[3] + .5; }
    // The stops in the plot from the first to the last, or all of them while the chart is hidden.
    function visible(h) {
      if (h && h.stops) return listed(h.stops);
      if (rendered) {
        var first = h ? h.first : 0, last = h ? h.last : data.count - 1;
        return { length: Math.max(0, last - first + 1), at: function (n) { return first + n; }, from: function (i) { return Math.max(0, i - first); } };
      }
      var result = [];
      for (var i = 0; i < stops.length; i++) if (!h || inside(h, i)) result.push(i);
      return listed(result);
    }
    function listed(result) {
      return { length: result.length, at: function (n) { return result[n]; }, from: function (i) { var n = result.findIndex(function (sample) { return sample >= i; }); return n < 0 ? result.length : n; } };
    }

    function paint(n, svg) {
      var color = data.series[n].paint;
      if (!color) return "";
      if (colors[n] == null) {
        // The paint may name a custom property of the chart, so it is resolved inside it.
        var probe = S.set(S.make("rect", null, svg), { fill: color, visibility: "hidden", "aria-hidden": "true" });
        colors[n] = w.getComputedStyle(probe).fill;
        probe.remove();
      }
      return colors[n];
    }
    function content(i) {
      var head = "", rows = [];
      (rendered ? [i] : stops[i].rows).forEach(function (position) {
        var row = data.row(position);
        head = head || row.text;
        row.cells.forEach(function (cell, n) {
          if (cell !== undefined) rows.push({ n: n, value: cell ? cell.text : "", name: data.series[n].name, gap: !cell });
        });
      });
      return { head: head, rows: rows };
    }
    function describe(c) {
      return [c.head].concat(c.rows.map(function (r) { return (r.name + " " + (r.gap ? data.gapText : r.value)).trim(); })).join(", ");
    }
    function announce(samples) {
      // A view can hold no value; the stop stays, since its keys lead back out of that view.
      var place = Math.min(samples.from(index), samples.length - 1);
      S.set(stop, { "aria-valuemin": samples.length ? 1 : 0, "aria-valuemax": samples.length, "aria-valuenow": place + 1,
        "aria-valuetext": samples.length ? describe(content(samples.at(place))) : data.gapText });
      if (rendered) stop.setAttribute("data-cfx-x", id(index)); // The renderer zooms around the value being read.
    }

    function show(i, x, y, mark) {
      var at = drawing();
      if (!at) { hide(); return; }
      if (active && active !== api) active.hide();
      if (active !== api) start();
      if (line && line.parentNode !== at.svg) line.remove();
      var h = at.h, frame = h.frame || h, X = px(h, i), Y = h.y ? h.y(i) : frame[2] + frame[4] / 4;
      // A line marks a sample every series shares, a ring the one point of a scatter.
      if (!line || !line.parentNode) line = S.set(S.make(h.y ? "circle" : "line", "cfx-h-line", at.svg), { "aria-hidden": "true" });
      S.set(line, h.y ? { cx: X, cy: Y, r: 8, fill: "none" } : { x1: X, x2: X, y1: frame[2], y2: frame[2] + frame[4] });
      if (!byKey) {
        title = quiet(at.svg.hasAttribute("aria-label") && at.svg, title);
        markTitle = quiet(mark, markTitle);
      }
      var c = content(i);
      c.rows.forEach(function (r) { r.color = paint(r.n, at.svg); });
      if (x == null) {
        var point = at.matrix && new DOMPoint(X, Y).matrixTransform(at.matrix);
        x = point ? point.x : at.box.left + X * at.sx;
        y = point ? point.y : at.box.top + Y * at.sy;
      }
      S.tip.show(c, x, y, null, set, presentation);
    }
    // The drawing's own name would open as a second, native tooltip; aria-label keeps it meanwhile.
    function quiet(element, saved) {
      if (saved && saved.element === element) return saved;
      restore(saved);
      for (var node = element && element.firstElementChild; node; node = node.nextElementSibling) if (node.localName === "title") {
        var removed = { element: element, node: node, next: node.nextSibling };
        element.setAttribute("data-cfx-h-title", node.textContent);
        node.remove();
        return removed;
      }
      return null;
    }
    function restore(saved) {
      if (!saved) return;
      var element = saved.element;
      element.insertBefore(saved.node, saved.next && saved.next.parentNode === element ? saved.next : element.firstChild);
      element.removeAttribute("data-cfx-h-title");
    }
    // Page-wide listeners exist only while values are shown, so a removed chart leaves nothing behind.
    function start() {
      active = api; colors = []; width = set.clientWidth;
      live = new AbortController();
      var on = { capture: true, passive: true, signal: live.signal };
      var documents = new Set([d, set.ownerDocument]);
      enclosingFrames(set.ownerDocument, d).forEach(function (frame) { documents.add(frame.ownerDocument); });
      documents.forEach(function (document) {
        document.addEventListener("pointerdown", function (e) { if (!set.contains(e.target)) hide(); }, on);
        document.addEventListener("scroll", function () { if (byKey) keyboard(); else hide(); }, on);
        document.defaultView.addEventListener("beforeprint", hide, { signal: live.signal });
        document.addEventListener("keydown", function (e) {
          if (e.key !== "Escape") return;
          // Dismisses the values only, not the dialog around a chart being read.
          if (byKey) { e.preventDefault(); e.stopPropagation(); }
          hide();
        }, { capture: true, signal: live.signal });
      });
      watch = new ResizeObserver(function () {
        if (!set.isConnected || !set.clientWidth) hide();
        else if (!rendered && set.clientWidth !== width) { width = set.clientWidth; if (byKey) keyboard(); else hide(); }
      });
      watch.observe(set);
    }
    function hide() {
      if (active !== api) return;
      active = null;
      live.abort(); watch.disconnect();
      restore(title); restore(markTitle);
      title = markTitle = null;
      if (line) line.remove();
      S.tip.hide(set);
    }

    function point(e) {
      var at = drawing();
      if (!at) return;
      var h = at.h, frame = h.frame || h, point = at.matrix && new DOMPoint(e.clientX, e.clientY).matrixTransform(at.matrix.inverse()),
        x = point ? point.x : (e.clientX - at.box.left) / at.sx, y = point ? point.y : (e.clientY - at.box.top) / at.sy, best = -1, gap = Infinity;
      if (x < frame[1] - 8 || x > frame[1] + frame[3] + 8 || y < frame[2] - 8 || y > frame[2] + frame[4] + 8) { hide(); return; }
      if (h.nearest) best = h.nearest(x, y);
      else for (var i = 0; i < stops.length; i++) {
        var distance = Math.abs(px(h, i) - x);
        if (distance < gap && inside(h, i)) { gap = distance; best = i; }
      }
      byKey = false; pointer = { x: e.clientX, y: e.clientY };
      if (best < 0) hide(); else show(best, e.clientX, e.clientY, rendered && at.svg.contains(e.target) && e.target.closest("[data-cfx-category]"));
    }
    function keyboard(e) {
      var at = drawing(), samples = at ? visible(at.h) : [];
      if (!samples.length) {
        if (at) announce(samples);
        hide();
        return;
      }
      var step = 0;
      if (e) {
        if (e.ctrlKey || e.metaKey || e.altKey) return;
        var forward = px(at.h, samples.at(samples.length - 1)) < px(at.h, samples.at(0)) && !at.h.y ? -1 : 1;
        if (e.key === "ArrowRight" || e.key === "ArrowUp") step = forward;
        else if (e.key === "ArrowLeft" || e.key === "ArrowDown") step = -forward;
        else if (e.key === "Home") step = -samples.length;
        else if (e.key === "End") step = samples.length;
        else return;
        e.preventDefault();
      }
      index = samples.at(near(Math.min(samples.from(index), samples.length - 1) + step, 0, samples.length - 1));
      byKey = true;
      announce(samples); show(index);
    }

    function attach() {
      set.querySelectorAll(":scope > .cfx-h-stop, :scope > [data-cfx-width] svg > .cfx-h-line").forEach(function (copy) { copy.remove(); });
      set.querySelectorAll(":scope > [data-cfx-width] svg[data-cfx-h-title]").forEach(function (svg) {
        var copiedTitle = S.make("title");
        copiedTitle.textContent = svg.getAttribute("data-cfx-h-title");
        svg.insertBefore(copiedTitle, svg.firstChild);
        svg.removeAttribute("data-cfx-h-title");
      });
      set.classList.add("cfx-h");
      stop = S.set(S.make("div", "cfx-h-stop", set, 1), { role: "slider", tabindex: "0", "aria-label": data.name, "aria-valuemin": 1, "aria-valuemax": count() });
      var at = drawing(), samples = visible(at && at.h);
      if (samples.length) index = samples.at(samples.length - 1);
      announce(samples);
      function on(target, type, handler) { target.addEventListener(type, handler, { passive: type.indexOf("pointer") === 0, signal: abort.signal }); }
      on(set, "pointermove", function (e) { if (e.pointerType !== "touch") point(e); });
      on(set, "pointerdown", function (e) { if (e.pointerType === "touch") point(e); });
      // A tap keeps its values until the next tap or scroll; the page scrolls as usual.
      on(set, "pointerleave", function (e) { if (e.pointerType !== "touch" && !byKey) hide(); });
      on(set, "pointercancel", hide);
      on(stop, "keydown", keyboard);
      on(stop, "focus", function () {
        var shown = true;
        try { shown = stop.matches(":focus-visible"); } catch (x) { }
        if (shown) keyboard();
      });
      on(stop, "blur", function () { if (byKey) hide(); });
    }
    function update(next) {
      if (next === rendered) return;
      // Values under a resting pointer follow live data, as the keyboard's do.
      var showing = active === api, showKeyboard = byKey && showing, resting = showing && !byKey && pointer, previous = index, reading = id(index);
      hide();
      rendered = next;
      if (next.data !== data) {
        data = next.data;
        readStops();
        // A sliding window moves the value being read towards the start, if anywhere.
        var match = data.find ? data.find(reading) : Math.min(previous, count() - 1);
        if (!data.find) {
          while (match >= 0 && id(match) !== reading) match--;
          for (var later = previous + 1; match < 0 && later < count(); later++) if (id(later) === reading) match = later;
        }
        index = match >= 0 ? match : previous < 0 ? index : Math.min(previous, index);
        stop.setAttribute("aria-label", data.name);
      }
      if (showKeyboard) keyboard();
      else {
        announce(visible(rendered.h));
        if (resting) {
          var under = set.getRootNode().elementFromPoint?.(resting.x, resting.y);
          point({ clientX: resting.x, clientY: resting.y, target: under && set.contains(under) ? under : set });
        }
      }
    }
    var api = { set: set, hide: hide, data: data, update: update, remove: function () { hide(); abort.abort(); stop.remove(); set.classList.remove("cfx-h"); } };
    attach();
    return api;
  }

  function sets(scope) {
    scope = scope || d;
    var found = Array.prototype.slice.call(scope.querySelectorAll ? scope.querySelectorAll(SET) : []);
    return scope.matches && scope.matches(SET) ? [scope].concat(found) : found;
  }
  function sync(set) {
    var current = charts.get(set), rendered = set.matches(DATA) && w.ChartForgeXRenderer?.[bridge]?.(set),
      data = rendered ? rendered.data : set.matches(WIDTHS) && E.data && E.data(set);
    if (rendered && current) { current.update(rendered); return false; }
    if (data && current && current.data === data) return false;
    if (current) { current.remove(); charts.delete(set); }
    if (!data?.count && !data?.positions?.length || (!rendered && !data.drawings?.length)) return false;
    charts.set(set, Chart(set, data, rendered));
    return true;
  }
  // Adds values to opted-in charts in scope and returns how many were added.
  E.mount = function (scope) {
    if (active && !active.set.isConnected) active.hide();
    return sets(scope).filter(function (set) {
      if (!set.isConnected) return false;
      paused.delete(set);
      return sync(set);
    }).length;
  };
  E.unmount = function (scope) {
    return sets(scope).filter(function (set) {
      if (set.matches(DATA)) paused.add(set);
      var current = charts.get(set);
      if (!current) return false;
      current.remove();
      return charts.delete(set);
    }).length;
  };
  // The renderer calls this after accepting a drawing, including after resize, and when its owner is destroyed.
  E[bridge] = function (set) {
    if (charts.has(set) || !manual && set.isConnected && !paused.has(set)) sync(set);
  };
  if (manual) return;
  function all() {
    if (E.data) E.mount(d);
    else E[Symbol.for("ChartForgeX.chartDataReady")] = all;
  }
  if (d.readyState === "loading") d.addEventListener("DOMContentLoaded", all, { once: true }); else all();
})(window, document);
