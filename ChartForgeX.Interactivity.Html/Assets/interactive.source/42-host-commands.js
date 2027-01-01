
  const dataKind = node => renderedTargetKind(node) !== 'legend' && (renderedTargetKind(node) !== 'series' || node.dataset.cfxValue !== undefined);
  const isDataTarget = node => isInteractiveTarget(node) && dataKind(node);
  // The chart's targets are already interactive; only their kind is checked again.
  const dataTargets = root => chartTargets(root).filter(dataKind);
  const targetCategory = node => {
    const data = node.dataset || {};
    return data.cfxXLabel ?? data.cfxCategoryLabel ?? data.cfxCategory
      ?? (['pie', 'donut', 'pyramid', 'funnel'].includes((data.cfxKind || '').toLowerCase()) ? data.cfxLabel : undefined);
  };
  // OLE Automation days as UTC milliseconds, rounded to whole milliseconds as DateTime does.
  const oaMilliseconds = value => Math.round(value * 864e5) - 2209161600000;
  const dataValue = (value, time) => {
    if (!tooltipNumber(value)) return undefined;
    const number = Number(value);
    if (!time || number < 0) return number;
    const instant = new Date(oaMilliseconds(number));
    return Number.isFinite(instant.valueOf()) ? instant.toISOString() : undefined;
  };
  const timeTarget = node => {
    const projection = node.closest('.cfx-interactive-chart')?._cfxDataProjection;
    const axis = projection?.horizontal ? projection.y : projection?.x;
    return axis ? axis.scale === 'time' && axis.minimum >= 0
      : node.dataset.cfxXScale === 'time' || node.dataset.cfxRangeScale === 'time';
  };
  const targetRawX = node => timeTarget(node) ? node.dataset.cfxXInstant ?? dataValue(node.dataset.cfxX, true) : dataValue(node.dataset.cfxX, false);
  const targetDataRange = node => {
    const data = node.dataset;
    const lower = data.cfxRangeStart;
    const upper = data.cfxRangeEnd;
    if (lower === undefined || upper === undefined) return undefined;

    const time = data.cfxRangeScale === 'time' && timeTarget(node) && Number(lower) >= 0 && Number(upper) >= 0;
    const from = time ? data.cfxRangeStartInstant ?? dataValue(lower, true) : dataValue(lower, false);
    const to = time ? data.cfxRangeInclusiveEndInstant ?? data.cfxRangeEndInstant ?? dataValue(upper, true) : dataValue(upper, false);
    return from === undefined || to === undefined ? undefined : [from, to];
  };
  const contributorObservationIds = node => {
    const sources = sourcePointCollection(node);
    if (!sources) return undefined;
    const ids = node.closest('.cfx-interactive-chart')?._cfxObservationIds?.[Number(node.dataset.cfxSeries)];
    const authored = sources.map(index => ids?.get(index)).filter(id => id !== undefined);
    return authored.length ? authored : undefined;
  };
  const syncSelectionAppearance = root => {
    const nodes = dataTargets(root), selected = nodes.some(node => node.classList.contains('cfx-selected'));
    const selectionForeground = nodes.some(node => node.classList.contains('cfx-selected') && keyboardTargetAvailable(node));
    const highlightForeground = nodes.some(node => node.classList.contains('cfx-highlighted') && keyboardTargetAvailable(node));
    root.toggleAttribute('data-cfx-has-selection', selected);
    if (selected) root.dataset.cfxHasSelection = 'true';
    nodes.forEach(node => {

      const active = node.classList.contains('cfx-selected') || node.classList.contains('cfx-highlighted');
      node.classList.toggle('cfx-selection-dim', selectionForeground && root.dataset.cfxDimOthersSelected === 'true' && !active);
      node.classList.toggle('cfx-linked-dim', highlightForeground && root._cfxHostHighlight?.dim === true && !active);
    });
    syncCartesianLinkedPaint(root, nodes);
    refreshSelectionCuePaint(root, nodes);
  };
  const selectionSignature = root => selectedTargets(root).map(targetKey).join('\n');
  const publishSelectionChange = (root, reason, sync = false, previousTargets) => {
    syncSelectionAppearance(root);
    const targets = selectedTargets(root);
    emitHostEvent(root, 'cfxselectionchange', { reason, targets });
    if (sync) emitSync(root, { action: 'compare', count: targets.length, targets, previousTargets });
    return targets;
  };
  const copyHostValue = value => value == null ? value : JSON.parse(JSON.stringify(value));
  const hostMatch = match => {
    if (!match || typeof match !== 'object' || Array.isArray(match)) throw new TypeError('Expected a chart target match.');
    const candidate = copyHostValue(match);
    for (const key of ['targets', 'observationIds', 'categories', 'seriesKeys', 'sourcePoints', 'ranges'])
      if (candidate[key] !== undefined && !Array.isArray(candidate[key])) throw new TypeError('Chart match ' + key + ' must be an array.');
    return candidate;
  };

  const intervalNumber = value => typeof value === 'number' && Number.isFinite(value) ? value
    : typeof value === 'string' && /(?:Z|[+-]\d\d:\d\d)$/.test(value)
      ? Date.parse(value.replace(/(\.\d{3})\d+(Z|[+-]\d\d:\d\d)$/, '$1$2')) : NaN;
  const compareIntervalValues = (left, right) => {
    const a = intervalNumber(left), b = intervalNumber(right);
    if (a !== b) return a < b ? -1 : 1;
    if (typeof left !== 'string') return 0;

    const remainder = value => (value.match(/\.(\d+)(?:Z|[+-]\d\d:\d\d)$/)?.[1] || '').slice(3);
    const x = remainder(left), y = remainder(right), length = Math.max(x.length, y.length);
    const paddedX = x.padEnd(length, '0'), paddedY = y.padEnd(length, '0');
    return paddedX === paddedY ? 0 : paddedX < paddedY ? -1 : 1;
  };
  const overlapsRange = (target, range) => {
    if (!Array.isArray(range) || range.length !== 2) return false;
    const from = intervalNumber(range[0]), to = intervalNumber(range[1]);
    const values = target.range || (target.x !== undefined ? [target.x, target.x] : null);
    if (!values || !Number.isFinite(from) || !Number.isFinite(to)) return false;
    if (typeof range[0] !== typeof values[0] || typeof range[1] !== typeof values[1] || typeof range[0] !== typeof range[1]) return false;
    const lower = intervalNumber(values[0]), upper = intervalNumber(values[1]);
    if (!Number.isFinite(lower) || !Number.isFinite(upper)) return false;
    const [rangeStart, rangeEnd] = compareIntervalValues(range[0], range[1]) <= 0 ? range : [range[1], range[0]];
    const [targetStart, targetEnd] = compareIntervalValues(values[0], values[1]) <= 0 ? values : [values[1], values[0]];
    return compareIntervalValues(targetStart, rangeEnd) <= 0 && compareIntervalValues(targetEnd, rangeStart) >= 0;
  };
  const matchesHostTarget = (node, match) => {
    const target = targetIdentity(node);
    const scoped = !match.seriesKey || match.seriesKey === target.seriesKey;
    return (match.targets || []).some(item => item && (!item.seriesKey || item.seriesKey === target.seriesKey) && matchesTargetIdentity(node, item))
      || scoped && (match.observationIds || []).some(id => target.observationId === id || target.observationIds?.includes(id))
      || (match.categories || []).includes(target.category)
      || (match.seriesKeys || []).includes(target.seriesKey)
      || scoped && (match.sourcePoints || []).some(item => item && item.seriesKey === target.seriesKey
        && (Number(target.sourcePoint) === item.index || target.sourcePoints?.includes(item.index)))
      || scoped && (match.ranges || []).some(range => overlapsRange(target, range));
  };
  const resolveHostTargets = (root, match) => {
    const normalized = match === undefined ? null : hostMatch(match), seen = new Set();
    const targets = dataTargets(root).filter(node => normalized === null || matchesHostTarget(node, normalized))
      .map(targetIdentity).filter(target => {
        const key = targetKey(target);
        if (seen.has(key)) return false;
        seen.add(key); return true;
      });
    return copyHostValue(targets);
  };
  const runSelectionCommand = (root, match, options = {}, isCurrent) => {
    if (!hasFeature(root, 'Selection')) return [];
    const normalized = hostMatch(match), mode = options.mode || 'replace';
    if (!['replace', 'add', 'remove'].includes(mode)) throw new TypeError('Selection mode must be replace, add or remove.');
    settleChartUpdateMotion(root);
    const previousTargets = selectedTargets(root);
    const nodes = dataTargets(root), matching = new Set(nodes.filter(node => matchesHostTarget(node, normalized)));
    const single = root.dataset.cfxSelectionMode === 'single', first = matching.values().next().value;
    const changed = [];
    nodes.forEach(node => {
      const before = node.classList.contains('cfx-selected'), matches = matching.has(node);
      const selected = mode === 'replace' ? matches && (!single || node === first)
        : mode === 'add' && single && first ? node === first : matches ? mode === 'add' : before;
      if (selected === before) return;
      setNodeSelected(node, selected); changed.push({ node, selected });
    });
    syncSelectionAppearance(root); renderCompare(root); syncResetControl(root);
    if (changed.length && options.emit === true) {
      for (const { node, selected } of changed) {
        emitHostEvent(root, 'cfxselect', { label: text(node), selected, target: targetIdentity(node) });
        if (isCurrent && !isCurrent()) return [];
      }
      publishSelectionChange(root, 'command');
      if (isCurrent && !isCurrent()) return [];
      publishCompare(root, false);
      if (isCurrent && !isCurrent()) return [];
    }
    const targets = selectedTargets(root);
    if (changed.length && options.sync === true) emitSync(root, { action: 'compare', count: targets.length, targets,
      previousTargets: mode === 'replace' ? undefined : previousTargets });
    return targets;
  };
  const clearBrushCommand = (root, options = {}) => {
    if (!hasFeature(root, 'Brush')) return false;
    settleChartUpdateMotion(root);
    const changed = clearBrush(root);
    if (changed && options.emit === true) emitHostEvent(root, 'cfxbrushclear', {});
    if (changed && options.sync === true) emitSync(root, { action: 'brush', bounds: '', clear: true });
    return changed;
  };
  const clearSelectionCommand = (root, options = {}) => {
    clearBrushCommand(root, options);
    return runSelectionCommand(root, { targets: [] }, { ...options, mode: 'replace' });
  };

  const projectHostHighlight = (root, source, synchronize = false) => {
    const state = copyHostValue(source);
    if (!state) return state;
    const match = state.match, nodes = dataTargets(root);
    const series = JSON.parse(root.dataset.cfxPreparedChart).series;
    const sharedKeys = new Set(series.filter(series => !series.local).map(series => series.key));
    const retainTarget = synchronize ? target => target.seriesScope !== 'local' : durableChartTarget;
    let observationOwners;
    const observationReferences = (ids, seriesKey) => {

      if (!observationOwners) {
        observationOwners = new Map();
        series.forEach(owner => (owner.observationIds || []).forEach(({ id }) => {
          if (!observationOwners.has(id)) observationOwners.set(id, []);
          observationOwners.get(id).push(owner);
        }));
      }
      const resolved = resolveHostTargets(root, { observationIds: ids, seriesKey });
      return ids.flatMap(observationId => {
        const matching = resolved.filter(target => target.observationId === observationId || target.observationIds?.includes(observationId));
        const declared = (observationOwners.get(observationId) || []).filter(owner => !seriesKey || owner.key === seriesKey);
        const keys = matching.length || declared.length
          ? [...matching.filter(target => target.seriesScope === 'shared' && sharedKeys.has(target.seriesKey)).map(target => target.seriesKey),
            ...declared.filter(owner => !owner.local).map(owner => owner.key)]
          : Array.from(sharedKeys).filter(key => !seriesKey || key === seriesKey);
        return Array.from(new Set(keys)).map(seriesKey => ({ seriesKey, observationId }));
      });
    };
    let removed = false;
    const retain = (key, predicate) => {
      if (!match[key]) return;
      const original = match[key]; match[key] = original.filter(predicate);
      removed ||= match[key].length !== original.length;
    };
    retain('seriesKeys', key => sharedKeys.has(key));
    if (match.targets) {
      const original = match.targets;
      const projected = original.map(item => {
        if (item?.observationId !== undefined && !item.targetId)
          return observationReferences([item.observationId], item.seriesKey);
        return nodes.filter(node => item && matchesTargetIdentity(node, item)).map(targetIdentity).filter(retainTarget);
      });
      match.targets = projected.flat();
      removed ||= projected.some(targets => !targets.length);
    }
    if (match.observationIds) {
      const references = observationReferences(match.observationIds, match.seriesKey);
      const unique = new Map(references.map(item => [JSON.stringify([item.seriesKey, item.observationId]), item]));
      match.targets = [...(match.targets || []), ...unique.values()];
      delete match.observationIds;
      removed = true;
    }

    if (synchronize) retain('sourcePoints', item => item && sharedKeys.has(item.seriesKey));
    else if (match.sourcePoints?.length) { match.sourcePoints = []; removed = true; }
    if (match.seriesKey && !sharedKeys.has(match.seriesKey)) {
      for (const key of ['sourcePoints', 'ranges']) if (match[key]?.length) { match[key] = []; removed = true; }
      delete match.seriesKey;
    }
    return removed && !['targets', 'observationIds', 'categories', 'seriesKeys', 'sourcePoints', 'ranges'].some(key => match[key]?.length) ? null : state;
  };
  const captureHostHighlight = (root, sameSource = false) => sameSource
    ? copyHostValue(root._cfxHostHighlight || null) : projectHostHighlight(root, root._cfxHostHighlight || null);
  const applyHostHighlight = (root, state) => {
    root._cfxHostHighlight = state ? copyHostValue(state) : null;
    const nodes = dataTargets(root), highlighted = state ? nodes.filter(node => matchesHostTarget(node, state.match)) : [];
    const active = new Set(highlighted);
    nodes.forEach(node => {
      const match = active.has(node);
      node.classList.toggle('cfx-highlighted', match);
      node.toggleAttribute('data-cfx-highlighted', match);
      if (match) node.dataset.cfxHighlighted = 'true';
    });
    syncSelectionAppearance(root);
    const region = root.querySelector('[data-cfx-live]');
    if (region) region.textContent = state ? uiText(root, 'Highlighted', '{count} marks highlighted', { count: highlighted.length }) : uiText(root, 'HighlightCleared', 'Highlight cleared');
    return highlighted.map(targetIdentity);
  };
  const runHighlightCommand = (root, match, options = {}) => {
    if (!hasFeature(root, 'Selection')) return [];
    const state = { match: hostMatch(match), dim: options.dim === true, source: options.source || '' };
    settleChartUpdateMotion(root);
    const targets = applyHostHighlight(root, state);
    if (options.emit === true) emitHostEvent(root, 'cfxhighlight', { count: targets.length, targets, source: state.source });
    if (options.sync === true) emitSync(root, { action: 'highlight', state: projectHostHighlight(root, state, true) });
    return targets;
  };
  const clearHighlightCommand = (root, options = {}) => {
    if (!hasFeature(root, 'Selection')) return [];
    settleChartUpdateMotion(root);
    applyHostHighlight(root, null);
    if (options.emit === true) emitHostEvent(root, 'cfxhighlightclear', {});
    if (options.sync === true) emitSync(root, { action: 'highlight', state: null });
    return [];
  };
  const bindHostCommands = root => {
    if (!root.querySelector('[data-cfx-live]')) {
      const region = document.createElement('span');
      region.setAttribute('data-cfx-live', 'true'); region.setAttribute('aria-live', 'polite');
      region.className = 'cfx-visually-hidden'; root.appendChild(region);
    }
    listenChart(root, root, 'cfx-unpin-tooltip', () => unpinTooltip(root));
    listenChart(root, root, 'cfx-clear-brush', event => clearBrushCommand(root, event.detail || {}));
    listenChart(root, root, 'cfx-clear-selection', event => clearSelectionCommand(root, event.detail || {}));
    if (!hasFeature(root, 'Selection')) return;
    for (const [name, execute] of [['cfx-select', runSelectionCommand], ['cfx-highlight', runHighlightCommand]])
      listenChart(root, root, name, event => { const detail = event.detail || {}; execute(root, detail.match, detail); });
    listenChart(root, root, 'cfx-clear-highlight', event => clearHighlightCommand(root, event.detail || {}));
  };
