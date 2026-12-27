/*! ChartForgeX chart data reader: CfxEnhance.data(element) reads the inert JSON block of a chart width set. It adds nothing to the page. */
(function (w) {
  "use strict";
  var E = w.CfxEnhance = w.CfxEnhance || {}, SET = ".chartforgex-widths, .chartforgex-data, .chartforgex-data-block", BLOCK = "script[data-cfx-chart-data]", read = new WeakMap();
  if (E.data) return;

  // A list with [value, count] pairs for repetitions, or a packed text of differences: base 45 digits, low digit first, where the
  // upper half of the alphabet says that another digit follows and "!" is a gap.
  function expand(list) {
    var out = [], last = 0, value = 0, place = 1;
    if (typeof list === "string") {
      for (var at = 0; at < list.length; at++) {
        var code = list.charCodeAt(at), digit = code - 35 - (code > 60) - (code > 92);
        if (code === 33) { out.push(null); continue; }
        value += digit % 45 * place; place *= 45;
        if (digit >= 45) continue;
        out.push(last += value % 2 ? -(value + 1) / 2 : value / 2);
        value = 0; place = 1;
      }
      return out;
    }
    (list || []).forEach(function (v) {
      if (!Array.isArray(v)) out.push(v);
      else for (var i = 0; i < v[1]; i++) out.push(v[0]);
    });
    return out;
  }
  function power(n) { return +("1e" + n); }
  function pad(n, size) { n = String(n); while (n.length < size) n = "0" + n; return n; }

  // [prefix, suffix, decimals, power of ten, trim zeros, decimal mark, group mark]
  function number(v, r) {
    var n = r[3] > 0 ? v * power(r[3]) : r[3] < 0 ? v / power(-r[3]) : v, parts = Math.abs(n).toFixed(r[2]).split(".");
    var whole = parts[0], rest = parts[1] || "";
    if (r[4]) rest = rest.replace(/0+$/, "");
    if (r[6]) whole = whole.replace(/\B(?=(\d{3})+$)/g, function () { return r[6]; });
    return r[0] + (n < 0 ? "-" : "") + whole + (rest ? (r[5] || ".") + rest : "") + r[1];
  }

  // The zone's offset at the instant, and whether its wall-clock time occurs twice.
  function zoned(ms, offsets) {
    var offset = 0, twice = false;
    offsets.forEach(function (o, i) {
      if (!i || o[0] <= ms) offset = o[1];
      var span = i ? (offsets[i - 1][1] - o[1]) * 6e4 : 0;
      if (span > 0 && ms >= o[0] - span && ms < o[0] + span) twice = true;
    });
    return { offset: offset, twice: twice };
  }
  function instant(ms, x) {
    var z = zoned(ms, x.o || []), t = new Date(ms + z.offset * 6e4), s = t.getUTCSeconds(), a = Math.abs(z.offset);
    var field = { Y: pad(t.getUTCFullYear(), 4), M: pad(t.getUTCMonth() + 1, 2), N: t.getUTCMonth() + 1, D: pad(t.getUTCDate(), 2), E: t.getUTCDate(),
      H: pad(t.getUTCHours(), 2), I: t.getUTCHours(), m: pad(t.getUTCMinutes(), 2), s: pad(s, 2) };
    return x.p[s ? 1 : 0].replace(/[YMNDEHIms]/g, function (c) { return field[c]; }) + " " + x.zone
      + (z.twice ? (z.offset < 0 ? " -" : " +") + pad(Math.floor(a / 60), 2) + ":" + pad(a % 60, 2) : "");
  }

  function series(b) {
    var time = b.x.kind === "time", t = b.t || [], f = b.f || [];
    // Reference -1 is the first number rule or the time rule; zero and more are dictionary entries.
    function write(ref, v) { return ref >= 0 ? t[ref] : number(v, f[-1 - ref]); }
    var vectors = b.xs.map(function (vector) {
      var at = vector.s, positions = vector.a || ("s" in vector ? [at] : []), refs = vector.t && expand(vector.t);
      if (!vector.a) expand(vector.d).forEach(function (step) { at += step * vector.u; positions.push(time ? at = Math.round(at * 10) / 10 : at); });
      // Whole numbers of a power of ten, as decimal coordinates are packed.
      if (vector.e) positions = positions.map(function (value) { return value / power(vector.e); });
      return { at: positions, text: function (i) { var ref = refs ? refs[i] : -1; return ref >= 0 ? t[ref] : time ? instant(positions[i], b.x) : write(ref, positions[i]); } };
    });
    var columns = b.s.map(function (s) {
      var y = expand(s.y), refs = s.t && expand(s.t), scale = s.e ? power(s.e) : 1, seen = 0, breaks = {}, vector = vectors[s.x || 0];
      expand(s.b).forEach(function (i) { breaks[i] = true; });
      return {
        vector: vector, at: vector.at, y: y, breaks: breaks,
        refs: y.map(function (v) { return v === null ? 0 : refs ? refs[seen++] : -1; }),
        cell: function (i) {
          if (this.y[i] === null) return null;
          var v = this.y[i] / scale;
          return { value: v, text: write(this.refs[i], v) };
        },
        // A position directly before sample i falls into a gap when the line is broken there.
        broken: function (i) { return !!breaks[i]; }
      };
    });
    // Every position once, or as often as one series repeats it, with the sample of each series there. Listed when first read:
    // a drawing of many points reads the series instead.
    var merged;
    function all() {
      if (merged) return merged;
      var rows = [], next = columns.map(function () { return 0; });
      for (;;) {
        var x = Infinity;
        columns.forEach(function (c, i) { if (next[i] < c.at.length) x = Math.min(x, c.at[next[i]]); });
        if (x === Infinity) break;
        rows.push({ x: x, at: columns.map(function (c, i) { return c.at[next[i]] === x && next[i] < c.at.length ? next[i]++ : -1 - next[i]; }) });
      }
      return merged = rows;
    }
    function row(r) {
      var text = "";
      var cells = r.at.map(function (i, n) {
        var c = columns[n];
        if (i < 0) return c.broken(-1 - i) ? null : undefined;
        text = text || c.vector.text(i);
        return c.cell(i);
      });
      return { x: r.x, instant: time ? r.x : null, text: text, cells: cells };
    }
    return {
      series: b.s.map(function (s, i) {
        return { key: s.key, name: s.name, kind: s.kind || "Line", axis: s.axis == null ? "" : t[s.axis], points: s.count == null ? columns[i].y.filter(function (v) { return v !== null; }).length : s.count,
          sourcePoints: s.source || null, paint: s.c || null };
      }),
      get positions() { return all(); }, row: row,
      // One series as lists: the position and value of each sample, and its texts by index.
      samples: function (i) {
        var c = columns[i], s = b.s[i], labels = s.l && expand(s.l), tips = s.tt && expand(s.tt);
        return { x: c.at, values: c.y.map(function (v, n) { return v === null ? null : c.cell(n).value; }), ids: s.id || null,
          text: function (n) { return c.cell(n).text; }, tooltip: tips && function (n) { return tips[n] >= 0 ? t[tips[n]] : null; },
          label: function (n) { return (labels && labels[n] >= 0 ? t[labels[n]] + " \u00b7 " : "") + c.vector.text(n); } };
      },
      rows: function (limit) {
        var rows = all(), list = limit == null ? rows : time ? rows.slice(Math.max(0, rows.length - limit)) : rows.slice(0, limit);
        list = list.map(row);
        return time ? list.reverse() : list;
      }
    };
  }

  function periods(b) {
    var t = b.t || [], list = [];
    var states = b.states.map(function (s) { return { key: s[0], text: s[1], quiet: !!s[2] }; });
    b.lanes.forEach(function (lane, order) {
      var gaps = expand(lane.g), elapsed = expand(lane.elapsed), openIndex = 0, end = lane.s, refs = {};
      ["st", "et", "dt", "l", "i", "h"].forEach(function (name) { refs[name] = lane[name] && expand(lane[name]); });
      function text(name, i, ms) { var ref = refs[name] ? refs[name][i] : -1; return ref >= 0 ? t[ref] : ms == null ? null : instant(ms, b.x); }
      var states_ = expand(lane.k);
      expand(lane.d).forEach(function (length, i) {
        var start = Math.round((i ? end + gaps[i - 1] * lane.u : end) * 10) / 10, open = length === null;
        end = Math.round((start + (open ? 0 : length * lane.u)) * 10) / 10;
        var duration = open ? elapsed[openIndex++] : length * lane.u * 10;
        list.push({ n: i, order: order, start: start, read: function () {
          return {
            laneKey: lane.key, lane: lane.name, groupKey: lane.group == null ? null : t[lane.group], group: lane.path == null ? null : t[lane.path],
            stateKey: states[states_[i]].key, stateText: states[states_[i]].text, quiet: states[states_[i]].quiet,
            start: start, startText: text("st", i, start), end: open ? null : this.end, endText: text("et", i, this.end), open: open,
            duration: duration == null ? null : Math.round(duration) / 10, durationText: text("dt", i) || "", label: text("l", i), detail: text("i", i), href: text("h", i)
          };
        }, end: end });
      });
    });
    list.sort(function (a, c) { return c.start - a.start || a.order - c.order || a.n - c.n; });
    return {
      states: states, lanes: b.lanes.map(function (lane) { return { key: lane.key, name: lane.name }; }),
      periods: function (limit, filter) {
        var out = [];
        for (var i = 0; i < list.length && (limit == null || out.length < limit); i++) {
          var p = list[i].read();
          if (!filter || filter(p)) out.push(p);
        }
        return out;
      }
    };
  }

  // A heatmap's rows as a table: a column per period, each cell its state's label and any text of its own.
  function heatmap(b) {
    var d = b.d, t = b.t || [], cols = expand(d.cols);
    return {
      kind: "heatmap", categoryTitle: d.rt || "", unsupported: [],
      series: cols.map(function (r, i) { return { key: String(i), name: t[r], kind: "Heatmap" }; }),
      rows: function (limit) {
        return d.rows.slice(0, limit == null ? d.rows.length : limit).map(function (row, x) {
          var k = expand(row.k), own = row.x ? expand(row.x) : [];
          return { x: x, text: row.n, cells: cols.map(function (_, i) {
            var s = d.states[k[i]];
            return k[i] == null ? null : { value: k[i], text: (s[1] || s[0]) + (own[i] >= 0 ? " (" + t[own[i]] + ")" : "") };
          }) };
        });
      }
    };
  }

  function parse(text) {
    var b;
    try { b = JSON.parse(text); } catch (x) { return null; }
    if (!b || b.v !== 1 && b.v !== 2) {
      if (w.console) console.warn("ChartForgeX chart data version " + (b && b.v) + " is not supported.");
      return null;
    }
    var none = function () { return []; }, data = {
      version: b.v, kind: b.k, name: b.n, total: b.total, gapText: b.gap || "", omitted: b.omitted || 0, time: b.x.kind === "time", zone: b.x.zone || null, offsets: b.x.o || [], pattern: b.x.p ? b.x.p[0] : "", categoryTitle: b.x.title || "",
      series: [], states: [], rows: none, periods: none, drawings: b.h || null, draw: b.d || null, texts: b.t || [], list: expand, number: number,
      unsupported: (b.u || []).map(function (u) { return { key: u[0], name: u[1], kind: u[2] }; })
    }, own = b.k === "series" ? series(b) : b.k === "periods" ? periods(b) : b.d && b.d.type === "heatmap" ? heatmap(b) : {};
    return Object.defineProperties(data, Object.getOwnPropertyDescriptors(own));
  }

  // The data of the width set, data chart or data block that is, holds or is held by the element; null without a block this reader knows.
  E.data = function (element) {
    var set = element && (element.closest && element.closest(SET) || element.querySelector && element.querySelector(SET));
    var script = set && set.querySelector(":scope > " + BLOCK);
    if (!script) return null;
    var text = script.textContent, entry = read.get(script);
    if (!entry || entry.text !== text) {
      var data = null;
      try { data = parse(text); } catch (x) { /* An incomplete block has no readable data. */ }
      read.set(script, entry = { text: text, data: data });
    }
    return entry.data;
  };
  var ready = Symbol.for("ChartForgeX.chartDataReady");
  if (E[ready]) {
    var mount = E[ready];
    delete E[ready];
    mount();
  }
})(window);
