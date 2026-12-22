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
    if (categories.length > 10000 || !series.length || series.length > 32)
      throw new RangeError("ChartForgeX: at most 10000 categories and 1 to 32 series are supported.");
    return Object.freeze({ ...data, temporal: categories.some(category => category.instant !== null), categories: Object.freeze(categories),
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
    if (categories.some(category => category.instant !== null)) {
      if (categories.some(category => category.instant === null)) throw new TypeError("ChartForgeX: temporal categories require strictly increasing instants.");
      ordered(drop);
    }
    for (let index = drop; index < existing.length; index++)
      if (ids.has(existing[index].id)) throw new TypeError("ChartForgeX: category ids must be unique.");
    return amend(data, categories, data.series.map((series, index) => Object.freeze({ id: series.id, name: series.name,
      values: Object.freeze(series.values.concat(lists[index]).slice(drop)), texts: null })));
  }
  function replacePath(data, series) {
    const id = text(series?.id, "series id"), name = text(series?.name, "series name"), index = data.series.findIndex(item => item.id === id);
    validateValues(series.values, data.categories.length);
    const plain = data.series.map(item => item.texts ? Object.freeze({ ...item, texts: null }) : item);
    plain[index < 0 ? plain.length : index] = Object.freeze({ id, name, values: Object.freeze(series.values.slice()), texts: null });
    return amend(data, data.categories.slice(), plain);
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
