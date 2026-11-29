/*! ChartForgeX hover values: CfxEnhance.mount(scope) shows every series at the nearest sample of chart width sets, at the pointer and for
    the keyboard, from their data block. Needs cfx-shared.js and cfx-chart-data.js; the drawings carry no marks for it. */
(function (w, d) {
  "use strict";
  var E = w.CfxEnhance = w.CfxEnhance || {}, S = w.CfxShared, SET = ".chartforgex-widths", charts = new WeakMap(), active = null;
  if (E.mount || !S) return;
  function near(value, low, high) { return Math.max(low, Math.min(high, value)); }

  function Chart(set, data) {
    var stops = [], index, stop, line, title, colors, byKey = false, last = null, width = 0, watch, abort = new AbortController(), live;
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
    function inside(h, i) { var x = px(h, i); return x >= h[1] - .5 && x <= h[1] + h[3] + .5; }

    function paint(n) {
      var color = data.series[n].paint;
      if (!color) return "";
      if (colors[n] == null) {
        // The paint may name a custom property of the chart, so it is resolved inside it.
        stop.style.color = "";
        stop.style.color = color;
        colors[n] = stop.style.color ? w.getComputedStyle(stop).color : "";
        stop.style.color = "";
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
    function announce() {
      stop.setAttribute("aria-valuenow", index + 1);
      stop.setAttribute("aria-valuetext", describe(content(index)));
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
      // The focus ring surrounds the drawing, not the rest of a wider card.
      stop.style.width = at.box.width + "px";
      if (!byKey) quiet(at.svg);
      last = i;
      var c = content(i);
      c.rows.forEach(function (r) { r.color = paint(r.n); });
      S.tip.show(c, x == null ? at.box.left + X * at.sx : x, y == null ? at.box.top + (h[2] + h[4] / 4) * at.sy : y, null, set);
    }
    // The drawing's own name would open as a second, native tooltip; aria-label keeps it meanwhile.
    function quiet(svg) {
      if (title && title.svg === svg) return;
      restore();
      for (var node = svg.firstElementChild; node; node = node.nextElementSibling) if (node.localName === "title" && svg.hasAttribute("aria-label")) {
        title = { svg: svg, node: node, next: node.nextSibling };
        node.remove();
        return;
      }
    }
    function restore() {
      if (title) title.svg.insertBefore(title.node, title.next && title.next.parentNode === title.svg ? title.next : title.svg.firstChild);
      title = null;
    }
    // Page-wide listeners exist only while values are shown, so a removed chart leaves nothing behind.
    function start() {
      active = api; colors = []; width = set.clientWidth;
      live = new AbortController();
      var on = { capture: true, passive: true, signal: live.signal };
      d.addEventListener("pointerdown", function (e) { if (!set.contains(e.target)) hide(); }, on);
      d.addEventListener("scroll", function () { if (byKey) show(last); else hide(); }, on);
      w.addEventListener("beforeprint", hide, { signal: live.signal });
      d.addEventListener("keydown", function (e) {
        if (e.key !== "Escape") return;
        // Dismisses the values only, not the dialog around a chart being read.
        if (byKey) { e.preventDefault(); e.stopPropagation(); }
        hide();
      }, { capture: true, signal: live.signal });
      watch = new ResizeObserver(function () {
        if (!set.isConnected || !set.clientWidth) hide();
        else if (set.clientWidth !== width) { width = set.clientWidth; if (byKey) show(last); else hide(); }
      });
      watch.observe(set);
    }
    function hide() {
      if (active !== api) return;
      active = null; last = null;
      live.abort(); watch.disconnect();
      restore();
      if (line) line.remove();
      S.tip.hide();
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
    function key(e) {
      var at = drawing(), forward = at && px(at.h, stops.length - 1) < px(at.h, 0) ? -1 : 1, step;
      if (!at || e.ctrlKey || e.metaKey || e.altKey) return;
      if (e.key === "ArrowRight" || e.key === "ArrowUp") step = forward;
      else if (e.key === "ArrowLeft" || e.key === "ArrowDown") step = -forward;
      else if (e.key === "Home") step = -stops.length;
      else if (e.key === "End") step = stops.length;
      else return;
      e.preventDefault();
      index = near(index + step, 0, stops.length - 1);
      byKey = true;
      announce(); show(index);
    }

    function attach() {
      var copy = set.querySelector(".cfx-h-stop");
      if (copy) copy.remove();
      set.classList.add("cfx-h");
      stop = S.set(S.make("div", "cfx-h-stop", set, 1), { role: "slider", tabindex: "0", "aria-label": data.name, "aria-valuemin": 1, "aria-valuemax": stops.length });
      announce();
      function on(target, type, handler) { target.addEventListener(type, handler, { passive: type.indexOf("pointer") === 0, signal: abort.signal }); }
      on(set, "pointermove", function (e) { if (e.pointerType !== "touch") point(e); });
      on(set, "pointerdown", function (e) { if (e.pointerType === "touch") point(e); });
      // A tap keeps its values until the next tap or scroll; the page scrolls as usual.
      on(set, "pointerleave", function (e) { if (e.pointerType !== "touch" && !byKey) hide(); });
      on(set, "pointercancel", hide);
      on(stop, "keydown", key);
      on(stop, "focus", function () {
        var shown = true;
        try { shown = stop.matches(":focus-visible"); } catch (x) { }
        if (shown) { byKey = true; show(index); }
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
      var data = set.isConnected && E.data ? E.data(set) : null, current = charts.get(set);
      if (!data || current && current.data === data) return false;
      if (current) { current.remove(); charts.delete(set); }
      if (!data.drawings || !data.drawings.length || !data.positions.length) return false;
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
  function all() { E.mount(d); }
  if (d.readyState !== "loading") all();
  d.addEventListener("DOMContentLoaded", all);
})(window, document);
