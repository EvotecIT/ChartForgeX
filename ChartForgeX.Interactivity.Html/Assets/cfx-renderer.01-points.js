  // Lines, areas and scatters draw what their width can show, so they take many more observations than types that draw each one.
  const maximumCategories = 10000, maximumPoints = 250000, maximumValues = 1000000;
  function checkSize(type, points, series, values = points * series) {
    const most = paths.has(type) || type === "scatter" ? maximumPoints : maximumCategories;
    if (points > most || series < 1 || series > 32 || values > maximumValues)
      throw new RangeError("ChartForgeX: at most " + most + (type === "scatter" ? " points a series" : " categories") + ", 1 to 32 series and " + maximumValues + " values are supported.");
  }
  // The observation a mark's identity names, as its series and index, or null when the chart has no such value.
  function locate(data, detail) {
    const series = data.series.findIndex(item => item.id === detail.seriesId);
    if (series < 0) return null;
    const at = data.type === "scatter" ? pointIndex(data.series[series], detail.categoryId) : data.categories.findIndex(category => category.id === detail.categoryId);
    return at < 0 || data.series[series].values[at] === null ? null : [series, at];
  }
  // The first index from `low` up to `high` whose ascending value isn't below the target, or `high`.
  function search(low, high, value, target) {
    while (low < high) {
      const middle = (low + high) >> 1;
      if (value(middle) < target) low = middle + 1; else high = middle;
    }
    return low;
  }
  // The samples that shape a drawing whose pixel columns hold several: each column's first, last, lowest and highest value of
  // every list, and both sides of each gap. Lists that share a boundary, as stacked areas do, are sampled together.
  function columnSamples(lists, first, last, column) {
    const kept = [], lows = lists.map(() => -1), highs = lists.map(() => -1);
    for (let start = first; start <= last;) {
      const cell = column(start), picks = [start];
      let end = start;
      for (let at = start; at <= last && (at === start || column(at) === cell); at++) {
        end = at;
        for (let index = 0; index < lists.length; index++) {
          const list = lists[index], value = list[at];
          if (at > start && (value === null) !== (list[at - 1] === null)) picks.push(at - 1, at);
          if (value === null) continue;
          if (lows[index] < 0) lows[index] = highs[index] = at;
          else if (value < list[lows[index]]) lows[index] = at;
          else if (value > list[highs[index]]) highs[index] = at;
        }
      }
      picks.push(end);
      for (let index = 0; index < lists.length; index++) if (lows[index] >= 0) { picks.push(lows[index], highs[index]); lows[index] = highs[index] = -1; }
      picks.sort((a, b) => a - b);
      picks.forEach((at, index) => { if (!index || at !== picks[index - 1]) kept.push(at); });
      start = end + 1;
    }
    return kept;
  }
  // Where each value of a stacked area starts: on the values of the same sign before it in its category.
  function stackBases(data) {
    const count = data.categories.length, up = new Float64Array(count), down = new Float64Array(count);
    return data.series.map(series => {
      const bases = new Float64Array(count);
      for (let at = 0; at < count; at++) {
        const value = series.values[at], sums = value >= 0 ? up : down;
        if (value !== null) { bases[at] = sums[at]; sums[at] += value; }
      }
      return bases;
    });
  }
  // Finds the observations of a line or area drawn without an element each, from the full data and in the order its marks
  // would have: by series, then by period. Observations are pairs of a series and an index.
  function lineReader(data, from, to, x, y) {
    const last = data.series.length - 1, has = (series, at) => at >= from && at <= to && data.series[series].values[at] !== null;
    return {
      find(detail) { const found = locate(data, detail); return found && has(found[0], found[1]) ? found : null; },
      first(seriesId) {
        for (let series = 0; series <= last; series++) {
          if (seriesId !== undefined && data.series[series].id !== seriesId) continue;
          for (let at = from; at <= to; at++) if (has(series, at)) return [series, at];
        }
        return null;
      },
      step([series, at], key) {
        const back = key === "ArrowLeft" || key === "ArrowUp" || key === "End";
        if (key === "Home") { series = 0; at = from - 1; } else if (key === "End") { series = last; at = to + 1; }
        for (;;) {
          at += back ? -1 : 1;
          if (at < from || at > to) { series += back ? -1 : 1; if (series < 0 || series > last) return null; at = back ? to : from; }
          if (has(series, at)) return [series, at];
        }
      },
      nearest(px, py, reach) {
        let best = null;
        for (let at = search(from, to + 1, x, px - reach); at <= to && x(at) - px < reach; at++) {
          const across = Math.abs(x(at) - px);
          for (let series = 0; series <= last && across < reach; series++) {
            if (!has(series, at)) continue;
            const distance = Math.hypot(across, y(series, at) - py);
            if (distance < reach) { reach = distance; best = [series, at]; }
          }
        }
        return best;
      }
    };
  }
  // What the hover script reads: how many stops the chart has, their identity and values, and the way back to one. A line has a
  // stop per category that shows every series; each point of a scatter is a stop of its own.
  function hoverSource(data, result, source, gapText) {
    const { ink, number, naming } = result, scatter = data.type === "scatter", starts = [];
    let count = data.categories.length;
    if (scatter) { count = 0; for (const series of data.series) { starts.push(count); count += pointOrder(series).points.length; } }
    const point = stop => {
      let series = starts.length - 1;
      while (starts[series] > stop) series--;
      return [series, pointOrder(data.series[series]).points[stop - starts[series]]];
    };
    const value = (series, at) => series.values[at] === null ? null : { text: listed(series.texts, at) ?? number.format(series.values[at]) };
    return {
      name: source?.name || data.label, gapText, count, point, stop: (series, at) => starts[series] + pointOrder(data.series[series]).ranks[at],
      series: data.series.map((series, index) => ({ name: source?.series[index].name ?? series.name, paint: ink(index) })),
      // Points are ordered by series and x, so a point that moved is looked up by its identity. That of a category, from before
      // the chart became a scatter, isn't one.
      ...(scatter && { find(id) {
        let key = null;
        try { key = JSON.parse(id); } catch { return -1; }
        const found = Array.isArray(key) ? locate(data, { seriesId: key[0], categoryId: key[1] }) : null;
        return found ? this.stop(...found) : -1;
      } }),
      id(stop) {
        if (!scatter) return data.categories[stop].id;
        const [series, at] = point(stop);
        return JSON.stringify([data.series[series].id, pointId(data.series[series], at)]);
      },
      row(stop) {
        if (source && !scatter) return source.row(source.positions[stop]);
        if (!scatter) return { text: data.categories[stop].label, cells: data.series.map(series => value(series, stop)) };
        const [index, at] = point(stop), series = data.series[index], tooltip = listed(series.tooltips, at);
        return tooltip != null ? { text: tooltip, cells: [] } : { text: naming(series, at).label, cells: data.series.map((_, other) => other === index ? value(series, at) : undefined) };
      }
    };
  }
  // Where the hover script finds those stops in a drawing: the plot, the first and last stop in it, a stop's place, and the
  // stop a pointer reads. A scatter's stops have a height too.
  function hoverPlot(data, result, hover, width) {
    const { plot, reader } = result, frame = [width, plot.x, plot.y, plot.width, plot.height];
    // The stops of points outside the view are left out.
    if (data.type === "scatter") return { frame, first: 0, last: hover.count - 1, stops: result.seen && data.series.flatMap((series, index) =>
      Array.from(pointOrder(series).points).filter(at => result.seen(index, at)).map(at => hover.stop(index, at))), x: stop => result.x(...hover.point(stop)), y: stop => result.y(...hover.point(stop)),
      nearest(x, y) { const found = reader.nearest(x, y, 24); return found ? hover.stop(...found) : -1; } };
    const { from, to } = result, x = stop => result.x(0, stop);
    return { frame, first: from, last: to, x, nearest(px, py) {
      const at = search(from, to + 1, x, px);
      let best = at > from && (at > to || px - x(at - 1) <= x(at) - px) ? at - 1 : at > to ? -1 : at, reach = 24;
      // Many samples can share the pixel under the pointer. The one drawn closest to it is the one a reader points at.
      if (best >= 0 && Math.abs(x(Math.min(to, best + 1)) - x(Math.max(from, best - 1))) < 1)
        for (let stop = search(from, to + 1, x, px - 1); stop <= to && x(stop) <= px + 1; stop++) data.series.forEach((series, index) => {
          const distance = series.values[stop] === null ? Infinity : Math.abs(result.y(index, stop) - py);
          if (distance < reach) { reach = distance; best = stop; }
        });
      return best;
    } };
  }
