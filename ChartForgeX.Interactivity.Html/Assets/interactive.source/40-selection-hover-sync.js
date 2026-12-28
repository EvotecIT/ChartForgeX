  const toggleSelection = (root, node, event) => {
    if (!hasFeature(root, 'Selection') || !isDataTarget(node)) return;
    const previousTargets = selectedTargets(root);
    const previous = previousTargets.map(targetKey).join('\n');
    const mode = root.dataset.cfxSelectionMode || 'toggle';
    const toggle = mode === 'toggle' || mode === 'replace' && (event?.ctrlKey || event?.metaKey);
    const selected = toggle ? !node.classList.contains('cfx-selected') : true;
    if (mode === 'single' || mode === 'replace' && !toggle && !event?.shiftKey) clearSelections(root);
    setNodeSelected(node, selected);
    syncResetControl(root);
    const target = targetIdentity(node);
    emitHostEvent(root, 'cfxselect', { label: text(node), selected, target });
    emitSync(root, { action: 'selection', label: text(node), selected, target });
    syncSelectionAppearance(root);
    if (previous !== selectionSignature(root)) publishSelectionChange(root, event instanceof KeyboardEvent ? 'keyboard' : 'click', true, previousTargets);
    publishCompare(root, false);
  };
  const setNodeSelected = (node, selected) => {
    node.classList.toggle('cfx-selected', selected);
    const value = selected ? 'true' : 'false';
    if (node.getAttribute('aria-selected') !== value) node.setAttribute('aria-selected', value);
    const source = node.closest?.('.cfx-interactive-chart')?._cfxStandaloneHierarchy?.byId.get(node.dataset.cfxNode);
    if (source && source !== node) {
      source.classList.toggle('cfx-selected', selected); source.setAttribute('aria-selected', value);
    }
  };
  const activateDataMark = (root, tip, node, event) => {
    if (!(event instanceof KeyboardEvent && event.key === ' ') && (activateHierarchyTarget(root, node) || activateDrillTarget(root, node))) return;
    toggleSelection(root, node, event);
    pinTip(root, tip, node, event);
  };
  const setNodeHovered = (node, hovered, related) => {
    node.classList.toggle('cfx-hovered', hovered);
    node.classList.toggle('cfx-hover-related', related && !hovered);
  };
  const targetRelated = (node, target) => {
    if (!target) return false;
    const data = node.dataset || {};
    if (target.seriesKey && seriesKey(node) === target.seriesKey) return true;
    if (!target.seriesKey && target.series !== undefined && data.cfxSeries === String(target.series)) return true;
    if (target.point !== undefined && data.cfxPoint === String(target.point)) return true;
    if (target.label && (data.cfxLabel === target.label || data.cfxText === target.label || node.getAttribute('aria-label') === target.label)) return true;
    return false;
  };
  // Legend hover quickens the marker transition. A :has() rule restyled every marker on any inline style or
  // hidden write in the chart, so the chart carries the hovered legend item as an attribute instead.
  const bindLegendHover = root => {
    const hover = event => {
      const node = event.type === 'pointerover' ? event.target : event.relatedTarget;
      root.toggleAttribute('data-cfx-legend-hover', node instanceof Element && root.contains(node) && !!node.closest('[data-cfx-role="legend-item"]'));
    };
    listenChart(root, root, 'pointerover', hover); listenChart(root, root, 'pointerout', hover);
    ownChartWork(root, () => root.removeAttribute('data-cfx-legend-hover'));
  };
  const hoverStateNames = ['hovering', 'hover-label', 'hover-mode', 'hover-unit', 'flow-hover'];
  // Changing a root attribute restyles every mark that a rule keyed on it can match, even when the change is undone
  // in the same task. Crossing between a point and empty plot switches between series and shared hover and clears and
  // sets the hover state, so the rules that reach observations key on flags written once per task, from the settled
  // state: a dense scatter no longer restyles every point on each crossing.
  // The graphite look fades no observation on series hover and needs no unit to restore. Its root keeps neither flag,
  // so leaving the plot and coming back leaves every observation's style alone.
  const hoverFlags = root => {
    const data = root.dataset, prepared = root.hasAttribute('data-cfx-prepared-chart');
    const hovering = data.cfxHovering === 'true', discrete = !root.hasAttribute('data-cfx-hover-continuous'), mode = data.cfxHoverMode;
    const fades = hovering && discrete && data.cfxLook !== 'graphite';
    return {
      'data-cfx-hover-point-dim': discrete && mode === 'series' && data.cfxHoverUnit === 'point',
      'data-cfx-hover-series-dim': discrete && mode === 'series' && !prepared,
      'data-cfx-hover-root-branch': mode === 'root-branch',
      'data-cfx-hover-fade': fades && mode !== 'root-branch',
      'data-cfx-hover-series-unit': prepared && fades && data.cfxHoverUnit !== 'point',
      'data-cfx-hover-point-unit': prepared && hovering && discrete && data.cfxHoverUnit === 'point'
    };
  };
  const hoverFlagsPending = new WeakMap();
  const clearHoverFlags = root => {
    hoverFlagsPending.delete(root);
    Object.keys(hoverFlags(root)).forEach(name => root.removeAttribute(name));
    root.querySelectorAll('.cfx-hover-dim-unit').forEach(node => node.classList.remove('cfx-hover-dim-unit'));
  };
  const syncHoverFlags = (root) => {
    if (hoverFlagsPending.has(root)) return;
    const apply = () => {
      if (hoverFlagsPending.get(root) !== apply) return;
      hoverFlagsPending.delete(root);
      if (root.dataset.cfxHoverMode === 'series')
        root.querySelectorAll('[data-cfx-role="series"]:not(.cfx-hover-dim-unit),[data-cfx-role="legend-item"]:not(.cfx-hover-dim-unit)')
          .forEach(node => node.classList.add('cfx-hover-dim-unit'));
      Object.entries(hoverFlags(root)).forEach(([name, on]) => root.toggleAttribute(name, on));
    };
    hoverFlagsPending.set(root, apply);
    queueMicrotask(apply);
  };
  const settleHover = (root, names, all) => {
    if (all || root._cfxHoverPending) names.forEach(name => root.removeAttribute('data-cfx-' + name));
    delete root._cfxHoverPending;
    syncHoverFlags(root);
  };
  const clearHover = (root, emit, sync, preservePaint = false) => {
    delete root._cfxPeerHoverSource;
    clearRootBranchHighlight(root);
    root.removeAttribute('data-cfx-hover-key');
    root.removeAttribute('data-cfx-hover-continuous');
    // Hover handed to another target keeps the shared root state until applyHoverByTarget settles it:
    // removing and re-adding the same attributes restyles every mark of a dense chart.
    if (preservePaint) { root._cfxHoverPending = true; syncHoverFlags(root); }
    else settleHover(root, hoverStateNames, true);
    clearReveals(root, 'hover');
    clearReveals(root, 'crosshair');
    clearReveals(root, 'navigate');


    if (!preservePaint || root._cfxBranchHighlights) delete root._cfxHoverPaint;
    if (!preservePaint || root._cfxBranchHighlights)
      root.querySelectorAll('.cfx-hovered,.cfx-hover-related,.cfx-hover-column,.cfx-hover-series').forEach((node) => node.classList.remove('cfx-hovered', 'cfx-hover-related', 'cfx-hover-column', 'cfx-hover-series'));

    if (emit !== false || sync !== false) delete root._cfxCrosshairMode;
    if (emit !== false) emitHostEvent(root, 'cfxhoverclear', {});
    if (sync !== false) emitSync(root, { action: 'hover-clear' });
  };

  const clearUnavailableHover = (root, node) => {
    if (root.dataset.cfxHoverKey !== targetKey(targetIdentity(node))) return;
    clearHover(root, true, true);
    const crosshair = root.querySelector('.cfx-crosshair');
    if (crosshair) crosshair.hidden = true;
    uncoverCrosshairTicks(root);
  };
  // The guide goes with an unavailable readout in this frame rather than at the browser's next hover update under a still
  // pointer, which can come several frames later. A guide that reads another mark that is still painted stays.
  const dropUnavailableReadout = (root, node) => {
    clearUnavailableHover(root, node);
    const hoverKey = root.dataset.cfxHoverKey;
    const hovered = hoverKey && interactiveTargets(root).find(target => targetKey(targetIdentity(target)) === hoverKey);
    if (!hovered || hovered === node || !pointerTargetPaint(hovered)) hideCrosshair(root, root.querySelector('.cfx-crosshair'));
  };
  const pointLegendUnits = (root, target) => target.point !== undefined && chartNodes(root, '[data-cfx-role="legend-item"]').filter(item => item.hasAttribute('data-cfx-point'))
    .some((item) => target.seriesKey ? seriesKey(item) === target.seriesKey : (item.dataset || {}).cfxSeries === String(target.series));
  const legendItemUnit = (root, target) => {
    const reference = target.legendTargetKind ? { targetKind: target.legendTargetKind, targetId: target.legendTargetId }
      : target.targetKind === 'node' ? { targetKind: target.targetKind, targetId: target.targetId } : null;
    if (!reference) return null;
    const hasLegend = chartNodes(root, '[data-cfx-role="legend-item"]').some((node) => {
      const item = legendTarget(node);
      return item && item.targetKind === reference.targetKind && item.targetId === reference.targetId
        && (target.seriesKey ? seriesKey(node) === target.seriesKey : node.dataset.cfxSeries === String(target.series));
    });
    return hasLegend ? referencedTargetNode(root, { ...reference, seriesKey: target.seriesKey }) : null;
  };
  const inHoverUnit = (node, target, pointUnits, itemUnit) => {
    if (target.series === undefined && !target.seriesKey) return false;
    const data = node.dataset || {};
    const sameSeries = target.seriesKey ? seriesKey(node) === target.seriesKey : data.cfxSeries === String(target.series);
    if (sameSeries && pointUnits && target.groupIndex !== undefined && boxPlotGroup(node))
      return target.groupId !== undefined ? data.cfxGroupId === target.groupId : data.cfxGroupIndex === String(target.groupIndex);
    if (itemUnit) return sameSeries && (node.contains(itemUnit) || itemUnit.contains(node)
      || pointUnits && data.cfxPoint === String(target.point));
    return sameSeries && (!pointUnits || data.cfxPoint === String(target.point) || (data.cfxRole === 'series' && data.cfxPoint === undefined));
  };
  const hoverModeForTarget = (root, node, mode) => mode === 'shared' ? 'shared'
    : root._cfxBranchHighlights?.includes(node) ? 'root-branch' : 'series';

  const continuousHoverTarget = node => {
    const data = node?.dataset || {}, kind = (data.cfxKind || '').toLowerCase();
    return ['heatmap', 'hexbinheatmap', 'calendarheatmap', 'regionmap', 'map', 'tilemap', 'dottedmap'].includes(kind)
      || kind === 'treemap' && (data.cfxColorValue !== undefined || data.cfxColorMissing === 'true');
  };


  // Hover moving within one series keeps every node's series relation and series unit, so only nodes that match
  // either target by identity, point or label can change; the rest keep the classes the previous hover gave them.
  // A series unit marks no observation, so switching between series and shared hover repaints only the summaries.
  const repaintHoverChange = (previous, next, paint, nodes) => {
    if (!next || previous?.groups !== next.groups || previous.look !== next.look
      || previous.target.seriesKey !== next.target.seriesKey) return false;
    const changed = new Set(previous.mode === next.mode ? [] : next.groups.summary ||= nodes.filter(node => node.dataset.cfxPoint === undefined));
    for (const { targetKind, targetId, point, label } of [previous.target, next.target])
      [next.groups.identity.get(targetKind + '\n' + targetId), point !== undefined && next.groups.point.get(String(point)), label && next.groups.label.get(label)]
        .forEach(list => list && list.forEach(node => changed.add(node)));
    changed.forEach(paint);
    return true;
  };
  const applyHoverByTarget = (root, target, mode) => {
    if (!target) { clearHover(root, false, false); return false; }
    const previous = root._cfxHoverPaint;
    delete root._cfxHoverPaint;
    const nodes = chartTargets(root), groups = chartModel(root) && hoverGroups(root);
    const keyed = target => target.targetKind && target.targetId && target.annotationId === undefined;
    const hierarchyView = root._cfxStandaloneHierarchy?.overlay;
    // A target with a kind and id can only match nodes rendered with that identity.
    const localNode = (groups && keyed(target) ? groups.identity.get(target.targetKind + '\n' + target.targetId) || [] : nodes)
      .find((node) => matchesTargetIdentity(node, target) && (!hierarchyView || hierarchyView.contains(node)));
    if (!localNode && target.targetKind && target.targetId) { clearHover(root, false, false); return false; }

    const localTarget = localNode ? targetIdentity(localNode) : target;
    root.toggleAttribute('data-cfx-hover-continuous', continuousHoverTarget(localNode));
    if (localNode && (localNode.dataset.cfxKind || '').toLowerCase() === 'sankey') {
      const active = localNode.dataset, connections = nodes.filter(node => node.dataset.cfxSource === active.cfxNode || node.dataset.cfxTarget === active.cfxNode);
      const connectedIds = new Set(connections.flatMap(node => [node.dataset.cfxSource, node.dataset.cfxTarget]));
      if (active.cfxSource) { connectedIds.add(active.cfxSource); connectedIds.add(active.cfxTarget); }
      nodes.forEach(node => {
        const hovered = matchesTargetIdentity(node, localTarget);
        const related = connections.includes(node) || connectedIds.has(node.dataset.cfxNode);
        setNodeHovered(node, hovered, related && !hovered);
      });
      root.dataset.cfxHovering = 'true'; root.dataset.cfxFlowHover = 'true'; root.dataset.cfxHoverMode = 'flow';
      root.dataset.cfxHoverLabel = localTarget.label || '';
      settleHover(root, ['hover-unit']);
      return true;
    }
    const hoverMode = hoverModeForTarget(root, localNode, mode);
    if (hoverMode === 'root-branch') {
      const highlighted = applyRootBranchHighlight(root, localNode);
      settleHover(root, highlighted ? ['flow-hover'] : hoverStateNames);
      return highlighted;
    }
    const pointUnits = hoverMode === 'series' && pointLegendUnits(root, localTarget);
    const itemUnit = hoverMode === 'series' && (legendItemUnit(root, localTarget)
      || pointUnits && referencedTargetNode(root, { ...localTarget, targetKind: 'point' }));
    let matched = false;
    // The graphite look paints related series and legend items, but not the other observations of a hovered series.
    const graphite = root.dataset.cfxLook === 'graphite', point = String(localTarget.point);
    const paint = (node) => {
      const hovered = matchesTargetIdentity(node, localTarget), own = node.dataset.cfxPoint;
      const related = !hovered && targetRelated(node, localTarget);
      if (hovered || related) matched = true;
      setNodeHovered(node, hovered, related && !(graphite && own && own !== point && node.dataset.cfxRole !== 'legend-item'));
      node.classList.toggle('cfx-hover-series', hoverMode === 'series' && (pointUnits || itemUnit || node.dataset.cfxPoint === undefined)
        && inHoverUnit(node, localTarget, pointUnits, itemUnit));
      if (graphite) node.classList.toggle('cfx-hover-column', own === point);
    };
    const snapshot = groups && !hierarchyView && !pointUnits && !itemUnit && keyed(localTarget) && localTarget.seriesKey
      && { groups, mode: hoverMode, look: root.dataset.cfxLook, target: localTarget };
    if (!repaintHoverChange(previous, snapshot, paint, nodes)) nodes.forEach(paint);
    if (snapshot) root._cfxHoverPaint = snapshot;
    if (matched) {
      root.dataset.cfxHovering = 'true';
      root.dataset.cfxHoverMode = hoverMode;
      root.dataset.cfxHoverUnit = pointUnits ? 'point' : 'series';
      root.dataset.cfxHoverLabel = localTarget.label || localTarget.role || localTarget.id || '';
    }
    settleHover(root, matched ? ['flow-hover'] : hoverStateNames);
    return matched;
  };
  const clearFocusTrail = (root) => {
    root._cfxFocusTrail = [];
    root.removeAttribute('data-cfx-trail-count');
    root.querySelectorAll('.cfx-trail').forEach((node) => {
      node.classList.remove('cfx-trail');
      delete node.dataset.cfxTrailIndex;
    });
  };
  const applyFocusTrail = (root, trail) => {
    const incoming = (trail || []).slice(0, 5), nodes = interactiveTargets(root);
    const targets = incoming.filter(target => nodes.some(node => matchesTargetIdentity(node, target)));
    if (incoming.length && !targets.length) return root._cfxFocusTrail || [];
    clearFocusTrail(root);
    if (!targets.length || !hasFeature(root, 'FocusTrail')) return [];
    root._cfxFocusTrail = targets;
    root.dataset.cfxTrailCount = String(targets.length);
    targets.forEach((target, index) => {
      nodes.forEach((node) => {
        if (!matchesTargetIdentity(node, target)) return;
        node.classList.add('cfx-trail');
        node.dataset.cfxTrailIndex = String(index + 1);
      });
    });
    return targets;
  };
  const recordFocusTrail = (root, target, emit, sync) => {
    if (!target || !hasFeature(root, 'FocusTrail')) return [];
    const key = targetKey(target);
    if (!key) return [];
    const existing = root._cfxFocusTrail || [];
    const trail = [target, ...existing.filter((item) => targetKey(item) !== key)].slice(0, 5);
    applyFocusTrail(root, trail);
    if (emit !== false) emitHostEvent(root, 'cfxtrail', { target, trail, count: trail.length });
    if (sync !== false) emitSync(root, { action: 'trail', target, trail, count: trail.length });
    return trail;
  };
  const applySelectionByLabel = (root, label, selected) => {
    if (!label) return;
    let nodes = dataTargets(root).filter(node => text(node) === label);
    if (selected && root.dataset.cfxSelectionMode === 'single' && nodes.length) { clearSelections(root); nodes = nodes.slice(0, 1); }
    nodes.forEach(node => setNodeSelected(node, selected));
    syncResetControl(root);
  };
  const matchesTargetIdentity = (node, target) => {
    if (!target) return false;
    if (target.seriesKey && seriesKey(node) !== target.seriesKey) return false;
    const data = node.dataset || {};
    if (target.annotationId !== undefined) return renderedTargetKind(node) === 'annotation'
      && node._cfxAnnotationId === target.annotationId && (!target.targetKind || target.targetKind === 'annotation')
      && (!target.targetId || renderedTargetId(node, 'annotation') === target.targetId);
    if (target.targetKind && target.targetId) return renderedTargetKind(node) === target.targetKind && renderedTargetId(node, target.targetKind) === target.targetId;
    if (target.observationId !== undefined && !target.targetId) {
      if (!target.seriesKey || data.cfxSeriesScope !== 'shared' || target.targetKind && renderedTargetKind(node) !== target.targetKind) return false;
      return data.cfxObservationId === target.observationId || contributorObservationIds(node)?.includes(target.observationId) === true;
    }
    if (target.id) return node.id === target.id || data.cfxId === target.id;
    if (target.seriesKey) {
      if (target.point !== undefined) return data.cfxPoint === String(target.point);
      return !target.role || data.cfxRole === target.role;
    }
    if (target.series !== undefined && target.point !== undefined && data.cfxSeries === String(target.series) && data.cfxPoint === String(target.point)) return true;
    if (target.series !== undefined && target.point === undefined && data.cfxSeries === String(target.series) && target.role && data.cfxRole === target.role) return true;
    if (target.role && data.cfxRole === target.role && target.label && (data.cfxLabel === target.label || data.cfxText === target.label || node.getAttribute('aria-label') === target.label)) return true;
    if (target.role && data.cfxRole === target.role && target.value && (data.cfxValue === target.value || data.cfxY === target.value || data.cfxEnd === target.value)) return true;
    return false;
  };
  const applySelectionByTarget = (root, target, selected) => {
    if (!target) return false;
    let nodes = dataTargets(root).filter(node => (!target.seriesKey || seriesKey(node) === target.seriesKey) && matchesTargetIdentity(node, target));
    if (selected && root.dataset.cfxSelectionMode === 'single' && nodes.length) { clearSelections(root); nodes = nodes.slice(0, 1); }
    nodes.forEach(node => setNodeSelected(node, selected));
    syncResetControl(root);
    return nodes.length > 0;
  };
  const clearSelections = (root) => {
    root.querySelectorAll('.cfx-selected').forEach((node) => {
      node.classList.remove('cfx-selected');
      node.removeAttribute('aria-selected');
    });
    syncSelectionAppearance(root);
    renderCompare(root);
    syncResetControl(root);
  };
  const publishResetSelection = (root, previousSelection) => {
    if (previousSelection) publishSelectionChange(root, 'reset');
    publishCompare(root, false);

    emitSync(root, { action: 'compare', count: 0, targets: [] });
  };
  const selectionTargetBatch = root => {
    const nodes = dataTargets(root), identities = new Map();
    for (const node of nodes) {
      const kind = renderedTargetKind(node), key = JSON.stringify([kind, renderedTargetId(node, kind)]);
      const matches = identities.get(key) || [];
      matches.push(node); identities.set(key, matches);
    }
    return { nodes, resolve: target => {
      if (!target) return [];
      const candidates = target.annotationId === undefined && target.targetKind && target.targetId
        ? identities.get(JSON.stringify([target.targetKind, target.targetId])) || [] : nodes.filter(node => matchesTargetIdentity(node, target));
      return target.seriesKey ? candidates.filter(node => seriesKey(node) === target.seriesKey) : candidates;
    } };
  };
  const applySelectionSetByTargets = (root, targets, replace) => {
    const single = root.dataset.cfxSelectionMode === 'single';
    const batch = selectionTargetBatch(root);
    if (replace !== false || single) clearSelections(root);
    let count = 0;
    for (const target of targets || []) {
      const matches = batch.resolve(target);
      if (matches.length) {
        (single ? matches.slice(0, 1) : matches).forEach(node => setNodeSelected(node, true));
        count++;
      }
      if (single && count) break;
    }
    syncResetControl(root);
    return count;
  };
  const reconcileSourceSelection = (root, previous, targets) => {


    const batch = selectionTargetBatch(root), before = new Set(), after = new Set();
    for (const target of previous) batch.resolve(target).forEach(node => before.add(node));
    for (const target of targets) {
      const matches = batch.resolve(target);
      if (root.dataset.cfxSelectionMode === 'single' && matches.length) {
        clearSelections(root); after.add(matches[0]); break;
      }
      matches.forEach(node => after.add(node));
    }
    for (const node of before) if (!after.has(node) && node.classList.contains('cfx-selected')) setNodeSelected(node, false);
    for (const node of after) setNodeSelected(node, true);
    syncResetControl(root);
  };
  const nodeCenterInRect = (node, rect) => {
    const box = node.getBoundingClientRect();
    if (!box.width && !box.height) return null;
    const x = box.left + box.width / 2;
    const y = box.top + box.height / 2;
    if (x < rect.left || x > rect.right || y < rect.top || y > rect.bottom) return null;
    return { x, y };
  };
  const brushPointInRange = (root, node, rect, selection) => {
    const projection = root._cfxDataProjection;
    if (!projection || !selection?.range) return null;
    const target = targetIdentity(node), data = node.dataset;


    if (target.targetKind !== 'point' || target.x === undefined || target.range) return null;
    if (!keyboardTargetAvailable(node)) return false;
    const box = node.getBoundingClientRect(), x = box.left + box.width / 2, y = box.top + box.height / 2;
    const categoryDirection = projection.horizontal ? 'y' : 'x', valueDirection = projection.horizontal ? 'x' : 'y';
    const inside = direction => direction === 'x' ? x >= rect.left && x <= rect.right : y >= rect.top && y <= rect.bottom;
    const categoryRange = selection.range[categoryDirection];
    if (categoryRange ? !overlapsRange({ x: target.x }, categoryRange)
      : root.dataset.cfxBrushAxis !== 'x' && !inside(categoryDirection)) return false;
    const valueRange = selection.range[valueDirection], valueAxis = projection[valueDirection];
    const scalar = tooltipNumber(data.cfxY) && data.cfxStart === undefined && data.cfxMedian === undefined && data.cfxOpen === undefined;
    if (!valueRange) return root.dataset.cfxBrushAxis === 'x' || inside(valueDirection);
    if (!scalar) return inside(valueDirection);
    const time = valueAxis.scale === 'time' && valueAxis.minimum >= 0;
    const value = time && data.cfxValueInstant !== undefined ? data.cfxValueInstant : dataValue(data.cfxStackEnd ?? data.cfxY, time);
    return overlapsRange({ x: value }, valueRange);
  };
  const selectTargetsInBox = (root, rect, append, selection) => {
    if (!hasFeature(root, 'Selection')) return [];
    const single = root.dataset.cfxSelectionMode === 'single';
    let candidates = dataTargets(root).filter(node => !node.closest('[data-cfx-role="legend-item"]')
      && (brushPointInRange(root, node, rect, selection) ?? !!nodeCenterInRect(node, rect)));
    if (single) candidates = candidates.slice(0, 1);
    if (!append || single && candidates.length) clearSelections(root);
    const targets = [];
    candidates.forEach((node) => {
      setNodeSelected(node, true);
      targets.push(targetIdentity(node));
    });
    syncResetControl(root);
    syncSelectionAppearance(root);
    return targets;
  };
  const applySync = (root, detail) => {
    if (!detail || detail.chartId === root.dataset.cfxChartId) return;
    settleChartUpdateMotion(root);
    if (['hover', 'crosshair', 'navigate'].includes(detail.action)
      && !interactiveTargets(root).some(node => matchesTargetIdentity(node, detail.target))) {

      if (root._cfxPeerHoverSource !== undefined && root._cfxPeerHoverSource === detail.chartId) clearHover(root, false, false);
      return;
    }
    if (detail.action === 'viewport' && detail.polarViewport && polarViewportConnected(root)) {
      const projection = capturedPolarProjection(root), source = detail.polarViewport;
      const viewport = Object.fromEntries(polarAxisNames.filter(name => polarAxisAvailable(root, name)
        && (name === 'angle' ? validPolarAngle(source[name]) : validSourceAxisWindow(source[name], projection[name])))
        .map(name => [name, source[name]]));
      requestNativePolarWindow(root, viewport, false);
    }
    else if (detail.action === 'viewport' && (detail.viewport || detail.xWindow || detail.yWindow) && (cartesianViewportConnected(root) || standaloneViewport(root))) {

      const viewport = linkedViewport(root, detail.viewport || { x: detail.xWindow, y: detail.yWindow }, detail.axes);
      if (standaloneViewport(root)) requestStandaloneWindow(root, viewport, false, undefined, false);
      else requestNativeCartesianWindow(root, viewport, false);
    }
    else if (detail.action === 'viewport' && detail.xWindow && connectedXViewport(root)) requestNativeXWindow(root, linkedViewport(root, { x: detail.xWindow }, detail.axes).x, false);
    else if (detail.action === 'viewport' && detail.state && !connectedXViewport(root)) applyViewport(root, detail.state);
    else if (detail.action === 'brush') {
      if (detail.clear) clearBrush(root);
      else { root.dataset.cfxBrush = detail.bounds || ''; syncResetControl(root); }
    }
    else if (detail.action === 'highlight') applyHostHighlight(root, detail.state || null);
    else if (detail.action === 'selection') {
      if (!applySelectionByTarget(root, detail.target, detail.selected === true) && !(detail.target && (detail.target.id || detail.target.targetId))) applySelectionByLabel(root, detail.label || '', detail.selected === true);
      renderCompare(root);
      syncSelectionAppearance(root);
    } else if (detail.action === 'lasso') {
      if (Array.isArray(detail.previousTargets)) reconcileSourceSelection(root, detail.previousTargets, detail.targets || []);
      else applySelectionSetByTargets(root, detail.targets || [], detail.replace !== false);
      renderCompare(root);
      syncSelectionAppearance(root);
    } else if (detail.action === 'compare') {
      if (Array.isArray(detail.previousTargets)) reconcileSourceSelection(root, detail.previousTargets, detail.targets || []);
      else applySelectionSetByTargets(root, detail.targets || [], true);
      renderCompare(root);
      syncSelectionAppearance(root);
    }
    else if (detail.action === 'hover') {
      clearHover(root, false, false, true);
      if (applyHoverByTarget(root, detail.target)) root._cfxPeerHoverSource = detail.chartId;
      revealTargets(root, [detail.target], false, false, detail.source || 'hover');
    } else if (detail.action === 'hover-clear') {

      if (root._cfxPeerHoverSource !== undefined && root._cfxPeerHoverSource === detail.chartId) clearHover(root, false, false);
    }
    else if (detail.action === 'crosshair' || detail.action === 'navigate') {
      clearHover(root, false, false, true);
      if (applyHoverByTarget(root, detail.target, detail.action === 'crosshair' ? detail.mode || 'shared' : 'series')) root._cfxPeerHoverSource = detail.chartId;
      revealTargets(root, [detail.target], false, false, detail.action);
    }
    else if (detail.action === 'trail') applyFocusTrail(root, detail.trail || []);
    else if (detail.action === 'reveal') revealTargets(root, detail.targets || [], false, false, detail.source || '');
    else if (detail.action === 'reveal-clear') clearReveals(root, detail.source || '');
    else if (detail.action === 'state') {
      const state = detail.state, linked = state?.nativeViewport && detail.axes && (cartesianViewportConnected(root) || standaloneViewport(root))
        && linkedViewport(root, state.nativeViewport, detail.axes, true);
      // With no window left for this chart its own view stays, and the rest of the bookmark still applies.
      const kept = linked && !cartesianAxisNames.some(name => linked[name]);
      applyInteractionState(root, linked ? { ...state, nativeViewport: kept ? null : linked } : state, false, false, kept);
    }
    else if (detail.action === 'series') {
      const target = resolveSeriesTarget(root, detail.target);
      if (target) setSeriesMuted(root, target, detail.muted === true);
    }
    else if (detail.action === 'series-focus') {
      const target = resolveSeriesTarget(root, detail.target);
      if (target) setSeriesIsolation(root, target, detail.isolated === true);
    }
    else if (detail.action === 'scenario') setScenario(root, detail.scenarioId || '', false, false);
    else if (detail.action === 'scenario-step') {
      if (detail.scenarioId && root.dataset.cfxActiveScenario !== detail.scenarioId) setScenario(root, detail.scenarioId, false, false);
      setScenarioStep(root, detail.index, false, false);
    }
  };
