  // The window appended periods are trimmed to: at most `maximum` periods, none more than `span` milliseconds before the newest.
  function captureWindow(settings) {
    const { maximum, span } = settings ?? {};
    if (maximum !== undefined && (!Number.isInteger(maximum) || maximum < 1)) throw new RangeError("ChartForgeX: maximum must be a positive integer.");
    if (span !== undefined && (typeof span !== "number" || !Number.isFinite(span) || span <= 0))
      throw new RangeError("ChartForgeX: span must be a positive number of milliseconds.");
    return { maximum, span };
  }
  // An accepted path chart with other categories and series. Everything it keeps was validated when it was accepted, so a live
  // change costs what it adds. Texts and ticks described the replaced values.
  function amend(data, categories, series) {
    checkSize(data.type, categories.length, series.length);
    return Object.freeze({ ...data, temporal: categories.length > 0 && categories[0].instant !== null, categories,
      series: Object.freeze(series), valueTicks: null, valueLabels: null });
  }
  function appendPath(data, change, window) {
    const existing = data.categories, added = change.categories.length, ids = new Set();
    const incoming = Array.from(change.categories, category => captureCategory(category, ids));
    const lists = data.series.map(series => {
      const values = Object.prototype.hasOwnProperty.call(change.values, series.id) ? change.values[series.id] : Array(added).fill(null);
      if (!Array.isArray(values) || values.length !== added) throw new TypeError("ChartForgeX: append requires one value per new category.");
      validateValues(values, added);
      return values;
    });
    const total = existing.length + added;
    let drop = window.maximum === undefined ? 0 : Math.max(0, total - window.maximum);
    const at = index => index < existing.length ? existing[index] : incoming[index - existing.length];
    if (window.span !== undefined && total) {
      if (existing.length && !data.temporal || incoming.some(category => category.instant === null))
        throw new TypeError("ChartForgeX: span requires temporal categories.");
      ordered(0);
      if (existing.some(category => ids.has(category.id))) throw new TypeError("ChartForgeX: category ids must be unique.");
      while (drop < total && at(drop).instant < at(total - 1).instant - window.span) drop++;
    }
    // Existing periods are already in order, so only the join and the new periods need a check.
    function ordered(first) {
      for (let index = Math.max(first + 1, existing.length); index < total; index++)
        if (at(index).instant <= at(index - 1).instant) throw new TypeError("ChartForgeX: temporal categories require strictly increasing instants.");
    }
    const categories = existing.slice(drop).concat(drop > existing.length ? incoming.slice(drop - existing.length) : incoming);
    // The periods kept are all timed or all untimed; the new ones have to match them, and each other.
    const kept = incoming.slice(Math.max(0, drop - existing.length)), timed = drop < existing.length ? data.temporal : kept.length > 0 && kept[0].instant !== null;
    if (timed || kept.some(category => category.instant !== null)) {
      if (!timed || kept.some(category => category.instant === null)) throw new TypeError("ChartForgeX: temporal categories require strictly increasing instants.");
      ordered(drop);
    }
    for (let index = drop; index < existing.length; index++)
      if (ids.has(existing[index].id)) throw new TypeError("ChartForgeX: category ids must be unique.");
    return amend(data, categories, data.series.map((series, index) => Object.freeze({ id: series.id, name: series.name,
      values: series.values.slice(drop).concat(drop > existing.length ? lists[index].slice(drop - existing.length) : lists[index]), texts: null })));
  }
  function replacePath(data, series) {
    const id = text(series?.id, "series id"), name = text(series?.name, "series name"), index = data.series.findIndex(item => item.id === id);
    validateValues(series.values, data.categories.length);
    const plain = data.series.map(item => item.texts ? Object.freeze({ ...item, texts: null }) : item);
    plain[index < 0 ? plain.length : index] = Object.freeze({ id, name, values: series.values.slice(), texts: null });
    return amend(data, data.categories, plain);
  }
  // The points a window keeps, as indices in the order they came. The oldest leave: over time those with the earliest x, however
  // late they came, and otherwise those that came first.
  function keptPoints(count, x, timed, maximum, earliest) {
    const kept = [];
    let sorted = true;
    for (let at = 0; at < count; at++) if (x(at) >= earliest) {
      if (kept.length && x(at) < x(kept[kept.length - 1])) sorted = false;
      kept.push(at);
    }
    const excess = maximum === undefined ? 0 : kept.length - maximum;
    if (excess <= 0) return kept;
    if (!timed || sorted) return kept.slice(excess);
    const oldest = new Set(kept.slice().sort((a, b) => x(a) - x(b) || a - b).slice(0, excess));
    return kept.filter(at => !oldest.has(at));
  }
  // A scatter with points added to some of its series. Points keep their names and texts; ticks described the replaced values.
  function appendPoints(data, points, window) {
    if (window.span !== undefined && !data.clock) throw new TypeError("ChartForgeX: span requires a scatter over time.");
    countPoints(data.series.map(series => points[series.id]));
    const added = data.series.map(series => Object.prototype.hasOwnProperty.call(points, series.id) ? capturePoints(points[series.id]) : null);
    let earliest = -Infinity;
    if (window.span !== undefined) earliest = extent(data.series.concat(added.filter(Boolean)).map(series => series.x))[1] - window.span;
    const series = data.series.map((item, index) => {
      const more = added[index], before = item.values.length, count = before + (more ? more.values.length : 0);
      if (before && more?.values.length && !item.ids !== !more.ids) throw new TypeError("ChartForgeX: a series has ids for all of its points or for none.");
      // Checked before the window drops any, so a new point can't pass for one that leaves with this append.
      if (item.ids && more?.ids) {
        const names = new Set(item.ids);
        if (more.ids.some(id => names.has(id))) throw new TypeError("ChartForgeX: point ids must be unique in their series.");
      }
      const kept = keptPoints(count, at => at < before ? item.x[at] : more.x[at - before], !!data.clock, window.maximum, earliest);
      if (count === before && kept.length === before) return item;
      const join = (old, fresh) => kept.map(at => at < before ? old(at) : fresh(at - before));
      const texts = name => {
        const old = item[name], fresh = more?.[name];
        if (!old && !fresh) return null;
        const mixed = old instanceof PointTexts;
        return new PointTexts(mixed ? old.base : typeof old === "function" ? old : null,
          join(at => mixed ? old.list[at] : typeof old === "function" ? at : old?.[at] ?? null, at => listed(fresh, at) ?? null));
      };
      const ids = (before ? item.ids : more?.ids) ? join(at => item.ids[at], at => more.ids[at]) : null, next = item.next ?? before;
      return Object.freeze({ ...item, x: join(at => item.x[at], at => more.x[at]), values: join(at => item.values[at], at => more.values[at]), ids,
        labels: texts("labels"), texts: texts("texts"), tooltips: texts("tooltips"),
        keys: Float64Array.from(join(at => item.keys ? item.keys[at] : at, at => next + at)), next: next + count - before });
    });
    if (series.every((item, index) => item === data.series[index])) return data;
    checkPoints(series, data.clock, added);
    const [xDomain, valueDomain] = data.pinned.map(ends => ends.includes(null) ? null : ends);
    return Object.freeze({ ...data, series: Object.freeze(series), xDomain, valueDomain, xTicks: null, xLabels: null, valueTicks: null, valueLabels: null });
  }
  // Makes one drawn element read like another of the same shape, reusing its nodes, and records which node stands for which.
  function patch(node, next, nodes) {
    for (const { name } of Array.from(node.attributes)) if (!next.hasAttribute(name)) node.removeAttribute(name);
    for (const { name, value } of Array.from(next.attributes)) if (node.getAttribute(name) !== value) node.setAttribute(name, value);
    nodes.set(next, node);
    // Text counts as a child: an axis caption is a text node beside its title.
    const wanted = Array.from(next.childNodes), present = Array.from(node.childNodes);
    wanted.forEach((child, index) => {
      const current = present[index];
      if (!current) node.appendChild(child);
      else if (current.nodeName !== child.nodeName) current.replaceWith(child);
      else if (child.nodeType === 1) patch(current, child, nodes);
      else if (current.data !== child.data) current.data = child.data;
    });
    for (const extra of present.slice(wanted.length)) extra.remove();
  }
