/*! ChartForgeX hover values: CfxEnhance.mount(scope) shows every series at the nearest sample of chart width sets, at the pointer and for
    the keyboard, from their data block. Needs cfx-shared.js and cfx-chart-data.js; the drawings carry no marks for it. */
(function (w, d) {
  "use strict";
  var E = w.CfxEnhance = w.CfxEnhance || {}, S = w.CfxShared, SET = ".chartforgex-widths", charts = new WeakMap(), active = null;
  if (E.mount || !S) return;
  function near(value, low, high) { return Math.max(low, Math.min(high, value)); }

  // Use SVG paint and CSS attribute values to keep hover free of inline styles.
  var presentation = {
    key: function (line, color) {
      var swatch = S.set(S.make("svg", "cfx-e-tip-key", line), { "aria-hidden": "true" });
      if (color) S.set(S.make("rect", null, swatch), { width: 8, height: 8, fill: color });
    },
    position: function (tip, x, y) {
      if (tip.hasAttribute("style")) tip.removeAttribute("style");
      // Older browsers dock the tip away from the pointer using the same stylesheet.
      tip.classList.toggle("cfx-h-tip-start", x > d.documentElement.clientWidth / 2);
      tip.classList.toggle("cfx-h-tip-top", y > d.documentElement.clientHeight / 2);
      if (!w.CSS.supports("left", "attr(data-cfx-left px, 0px)")) return null;
      return {
        get left() { return tip.getAttribute("data-cfx-left"); },
        set left(value) { tip.setAttribute("data-cfx-left", parseFloat(value)); },
        get top() { return tip.getAttribute("data-cfx-top"); },
        set top(value) { tip.setAttribute("data-cfx-top", parseFloat(value)); }
      };
    }
  };

  function Chart(set, data) {
    var stops = [], index, stop, line, title, colors, byKey = false, width = 0, watch, abort = new AbortController(), live;
    data.positions.forEach(function (row) {
      var same = stops[stops.length - 1];
      if (same && same.x === row.x) same.rows.push(row); else stops.push({ x: row.x, rows: [row] });
    });
    index = stops.length - 1;

    // The drawing the container shows, with the plot it was prepared with.
    function drawing() {
      for (var i = 0; i < data.drawings.length; i++) {
        var h = data.drawings[i], svg = set.querySelector('[data-cfx-width="' + h[0] + '"] svg');
        if (!svg || !svg.getClientRects().length) continue;
        var box = svg.getBoundingClientRect(), view = svg.viewBox.baseVal;
        return { svg: svg, h: h, box: box, sx: box.width / view.width, sy: box.height / view.height };
      }
      return null;
    }
    function px(h, i) {
      var list = h[5], first = stops[0].x;
      return list.length === stops.length ? list[i] : list[0] + (list[1] - list[0]) * (stops[i].x - first) / (stops[stops.length - 1].x - first);
    }
    function inside(h, i) { var x = px(h, i); return Number.isFinite(x) && x >= h[1] - .5 && x <= h[1] + h[3] + .5; }
    function visible(h) {
      var result = [];
      for (var i = 0; i < stops.length; i++) if (!h || inside(h, i)) result.push(i);
      return result;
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
      stops[i].rows.forEach(function (position) {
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
      S.set(stop, { "aria-valuemax": samples.length, "aria-valuenow": samples.indexOf(index) + 1, "aria-valuetext": describe(content(index)) });
    }

    function show(i, x, y) {
      var at = drawing();
      if (!at) { hide(); return; }
      if (active && active !== api) active.hide();
      if (active !== api) start();
      if (line && line.parentNode !== at.svg) line.remove();
      if (!line || !line.parentNode) line = S.set(S.make("line", "cfx-h-line", at.svg), { "aria-hidden": "true" });
      var h = at.h, X = px(h, i);
      S.set(line, { x1: X, x2: X, y1: h[2], y2: h[2] + h[4] });
      if (!byKey) quiet(at.svg);
      var c = content(i);
      c.rows.forEach(function (r) { r.color = paint(r.n, at.svg); });
      S.tip.show(c, x == null ? at.box.left + X * at.sx : x, y == null ? at.box.top + (h[2] + h[4] / 4) * at.sy : y, null, set, presentation);
    }
    // The drawing's own name would open as a second, native tooltip; aria-label keeps it meanwhile.
    function quiet(svg) {
      if (title && title.svg === svg) return;
      restore();
      for (var node = svg.firstElementChild; node; node = node.nextElementSibling) if (node.localName === "title" && svg.hasAttribute("aria-label")) {
        title = { svg: svg, node: node, next: node.nextSibling };
        svg.setAttribute("data-cfx-h-title", node.textContent);
        node.remove();
        return;
      }
    }
    function restore() {
      if (!title) return;
      title.svg.insertBefore(title.node, title.next && title.next.parentNode === title.svg ? title.next : title.svg.firstChild);
      title.svg.removeAttribute("data-cfx-h-title");
      title = null;
    }
    // Page-wide listeners exist only while values are shown, so a removed chart leaves nothing behind.
    function start() {
      active = api; colors = []; width = set.clientWidth;
      live = new AbortController();
      var on = { capture: true, passive: true, signal: live.signal };
      d.addEventListener("pointerdown", function (e) { if (!set.contains(e.target)) hide(); }, on);
      d.addEventListener("scroll", function () { if (byKey) keyboard(); else hide(); }, on);
      w.addEventListener("beforeprint", hide, { signal: live.signal });
      d.addEventListener("keydown", function (e) {
        if (e.key !== "Escape") return;
        // Dismisses the values only, not the dialog around a chart being read.
        if (byKey) { e.preventDefault(); e.stopPropagation(); }
        hide();
      }, { capture: true, signal: live.signal });
      watch = new ResizeObserver(function () {
        if (!set.isConnected || !set.clientWidth) hide();
        else if (set.clientWidth !== width) { width = set.clientWidth; if (byKey) keyboard(); else hide(); }
      });
      watch.observe(set);
    }
    function hide() {
      if (active !== api) return;
      active = null;
      live.abort(); watch.disconnect();
      restore();
      if (line) line.remove();
      S.tip.hide(set);
    }

    function point(e) {
      var at = drawing();
      if (!at) return;
      var h = at.h, x = (e.clientX - at.box.left) / at.sx, y = (e.clientY - at.box.top) / at.sy, best = -1, gap = Infinity;
      if (x < h[1] - 8 || x > h[1] + h[3] + 8 || y < h[2] - 8 || y > h[2] + h[4] + 8) { hide(); return; }
      for (var i = 0; i < stops.length; i++) {
        var distance = Math.abs(px(h, i) - x);
        if (distance < gap && inside(h, i)) { gap = distance; best = i; }
      }
      byKey = false;
      if (best < 0) hide(); else show(best, e.clientX, e.clientY);
    }
    function keyboard(e) {
      var at = drawing(), samples = at ? visible(at.h) : [];
      if (!samples.length) { hide(); return; }
      var first = samples[0], last = samples[samples.length - 1], step = 0;
      if (e) {
        if (e.ctrlKey || e.metaKey || e.altKey) return;
        var forward = px(at.h, last) < px(at.h, first) ? -1 : 1;
        if (e.key === "ArrowRight" || e.key === "ArrowUp") step = forward;
        else if (e.key === "ArrowLeft" || e.key === "ArrowDown") step = -forward;
        else if (e.key === "Home") step = -samples.length;
        else if (e.key === "End") step = samples.length;
        else return;
        e.preventDefault();
      }
      var current = samples.findIndex(function (sample) { return sample >= index; });
      if (current < 0) current = samples.length - 1;
      index = samples[near(current + step, 0, samples.length - 1)];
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
      stop = S.set(S.make("div", "cfx-h-stop", set, 1), { role: "slider", tabindex: "0", "aria-label": data.name, "aria-valuemin": 1, "aria-valuemax": stops.length });
      var at = drawing(), samples = visible(at && at.h);
      if (samples.length) { index = samples[samples.length - 1]; announce(samples); }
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
    var api = { set: set, hide: hide, data: data, remove: function () { hide(); abort.abort(); stop.remove(); set.classList.remove("cfx-h"); } };
    attach();
    return api;
  }

  function sets(scope) {
    scope = scope || d;
    var found = Array.prototype.slice.call(scope.querySelectorAll ? scope.querySelectorAll(SET) : []);
    return scope.matches && scope.matches(SET) ? [scope].concat(found) : found;
  }
  // Adds the values to every width set in scope whose block asks for them, and returns how many were added. Charts already
  // mounted and detached charts are left alone; a chart whose block was replaced is mounted again.
  E.mount = function (scope) {
    if (active && !active.set.isConnected) active.hide();
    return sets(scope).filter(function (set) {
      if (!set.isConnected) return false;
      var data = E.data ? E.data(set) : null, current = charts.get(set);
      if (current && current.data === data) return false;
      if (current) { current.remove(); charts.delete(set); }
      if (!data || !data.drawings || !data.drawings.length || !data.positions.length) return false;
      charts.set(set, Chart(set, data));
      return true;
    }).length;
  };
  E.unmount = function (scope) {
    return sets(scope).filter(function (set) {
      var current = charts.get(set);
      if (!current) return false;
      current.remove();
      return charts.delete(set);
    }).length;
  };
  var script = d.currentScript;
  if (script && script.hasAttribute("data-cfx-manual")) return;
  function all() {
    if (E.data) E.mount(d);
    else E[Symbol.for("ChartForgeX.chartDataReady")] = all;
  }
  if (d.readyState === "loading") d.addEventListener("DOMContentLoaded", all, { once: true }); else all();
})(window, document);
