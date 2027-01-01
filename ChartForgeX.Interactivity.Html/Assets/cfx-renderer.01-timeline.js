  // The zone and the order of day and month that times on an axis are written in.
  const utc = Object.freeze({ offsets: Object.freeze([]), date: "MM-DD" });
  function captureClock(clock) {
    if (clock === undefined || clock === null) return null;
    const offsets = clock.offsets ?? [], date = clock.date ?? "MM-DD";
    if (!Array.isArray(offsets) || offsets.length > 2000 || offsets.some(entry => !Array.isArray(entry) || entry.length !== 2 || !entry.every(Number.isFinite) || Math.abs(entry[1]) > 1440)
        || !/^(?:MM[-./ ]DD|DD[-./ ]MM)$/.test(date))
      throw new TypeError("ChartForgeX: a clock takes zone offsets of up to a day as [instant, minutes] pairs and a date order such as MM-DD.");
    return Object.freeze({ offsets: Object.freeze(offsets.map(entry => Object.freeze(entry.slice()))), date });
  }
  function zoneOffset(at, clock) {
    let minutes = 0;
    clock.offsets.forEach((entry, index) => { if (!index || entry[0] <= at) minutes = entry[1]; });
    return minutes * 60000;
  }
  const second = 1000, minute = 60000, hour = 3600000, day = 86400000;
  const tickSteps = [second, 5 * second, 15 * second, 30 * second, minute, 2 * minute, 5 * minute, 10 * minute, 15 * minute, 30 * minute,
    hour, 2 * hour, 3 * hour, 6 * hour, 12 * hour, day, 2 * day, 7 * day, 14 * day], monthSteps = [1, 2, 3, 6, 12, 24, 60, 120, 600];
  // Whole local times across a period, as many as have room. The first carries its date when no other does.
  function timeTicks(span, width, clock) {
    const room = Math.max(1, Math.floor(width / 60)), length = span[1] - span[0], ticks = [];
    if (!(length > 0)) return ticks;
    const pad = value => String(value).padStart(2, "0"), start = span[0] + zoneOffset(span[0], clock);
    const step = tickSteps.find(value => length / value <= room);
    const date = time => clock.date.replace("MM", pad(time.getUTCMonth() + 1)).replace("DD", pad(time.getUTCDate()));
    const add = (at, caption) => { if (at >= span[0] && at <= span[1] && (!ticks.length || at > ticks[ticks.length - 1].at)) ticks.push({ at, text: caption }); };
    // The instant a day or month starts, or its first instant when the clocks skip midnight.
    const toInstant = local => { const at = local - zoneOffset(local, clock); return local - zoneOffset(at, clock); };
    if (!step) {
      const months = monthSteps.find(value => length / (value * 30 * day) <= room) || 1200, first = new Date(start);
      let month = Math.floor((first.getUTCFullYear() * 12 + first.getUTCMonth()) / months) * months;
      for (let count = 0; count < room + 3; count++, month += months)
        add(toInstant(new Date(0).setUTCFullYear(Math.floor(month / 12), month % 12, 1)), Math.floor(month / 12) + (months < 12 ? "-" + pad(month % 12 + 1) : ""));
      return ticks;
    }
    if (step >= day) {
      for (let local = Math.ceil(start / step) * step, count = 0; count < room + 3; count++, local += step) add(toInstant(local), date(new Date(local)));
      return ticks;
    }
    // Between two clock changes local time runs evenly, so skipped times never appear and a repeated hour is labelled twice.
    const changes = clock.offsets.slice(1).map(entry => entry[0]).filter(at => at > span[0] && at <= span[1]).sort((a, b) => a - b);
    let dated = false, from = span[0];
    for (const to of changes.concat(Infinity)) {
      const offset = zoneOffset(from, clock), until = Math.min(to - 1, span[1]);
      for (let local = Math.ceil((from + offset) / step) * step; local - offset <= until; local += step) {
        const time = new Date(local), midnight = local % day === 0;
        add(local - offset, midnight ? date(time) : pad(time.getUTCHours()) + ":" + pad(time.getUTCMinutes()) + (step < minute ? ":" + pad(time.getUTCSeconds()) : ""));
        dated = dated || midnight;
      }
      from = to;
    }
    if (!dated && ticks.length) ticks[0].text = date(new Date(ticks[0].at + zoneOffset(ticks[0].at, clock))) + " " + ticks[0].text;
    return ticks;
  }
  // Limits and bands across the value axis, such as a threshold.
  function captureReferences(references, type) {
    if (references === undefined || references === null) return null;
    if (!Array.isArray(references) || references.length > 16 || !paths.has(type) && !["column", "stacked", "scatter"].includes(type))
      throw new TypeError("ChartForgeX: line, area, stacked area, scatter, column and stacked charts take up to 16 references.");
    return Object.freeze(references.map(item => {
      const from = item?.value, to = item?.to ?? from, opacity = item?.opacity ?? .14;
      if (!Number.isFinite(from) || !Number.isFinite(to) || typeof opacity !== "number" || !(opacity >= 0 && opacity <= 1)
          || item.label != null && (typeof item.label !== "string" || item.label.length > 2000))
        throw new TypeError("ChartForgeX: a reference takes a value, an optional end, a label and an opacity.");
      return Object.freeze({ value: from, to, from, label: item.label || "", showLabel: item.showLabel !== false, paint: paintValue(item.paint, "a reference paint"), opacity });
    }));
  }
  function drawReferences(document, parent, references, plot, coordinate) {
    for (const item of references) {
      const a = coordinate(item.from), b = coordinate(item.to), stroke = item.paint || "currentColor";
      const node = element(document, "g", { "data-cfx-reference": "", role: "img", "aria-label": item.label || String(item.from) }, parent);
      if (item.from !== item.to) element(document, "rect", { x: plot.x, y: Math.min(a, b), width: plot.width, height: Math.abs(b - a), fill: stroke, "fill-opacity": item.opacity }, node);
      else element(document, "line", { x1: plot.x, x2: plot.x + plot.width, y1: a, y2: a, stroke, "stroke-width": 1.5, "stroke-dasharray": "5 4" }, node);
      if (!item.label) continue;
      element(document, "title", {}, node, item.label);
      if (!item.showLabel) continue;
      // Above the line, also over the top of the plot, unless the drawing ends there.
      const top = Math.min(a, b), y = item.from !== item.to ? top + 14 : top < 28 ? top + 14 : top - 6;
      element(document, "text", { x: plot.x + plot.width - 4, y, fill: "currentColor", "font-size": 11, "font-weight": 600, "text-anchor": "end" }, node, clipped(item.label, plot.width));
    }
  }

  // Lanes of periods in time: each period has its own start, end and state, and lanes can sit under nested group headers.
  function captureTimeline(input) {
    if (!Array.isArray(input.lanes) || !input.lanes.length || input.lanes.length > 1000)
      throw new RangeError("ChartForgeX: timelines take 1 to 1000 lanes.");
    const states = captureStates(input.states), indexes = new Map(states.map((state, index) => [state.id, index])), ids = new Set();
    const optional = (value, field) => {
      if (value !== undefined && value !== null && (typeof value !== "string" || value.length > 2000))
        throw new TypeError("ChartForgeX: " + field + " is a string of at most 2000 characters.");
      return value || null;
    };
    const level = value => {
      if (value !== undefined && (!Number.isInteger(value) || value < 0 || value > 32)) throw new TypeError("ChartForgeX: a lane level is a whole number up to 32.");
      return value || 0;
    };
    let total = 0, low = Infinity, high = -Infinity;
    const lanes = input.lanes.map(lane => {
      const id = text(lane?.id, "lane id"), name = text(lane.name, "lane name"), periods = lane.periods ?? [];
      if (ids.has(id)) throw new TypeError("ChartForgeX: lane ids must be unique.");
      ids.add(id);
      if (!Array.isArray(periods) || (total += periods.length) > 20000) throw new RangeError("ChartForgeX: timelines take at most 20000 periods.");
      if (lane.headers !== undefined && !Array.isArray(lane.headers)) throw new TypeError("ChartForgeX: lane headers are a list.");
      return Object.freeze({ id, name, level: level(lane.level), summary: optional(lane.summary, "a lane summary"),
        headers: Object.freeze((lane.headers || []).map(header => Object.freeze({ label: optional(header?.label, "a header label") || "", level: level(header?.level) }))),
        periods: Object.freeze(periods.map(period => {
          const from = rangeInstant(period?.from), to = rangeInstant(period.to), state = indexes.get(period.state);
          if (to < from) throw new RangeError("ChartForgeX: a period ends at or after its start.");
          if (state === undefined) throw new TypeError("ChartForgeX: a period names one of the chart's states.");
          low = Math.min(low, from); high = Math.max(high, to);
          return Object.freeze({ from, to, state, text: optional(period.text, "a period text"), href: link(optional(period.href, "a period link")) });
        })) });
    });
    const from = input.from === undefined ? low : rangeInstant(input.from), to = input.to === undefined ? high : rangeInstant(input.to);
    if (!(to > from) || !Number.isFinite(to - from)) throw new RangeError("ChartForgeX: a timeline needs a period to show.");
    return Object.freeze(frame(input, { type: "timeline", label: text(input.label, "chart label"), temporal: true, categories: Object.freeze([]), series: Object.freeze([]),
      period: Object.freeze([from, to]), lanes: Object.freeze(lanes), states, legend: Math.min(states.length, Math.max(0, input.legend ?? states.length)),
      summaryHeader: optional(input.summaryHeader, "the summary header"), axisTitle: optional(input.axisTitle, "the axis title"),
      laneLabels: input.laneLabels !== false, timeAxis: input.timeAxis !== false, clock: captureClock(input.clock) || utc }));
  }
  function timeline(document, data, width, view, resetLabel) {
    const height = data.height || Math.min(2400, data.lanes.length * 28 + 120), span = view || data.period;
    const svg = element(document, "svg", { xmlns: namespace, viewBox: "0 0 " + width + " " + height, width: "100%", height, role: "group",
      "aria-label": data.label, "data-cfx-renderer": "timeline", display: "block", "font-family": "inherit", color: data.paint?.text || "var(--cfx-color-text,#334155)" });
    element(document, "title", {}, svg, data.label);
    if (data.description) element(document, "desc", {}, svg, data.description);
    const axis = data.paint?.muted ? { fill: data.paint.muted } : {}, grid = forcedColors(document)?.matches ? "GrayText" : data.paint?.grid || "var(--cfx-color-border,#e2e8f0)";
    const label = (x, y, value, anchor, extra = {}) => element(document, "text", { x, y, fill: "currentColor", "font-size": 12, "text-anchor": anchor, ...extra }, svg, value);
    const legend = data.states.slice(0, data.legend), longest = values => values.reduce((most, value) => Math.max(most, value), 0);
    const left = data.laneLabels ? Math.min(width * .34, 260, longest(data.lanes.map(lane => lane.name.length * 7 + lane.level * 10)) + 14) : 0;
    const summaries = longest(data.lanes.map(lane => (lane.summary || "").length).concat((data.summaryHeader || "").length));
    const summary = summaries ? Math.min(width * .2, summaries * 7 + 12) : 0;
    const top = (data.showTitle || view && resetLabel ? 38 : 6) + (data.summaryHeader ? 16 : 0), bottom = (data.timeAxis ? 26 + (data.axisTitle ? 16 : 0) : 4) + (legend.length ? 24 : 0);
    const plot = { x: left, y: top, width: Math.max(1, width - left - Math.max(16, summary)), height: Math.max(1, height - top - bottom) };
    const reset = view && resetLabel ? resetControl(document, svg, { x: 0, width }, resetLabel, grid) + 12 : 0;
    if (data.showTitle) label(0, 23, clipped(data.label, (width - reset) * .8), "start", { "font-size": 16, "font-weight": 600 });
    if (data.summaryHeader) label(width, plot.y - 5, clipped(data.summaryHeader, summary), "end", { ...axis, "font-size": 11 });
    const x = at => plot.x + (at - span[0]) / (span[1] - span[0]) * plot.width;
    // Rows share the height as the native lanes do (ChartStateTimelineModel): a header takes less than a lane, a separator less again.
    const units = data.lanes.reduce((sum, lane) => sum + 1 + lane.headers.reduce((size, header) => size + (header.label ? .8 : .4), 0), 0);
    const slot = plot.height / units, bar = Math.min(slot * .9, Math.max(4, Math.min(26, slot * .72))), stride = Math.max(1, Math.ceil(13 / slot));
    // Grid lines run through the lanes and leave the headers between them readable.
    const runs = [];
    let edge = plot.y;
    for (const lane of data.lanes) {
      const heading = lane.headers.some(header => header.label);
      edge += lane.headers.reduce((size, header) => size + (header.label ? .8 : .4), 0) * slot;
      if (heading || !runs.length) runs.push([edge, edge + slot]); else runs[runs.length - 1][1] = edge + slot;
      edge += slot;
    }
    if (data.timeAxis) for (const tick of timeTicks(span, plot.width, data.clock)) {
      element(document, "path", { d: runs.map(run => "M" + x(tick.at) + " " + run[0] + "V" + run[1]).join(""), stroke: grid }, svg);
      const node = label(x(tick.at), plot.y + plot.height + 17, tick.text, "middle", axis), half = tick.text.length * 3.4;
      if (x(tick.at) + half > width) { node.setAttribute("x", width); node.setAttribute("text-anchor", "end"); }
    }
    if (data.timeAxis && data.axisTitle) label(plot.x + plot.width / 2, plot.y + plot.height + 34, clipped(data.axisTitle, plot.width), "middle", { ...axis, "font-size": 11 });
    const paint = statePainter(document, svg, data.states), marks = [];
    let y = plot.y;
    data.lanes.forEach((lane, row) => {
      for (const header of lane.headers) {
        const size = header.label ? .8 : .4;
        if (data.laneLabels && header.label && slot * size >= 9) {
          const node = label(header.level * 10, y + slot * size * .5 + 4, clipped(header.label, width - header.level * 10), "start", { "font-weight": 600, "font-size": Math.min(12, slot * size * .8) });
          element(document, "title", {}, node, header.label);
        }
        y += slot * size;
      }
      const middle = y + slot / 2, size = Math.min(12, Math.max(8, slot * stride * .8));
      if (data.laneLabels && row % stride === 0) {
        const node = label(plot.x - 8, middle + 4, clipped(lane.name, plot.x - 10 - lane.level * 10), "end", { "font-size": size });
        element(document, "title", {}, node, lane.name);
      }
      if (lane.summary && row % stride === 0) label(width, middle + 4, clipped(lane.summary, summary), "end", { ...axis, "font-size": size });
      const starts = new Map();
      for (const period of lane.periods) {
        // Periods of a lane that start together still need an identity each.
        const repeat = starts.get(period.from) || 0, id = String(period.from) + (repeat ? ":" + repeat : "");
        starts.set(period.from, repeat + 1);
        if (period.to < span[0] || period.from > span[1] || period.to === span[0] && period.from < span[0]) continue;
        const start = Math.max(plot.x, x(period.from)), end = Math.min(plot.x + plot.width, x(period.to)), state = data.states[period.state];
        const caption = period.text || lane.name + " · " + state.label + " · " + new Date(period.from).toISOString() + " – " + new Date(period.to).toISOString();
        const node = period.href ? element(document, "a", { href: period.href, "aria-label": caption, tabindex: marks.length ? "-1" : "0" }, svg) : element(document, "g", {}, svg);
        node.setAttribute("data-cfx-series", lane.id);
        node.setAttribute("data-cfx-category", id);
        node.setAttribute("data-cfx-state", state.id);
        paint(node, state, start, middle - bar / 2, Math.max(1, end - start), bar, 1.5);
        element(document, "title", {}, node, caption);
        if (period.href) marks.push({ node, row, column: start, detail: Object.freeze({ seriesId: lane.id, categoryId: id, value: state.id }) });
      }
      y += slot;
    });
    if (legend.length) stateLegend(document, svg, legend, paint, width, height - 18);
    return { svg, marks, plot, span };
  }
