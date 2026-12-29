// ChartForgeX sonification feature: plays the visible values of line, area, scatter and bar charts as tones.
// planNotes turns chart coordinates into timed notes without any audio or page access; the player only schedules them.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry.sonification) return;
  const soundLimits = Object.freeze({
    step: .25, spacing: .08, hold: .2, pause: .5, // Seconds between categories, the shortest note distance, the longest note and the silence between series.
    series: 10, total: 45, // The longest run of one series and of everything together, in seconds.
    low: 175, high: 1400, // Three octaves a small speaker can play.
    width: .7 // How far the sound moves to each side.
  });
  const inside = ratio => Number.isFinite(ratio) && ratio >= -1e-9 && ratio <= 1 + 1e-9;
  const between = (value, low, high) => Math.max(low, Math.min(high, value));
  // More points than notes: each equal stretch of the axis keeps its lowest and its highest value, so no extreme is lost.
  const keepExtremes = (points, most, first, span) => {
    if (points.length <= most) return points;
    const count = Math.max(1, Math.floor(most / 2)), kept = [], buckets = Array.from({ length: count }, () => []);
    for (const point of points) buckets[Math.min(count - 1, Math.floor((span ? (point.at - first) / span : 0) * count))].push(point);
    for (const bucket of buckets) {
      if (!bucket.length) continue;
      let low = bucket[0], high = bucket[0];
      for (const point of bucket) { if (point.level < low.level) low = point; if (point.level > high.level) high = point; }
      kept.push(...(low === high ? [low] : bucket.indexOf(low) < bucket.indexOf(high) ? [low, high] : [high, low]));
    }
    return kept;
  };
  // Categories without a value take their time too. One that no series draws shows as a gap wider than the usual distance.
  const steps = (places, span, enough) => {
    if (places.size > enough) return enough;
    const sorted = [...places].sort((a, b) => a - b), gaps = sorted.slice(1).map((at, index) => at - sorted[index]).sort((a, b) => a - b);
    return Math.max(gaps.length, Math.round(span / gaps[gaps.length >> 1]));
  };
  // chart: { category, horizontal, series: [{ axis, points: [{ x, y }] }] } with axes as captured with the drawing.
  // ratio(axis, value) is the runtime's own axis projection, so scales, breaks and windows sound as they are drawn.
  // Reversed axes keep their reading: a higher value is a higher tone, and time runs from the lowest category to the highest.
  const planNotes = (chart, ratio, limits = soundLimits) => {
    const forward = (axis, value) => { const at = ratio(axis, value); return axis.reversed ? 1 - at : at; };
    const places = new Set();
    const runs = chart.series.map((series, index) => ({ index, points: series.points
      .filter(point => Number.isFinite(point.x))
      .map(point => ({ point, at: forward(chart.category, point.x), level: forward(series.axis, point.y) }))
      .filter(item => inside(item.at) && places.add(item.at) && Number.isFinite(item.point.y) && Number.isFinite(item.level))
      .sort((a, b) => a.at - b.at) })).filter(run => run.points.length);
    if (!runs.length) return { duration: 0, series: [] };
    const first = Math.min(...runs.map(run => run.points[0].at)), span = Math.max(...runs.map(run => run.points[run.points.length - 1].at)) - first;
    // Every series gets the same time, so the same moment is the same category in each of them.
    const slot = limits.total / runs.length, pause = Math.min(limits.pause, slot * .2), hold = Math.min(limits.hold, slot * .2);
    const length = span ? Math.min(limits.series - hold, slot - pause - hold, steps(places, span, limits.series / limits.step) * limits.step) : 0;
    const crowd = Math.max(...runs.map(run => run.points.length));
    // Points that share a category still sound one after another.
    const time = Math.max(length, Math.min(limits.series - hold, slot - pause - hold, (crowd - 1) * limits.spacing));
    const most = Math.max(2, Math.floor(time / limits.spacing + 1e-9) + 1), spacing = Math.min(limits.spacing, time);
    let start = 0;
    const series = runs.map(run => {
      const kept = keepExtremes(run.points, most, first, span), notes = [];
      kept.forEach((item, index) => {
        const natural = span ? (item.at - first) / span * time : 0;
        const latest = time - (kept.length - 1 - index) * spacing;
        const previous = index ? notes[index - 1].time - start + spacing : 0;
        notes.push({ time: start + Math.max(Math.min(natural, latest), previous), point: item.point,
          frequency: limits.low * Math.pow(limits.high / limits.low, between(item.level, 0, 1)),
          pan: chart.horizontal ? 0 : (between(chart.category.reversed ? 1 - item.at : item.at, 0, 1) * 2 - 1) * limits.width });
      });
      notes.forEach((note, index) => { note.duration = Math.min(hold, index + 1 < notes.length ? notes[index + 1].time - note.time : hold); });
      const by = (pick, points = run.points) => points.reduce((best, item) => pick(item.level, best.level) ? item : best).point;
      const result = { index: run.index, start, count: run.points.length, first: run.points[0].point, last: run.points[run.points.length - 1].point,
        low: by((a, b) => a < b), high: by((a, b) => a > b), notes };
      start += time + hold + pause;
      return result;
    });
    return { duration: start - pause, series };
  };
