  // Texts of points of which some were given with the chart and written on demand, and others came later: `list` holds a text,
  // null, or the number `base` writes a text for.
  class PointTexts {
    constructor(base, list) { this.base = base; this.list = list; Object.freeze(this); }
  }
  const written = texts => typeof texts === "function" || texts instanceof PointTexts;
  // The points of a series, as a chart is created with them or as they are appended.
  function capturePoints(item) {
    const count = item?.values?.length;
    validateValues(item?.values, count);
    validateValues(item.x, count);
    if (item.x.includes(null)) throw new TypeError("ChartForgeX: every scatter point needs a finite x.");
    const strings = (values, field) => {
      if (values === undefined || values === null) return null;
      if (written(values)) return values;
      if (!Array.isArray(values) || values.length !== count) throw new TypeError("ChartForgeX: scatter " + field + " need one string per point.");
      return Array.from(values, value => text(value, "a point's " + field));
    };
    const ids = strings(item.ids, "ids");
    if (written(ids)) throw new TypeError("ChartForgeX: point ids need one string per point.");
    if (ids && new Set(ids).size !== count) throw new TypeError("ChartForgeX: point ids must be unique in their series.");
    const [texts, tooltips] = [item.texts, item.tooltips].map(list => written(list) ? list : captureTexts(list, count));
    return { x: item.x.slice(), values: item.values.slice(), ids, labels: strings(item.labels, "labels"), texts, tooltips };
  }
  // Counts the points of all series before any of them is copied.
  function countPoints(series) {
    const sizes = series.map(item => Array.isArray(item?.values) ? item.values.length : 0);
    checkSize("scatter", Math.max(0, ...sizes), sizes.length, sizes.reduce((sum, size) => sum + size, 0));
  }
  // All points together: how many there are, how far they spread, and instants for a chart over time.
  function checkPoints(series, clock, added = series) {
    countPoints(series);
    const [low, high] = spread(series.map(item => item.x));
    if (!Number.isFinite(high - low)) throw new RangeError("ChartForgeX: the numeric domain exceeds the supported finite range.");
    if (clock) for (const item of added) if (item) for (const x of item.x) categoryInstant(x);
  }
  // Points with a numeric x and y of their own. A point is named by its id, or by its place in the series.
  function captureScatter(input) {
    if (!Array.isArray(input.series)) throw new TypeError("ChartForgeX: a scatter needs series of x and values.");
    countPoints(input.series);
    const seriesIds = new Set();
    const series = Array.from(input.series, item => {
      const id = text(item?.id, "series id"), name = text(item?.name, "series name");
      if (seriesIds.has(id)) throw new TypeError("ChartForgeX: series ids must be unique.");
      seriesIds.add(id);
      if (item.radius != null && !(item.radius > 0 && item.radius <= 100)) throw new RangeError("ChartForgeX: a point radius is a number up to 100.");
      // The numbers that name points without ids once a live window has moved.
      const keys = item.keys instanceof Float64Array ? { keys: item.keys, next: item.next } : null;
      return Object.freeze({ id, name, ...capturePoints(item), radius: item.radius ?? null, ...keys });
    });
    const captured = captureValueAxis(input, { type: "scatter", label: text(input.label, "chart label"), temporal: false, step: null,
      categories: Object.freeze([]), series: Object.freeze(series), clock: captureClock(input.clock) });
    [captured.xTicks, captured.xLabels] = captureTicks(input.xTicks, input.xLabels, "x");
    for (const name of ["xDomain", "valueDomain"]) {
      const ends = input[name] ?? null;
      if (ends && !(Array.isArray(ends) && ends.length === 2 && Number.isFinite(ends[1] - ends[0]) && ends[1] > ends[0]))
        throw new TypeError("ChartForgeX: an axis domain is two increasing finite numbers.");
      captured[name] = ends && Object.freeze(ends.slice());
    }
    // The ends that were chosen rather than fitted to the points, or null: those of a given domain, unless a .NET chart tells which.
    captured.pinned = input.pinned || Object.freeze(["xDomain", "valueDomain"].map(name => captured[name] || Object.freeze([null, null])));
    for (const name of ["xTitle", "valueTitle"]) captured[name] = input[name] ? text(input[name], "an axis title") : null;
    for (const name of ["formatX", "formatValue"]) {
      if (input[name] != null && typeof input[name] !== "function") throw new TypeError("ChartForgeX: axis formats are functions of a tick and its step.");
      captured[name] = input[name] ?? null;
    }
    // With a clock, x holds instants in milliseconds.
    checkPoints(series, captured.clock);
    return Object.freeze(frame(input, captured));
  }
  // A text of one point: listed, or written when it is asked for.
  function listed(texts, at) {
    if (typeof texts === "function") return texts(at);
    if (!(texts instanceof PointTexts)) return texts?.[at];
    const entry = texts.list[at];
    return typeof entry === "number" ? texts.base(entry) : entry;
  }
  const pointRadius = (data, series) => data.series[series].radius ?? surface.markerRadius;
  const pointId = (series, at) => series.ids ? series.ids[at] : String(series.keys ? series.keys[at] : at);
  // Replacing points whose window has moved goes on counting, so a name never passes to another point.
  // `counters` holds the next number of each series, also of those a batch has removed.
  function renamed(next, counters) {
    if (next.type !== "scatter") return next;
    const series = next.series.map(item => {
      const before = counters.get(item.id);
      if (before === undefined || item.keys) return item;
      return Object.freeze({ ...item, keys: Float64Array.from(item.values, (_, at) => before + at), next: before + item.values.length });
    });
    return Object.freeze({ ...next, series: Object.freeze(series) });
  }
  function pointIndex(series, id) {
    if (series.ids) return series.ids.indexOf(id);
    const at = Number(id);
    if (series.keys) {
      const found = search(0, series.keys.length, index => series.keys[index], at);
      return found < series.keys.length && String(series.keys[found]) === id ? found : -1;
    }
    return Number.isInteger(at) && String(at) === id && at < series.values.length ? at : -1;
  }
  // The lowest and highest value of the lists, the wrong way round when there is none.
  function extent(lists) {
    let low = Infinity, high = -Infinity;
    for (const list of lists) for (let at = 0; at < list.length; at++) {
      const value = list[at];
      if (value === null) continue;
      if (value < low) low = value;
      if (value > high) high = value;
    }
    return [low, high];
  }
  // The same for axes that fit their points, with room on both sides of a single value.
  function spread(lists) {
    const [low, high] = extent(lists);
    if (low > high) return [0, 1];
    return low === high ? [low - (Math.abs(low) / 2 || 1), high + (Math.abs(high) / 2 || 1)] : [low, high];
  }
  // The points of a series that have a value, by x, so a point is found and read from left to right without a scan. Sorting
  // the positions as numbers that end in the index avoids a comparison callback for every pair.
  const pointOrders = new WeakMap();
  function pointOrder(series) {
    let order = pointOrders.get(series);
    if (order) return order;
    const [low, high] = spread([series.x]), scale = Math.min(Number.MAX_VALUE, Math.pow(2, 34) / (high - low)), keys = [];
    series.x.forEach((x, at) => { if (series.values[at] !== null) keys.push(Math.floor((x - low) * scale) * 262144 + at); });
    const points = Uint32Array.from(Float64Array.from(keys).sort(), key => key % 262144), ranks = new Uint32Array(series.x.length);
    // Points closer than a step of those keys are in the order they were given, so the few lists that have some are compared.
    if (points.some((at, rank) => rank > 0 && series.x[at] < series.x[points[rank - 1]])) points.sort((a, b) => series.x[a] - series.x[b] || a - b);
    points.forEach((at, rank) => { ranks[at] = rank; });
    pointOrders.set(series, order = { points, ranks });
    return order;
  }
  // An axis with one chosen end. The other fits the points, or leaves some room when they all lie beyond the chosen one.
  function pinnedAxis(low, high, [start, end]) {
    low = start ?? low; high = end ?? high;
    if (high <= low) { if (start === null) low = high - (Math.abs(high) / 2 || 1); else high = low + (Math.abs(low) / 2 || 1); }
    if (!Number.isFinite(high - low)) throw new RangeError("ChartForgeX: the numeric domain exceeds the supported finite range.");
    const clean = cleanTicks(low, high) || [low, high];
    low = start ?? clean[0]; high = end ?? clean[clean.length - 1];
    return [low, high, innerTicks(low, high)];
  }
  // The horizontal axis over the points: its ends and ticks.
  function pointAxis(data, view) {
    if (view || data.xDomain) {
      const [low, high] = view || data.xDomain;
      return [low, high, !view && data.xTicks || innerTicks(low, high)];
    }
    const lists = data.series.map(series => series.x), [low, high] = spread(data.xTicks ? lists.concat([data.xTicks]) : lists);
    if (data.pinned[0].some(end => end !== null)) return pinnedAxis(low, high, data.pinned[0]);
    // Ticks over time fall on whole minutes or days wherever the axis ends, so it stays close to the points.
    if (data.clock && !data.xTicks) {
      // One instant alone gets half a minute on each side, or the whole minute on one side of it where dates end.
      const [first, last] = extent(lists), room = (last - first) / 50 || 30000, limit = 8.64e15,
        from = Math.max(-limit, first === last ? Math.min(first - room, limit - 2 * room) : first - room),
        ends = first > last ? [low, high] : [from, Math.min(limit, first === last ? from + 2 * room : last + room)];
      return [...ends, ends];
    }
    const ticks = data.xTicks ? null : cleanTicks(low, high) || [low, high];
    return ticks ? [ticks[0], ticks[ticks.length - 1], ticks] : [low, high, data.xTicks];
  }
  // Both axes in full, as the area a zoom starts from and stays in.
  const pointArea = data => pointAxis(data).slice(0, 2).concat(domain(data).slice(0, 2));
  // Two to six clean steps between two ends that stay where they are.
  function innerTicks(low, high) {
    const step = cleanStep((high - low) / 5), first = Math.ceil(low / step - 1e-9), last = Math.floor(high / step + 1e-9), ticks = [];
    for (let at = first; at <= last && ticks.length < 7; at++) ticks.push(Math.max(low, Math.min(high, Number((at * step).toPrecision(15)))));
    return ticks.length > 1 && ticks.every((value, index) => !index || value > ticks[index - 1]) ? ticks : [low, high];
  }
  const tickStep = ticks => Math.min(...ticks.slice(1).map((value, index) => value - ticks[index]));
  // The decimals that write every multiple of a step.
  function stepDigits(step) {
    let digits = 0;
    for (let scaled = step; digits < 15 && (Math.round(scaled) < 1 || Math.abs(scaled - Math.round(scaled)) > scaled * 1e-5); scaled = step * Math.pow(10, digits)) digits++;
    return digits;
  }
  // Ticks take their given labels or format, or as many decimals as tell their steps apart.
  function tickCaptions(ticks, labels, format, numbers) {
    if (labels) return labels;
    const step = tickStep(ticks);
    if (format) return ticks.map(value => String(format(value, step)));
    // Steps too small for decimals are written with an exponent.
    const largest = Math.max(...ticks.map(Math.abs)), number = numbers(step < 1e-12 ? { notation: "scientific", maximumSignificantDigits: Math.min(17, 3 + Math.max(0, Math.ceil(Math.log10(largest / step)))) }
      : { maximumFractionDigits: stepDigits(step) });
    return ticks.map(value => number.format(value));
  }
  const captionWidth = captions => Math.max(...captions.map(caption => caption.length)) * 6.6;
  // The significant digits that tell a millionth of an axis apart, and at least six.
  const pointDigits = ([low, high]) => Math.max(6, Math.min(15, 6 + Math.floor(Math.log10(Math.max(Math.abs(low), Math.abs(high)) / (high - low))) || 6));
  // The captions under a scatter with their places. Where they would touch, every second or later one is drawn.
  function pointTicks(data, view, plot, width, across, reach, steps, numbers) {
    const timed = data.clock && (view || !data.xTicks) && timeTicks([across, reach], plot.width, data.clock), ticks = timed ? timed.map(tick => tick.at) : steps;
    if (!ticks.length) return [];
    const captions = timed ? timed.map(tick => tick.text) : tickCaptions(ticks, view ? null : data.xLabels, data.formatX, numbers);
    const room = index => captions[index].length * 3.3;
    const places = ticks.map((tick, index) => {
      const x = plot.x + (tick - across) / (reach - across) * plot.width;
      return room(index) > 24 ? Math.min(x, width - room(index) - 2) : x;
    });
    let stride = 1;
    while (stride < ticks.length && places.some((x, index) => index >= stride && index % stride === 0 && x - room(index) < places[index - stride] + room(index - stride) + 8)) stride++;
    return places.map((x, index) => [x, captions[index]]).filter((_, index) => index % stride === 0);
  }
  // How many points show, and whether they are packed: too close for surface rings, as in native scatters. Points that share
  // ring-sized cells would each erase the ones drawn before.
  function crowded(data, plot, x, y, seen) {
    const cells = new Map();
    let shared = 0, points = 0, radius = 0;
    data.series.forEach((series, index) => {
      const before = points;
      for (let at = 0; at < series.values.length; at++) if (seen(index, at)) points++;
      if (points > before) radius = Math.max(radius, pointRadius(data, index));
    });
    if (points < surface.crowdedMinimum) return [points, false];
    const cell = 2 * (radius + surface.markerRing);
    data.series.forEach((series, index) => {
      for (let at = 0; at < series.values.length && shared < surface.crowdedPerCell * points; at++) {
        if (!seen(index, at)) continue;
        const key = Math.floor((x(index, at) - plot.x) / cell) * 65536 + Math.floor((y(index, at) - plot.y) / cell), count = cells.get(key) || 0;
        cells.set(key, count + 1);
        shared += 2 * count + 1;
      }
    });
    return [points, shared >= surface.crowdedPerCell * points];
  }
  // Draws the points as one path per series, leaving out those another point of the series covers in the same device pixel.
  const maximumMarks = 500; // More points than this share one path instead of having an element each.
  const pointRing = "var(--cfx-color-surface,Canvas)";
  function drawPoints(document, data, plot, x, y, seen, ink, packed, ratio, parent) {
    const across = Math.ceil(plot.width * ratio) + 1, down = Math.ceil(plot.height * ratio) + 1, shapes = data.series.map((series, index) => {
      const drawn = new Uint8Array(across * down);
      let shape = "";
      for (let at = 0; at < series.values.length; at++) {
        if (!seen(index, at)) continue;
        const px = x(index, at), py = y(index, at), cell = Math.round((py - plot.y) * ratio) * across + Math.round((px - plot.x) * ratio);
        if (drawn[cell]) continue;
        drawn[cell] = 1;
        shape += "M" + Math.round(px * 100) / 100 + " " + Math.round(py * 100) / 100 + "h0";
      }
      return shape;
    });
    const dots = (shape, stroke, width) => { if (shape) element(document, "path", { d: shape, fill: "none", stroke, "stroke-width": width, "stroke-linecap": "round", "data-cfx-dots": "" }, parent); };
    shapes.forEach((shape, index) => {
      if (!packed) dots(shape, data.paint?.surface || pointRing, (pointRadius(data, index) + surface.markerRing) * 2);
      dots(shape, ink(index), pointRadius(data, index) * 2);
    });
  }
  // Finds the scatter points that show, from the full data: by series, then from left to right.
  function pointReader(data, x, y, seen) {
    const last = data.series.length - 1, order = series => pointOrder(data.series[series]).points;
    return {
      find(detail) { const found = locate(data, detail); return found && seen(...found) ? found : null; },
      first(seriesId) {
        for (let series = 0; series <= last; series++) {
          const at = seriesId === undefined || data.series[series].id === seriesId ? order(series).find(at => seen(series, at)) : undefined;
          if (at !== undefined) return [series, at];
        }
        return null;
      },
      step([series, at], key) {
        const back = key === "ArrowLeft" || key === "ArrowUp" || key === "End";
        let rank = pointOrder(data.series[series]).ranks[at];
        if (key === "Home") { series = 0; rank = -1; } else if (key === "End") { series = last; rank = order(last).length; }
        for (;;) {
          rank += back ? -1 : 1;
          while (rank < 0 || rank >= order(series).length) {
            series += back ? -1 : 1;
            if (series < 0 || series > last) return null;
            rank = back ? order(series).length - 1 : 0;
          }
          if (seen(series, order(series)[rank])) return [series, order(series)[rank]];
        }
      },
      // Walks outward from the pointer in both directions and stops where nothing can be closer.
      nearest(px, py, reach) {
        let best = null;
        for (let series = 0; series <= last; series++) {
          const points = order(series), middle = search(0, points.length, rank => x(series, points[rank]), px);
          for (const way of [-1, 1]) for (let rank = way < 0 ? middle - 1 : middle; rank >= 0 && rank < points.length; rank += way) {
            const across = Math.abs(x(series, points[rank]) - px);
            if (across >= reach) break;
            const distance = seen(series, points[rank]) ? Math.hypot(across, y(series, points[rank]) - py) : Infinity;
            if (distance < reach) { reach = distance; best = [series, points[rank]]; }
          }
        }
        return best;
      }
    };
  }
