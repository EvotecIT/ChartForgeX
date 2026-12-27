  // Points with a numeric x and y of their own. A point is named by its id, or by its place in the series.
  function captureScatter(input) {
    if (!Array.isArray(input.series)) throw new TypeError("ChartForgeX: a scatter needs series of x and values.");
    const seriesIds = new Set();
    const sizes = input.series.map(item => Array.isArray(item?.values) ? item.values.length : 0);
    checkSize("scatter", Math.max(0, ...sizes), sizes.length, sizes.reduce((sum, size) => sum + size, 0));
    const strings = (values, count, field) => {
      if (values === undefined || values === null) return null;
      if (!Array.isArray(values) || values.length !== count) throw new TypeError("ChartForgeX: scatter " + field + " need one string per point.");
      return Array.from(values, value => text(value, "a point's " + field));
    };
    const series = Array.from(input.series, item => {
      const id = text(item?.id, "series id"), name = text(item?.name, "series name"), count = item.values?.length;
      if (seriesIds.has(id)) throw new TypeError("ChartForgeX: series ids must be unique.");
      seriesIds.add(id);
      validateValues(item.values, count);
      validateValues(item.x, count);
      if (item.x.includes(null)) throw new TypeError("ChartForgeX: every scatter point needs a finite x.");
      const ids = strings(item.ids, count, "ids");
      if (ids && new Set(ids).size !== count) throw new TypeError("ChartForgeX: point ids must be unique in their series.");
      return Object.freeze({ id, name, x: item.x.slice(), values: item.values.slice(), ids, labels: strings(item.labels, count, "labels"), texts: captureTexts(item.texts, count) });
    });
    const [low, high] = spread(series.map(item => item.x));
    if (!Number.isFinite(high - low)) throw new RangeError("ChartForgeX: the numeric domain exceeds the supported finite range.");
    return Object.freeze(frame(input, captureValueAxis(input, { type: "scatter", label: text(input.label, "chart label"), temporal: false, step: null,
      categories: Object.freeze([]), series: Object.freeze(series) })));
  }
  const pointId = (series, at) => series.ids ? series.ids[at] : String(at);
  function pointIndex(series, id) {
    if (series.ids) return series.ids.indexOf(id);
    const at = Number(id);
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
  // The horizontal axis over the points: its ends and ticks.
  function pointAxis(data) {
    const [low, high] = spread(data.series.map(series => series.x)), ticks = cleanTicks(low, high) || [low, high];
    return [ticks[0], ticks[ticks.length - 1], ticks];
  }
  // Points sit too close for surface rings when they share ring-sized cells, as in native scatters: each ring would erase the
  // points drawn before it.
  function crowded(data, plot, x, y) {
    const cell = 2 * (surface.markerRadius + surface.markerRing), cells = new Map();
    const points = data.series.reduce((sum, series) => sum + pointOrder(series).points.length, 0);
    let shared = 0;
    if (points < surface.crowdedMinimum) return false;
    data.series.forEach((series, index) => {
      for (let at = 0; at < series.values.length && shared < surface.crowdedPerCell * points; at++) {
        if (series.values[at] === null) continue;
        const key = Math.floor((x(index, at) - plot.x) / cell) * 65536 + Math.floor((y(index, at) - plot.y) / cell), count = cells.get(key) || 0;
        cells.set(key, count + 1);
        shared += 2 * count + 1;
      }
    });
    return shared >= surface.crowdedPerCell * points;
  }
  // Draws the points as one path per series, leaving out those another point of the series covers in the same device pixel.
  const maximumMarks = 500; // More points than this share one path instead of having an element each.
  const pointRing = "var(--cfx-color-surface,Canvas)";
  function drawPoints(document, data, plot, x, y, ink, packed, ratio, parent) {
    const across = Math.ceil(plot.width * ratio) + 1, down = Math.ceil(plot.height * ratio) + 1, shapes = data.series.map((series, index) => {
      const drawn = new Uint8Array(across * down);
      let shape = "";
      for (let at = 0; at < series.values.length; at++) {
        if (series.values[at] === null) continue;
        const px = x(index, at), py = y(index, at), cell = Math.round((py - plot.y) * ratio) * across + Math.round((px - plot.x) * ratio);
        if (drawn[cell]) continue;
        drawn[cell] = 1;
        shape += "M" + Math.round(px * 100) / 100 + " " + Math.round(py * 100) / 100 + "h0";
      }
      return shape;
    });
    const dots = (shape, stroke, width) => { if (shape) element(document, "path", { d: shape, fill: "none", stroke, "stroke-width": width, "stroke-linecap": "round", "data-cfx-dots": "" }, parent); };
    shapes.forEach((shape, index) => {
      if (!packed) dots(shape, pointRing, (surface.markerRadius + surface.markerRing) * 2);
      dots(shape, ink(index), surface.markerRadius * 2);
    });
  }
  // Finds scatter points from the full data: by series, then from left to right.
  function pointReader(data, x, y) {
    const last = data.series.length - 1, order = series => pointOrder(data.series[series]).points;
    return {
      find: detail => locate(data, detail),
      first(seriesId) {
        for (let series = 0; series <= last; series++)
          if ((seriesId === undefined || data.series[series].id === seriesId) && order(series).length) return [series, order(series)[0]];
        return null;
      },
      step([series, at], key) {
        const back = key === "ArrowLeft" || key === "ArrowUp" || key === "End";
        let rank = pointOrder(data.series[series]).ranks[at];
        if (key === "Home") { series = 0; rank = -1; } else if (key === "End") { series = last; rank = order(last).length; }
        for (rank += back ? -1 : 1; rank < 0 || rank >= order(series).length; rank = back ? order(series).length - 1 : 0) {
          series += back ? -1 : 1;
          if (series < 0 || series > last) return null;
        }
        return [series, order(series)[rank]];
      },
      // Walks outward from the pointer in both directions and stops where nothing can be closer.
      nearest(px, py, reach) {
        let best = null;
        for (let series = 0; series <= last; series++) {
          const points = order(series), middle = search(0, points.length, rank => x(series, points[rank]), px);
          for (const way of [-1, 1]) for (let rank = way < 0 ? middle - 1 : middle; rank >= 0 && rank < points.length; rank += way) {
            const across = Math.abs(x(series, points[rank]) - px);
            if (across >= reach) break;
            const distance = Math.hypot(across, y(series, points[rank]) - py);
            if (distance < reach) { reach = distance; best = [series, points[rank]]; }
          }
        }
        return best;
      }
    };
  }
