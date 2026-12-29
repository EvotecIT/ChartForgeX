  // Searching a dense drawing for a layer that is usually absent costs more than the rest of a hover.
  const revealLayerNode = root => chartNodes(root, '[data-cfx-reveal-layer]')[0];
  const revealLayer = (root) => {
    let layer = revealLayerNode(root);
    if (layer) return layer;
    const stage = root.querySelector('.cfx-stage');
    if (!stage) return null;
    layer = document.createElement('div');
    layer.className = 'cfx-reveal-layer';
    layer.dataset.cfxRevealLayer = 'true';
    layer.setAttribute('aria-live', 'polite');
    layer.hidden = true;
    stage.appendChild(layer);
    return layer;
  };
  const clearReveals = (root, source) => {
    if (source && root.dataset.cfxRevealSource && root.dataset.cfxRevealSource !== source) return;
    const layer = revealLayerNode(root);
    if (layer) {
      layer.replaceChildren();
      layer.hidden = true;
    }
    root.removeAttribute('data-cfx-reveal-count');
    root.removeAttribute('data-cfx-reveal-source');
  };
  const revealText = (node, target) => {
    const data = node.dataset || {};
    if (data.cfxLabel || data.cfxText) return data.cfxLabel || data.cfxText;
    if (target && target.label) return target.label;
    if (data.cfxSeries !== undefined && data.cfxPoint === undefined) return seriesLabel(node);
    if (data.cfxPoint !== undefined) return text(node);
    return text(node) || (target ? target.role || target.id : '') || 'Target';
  };
  const revealNodes = (root, nodes, emit, sync, source) => {
    if (!hasFeature(root, 'RevealLabels')) return [];
    const layer = revealLayer(root);
    const stage = root.querySelector('.cfx-stage');
    if (!layer || !stage) return [];
    const stageRect = stage.getBoundingClientRect();
    const shown = [];
    const seen = new Set();
    const placed = [];
    const overlaps = (candidate) => placed.some((item) => candidate.left < item.right + 6 && candidate.right + 6 > item.left && candidate.top < item.bottom + 6 && candidate.bottom + 6 > item.top);
    layer.replaceChildren();
    layer.hidden = false;
    (nodes || []).forEach((node) => {
      if (!node || isPassiveTarget(node) || !stage.contains(node) || node.closest('[data-cfx-role="legend-item"]')) return;
      const target = targetIdentity(node);
      const labelText = revealText(node, target);
      const key = [labelText, target.series ?? '', target.point ?? '', target.value || ''].join('|');
      if (!key || seen.has(key) || shown.length >= 6) return;
      const rect = node.getBoundingClientRect();
      if (!rect.width && !rect.height) return;
      seen.add(key);
      const label = document.createElement('span');
      label.className = 'cfx-reveal-label';
      label.textContent = labelText;
      label.dataset.cfxRevealIndex = String(shown.length + 1);
      label.title = label.textContent;
      label.style.left = (rect.left + rect.width / 2 - stageRect.left) + 'px';
      label.style.top = (rect.top - stageRect.top) + 'px';
      layer.appendChild(label);
      const halfWidth = label.offsetWidth / 2;
      const maxX = Math.max(8 + halfWidth, stageRect.width - halfWidth - 8);
      const maxY = Math.max(0, stageRect.height - label.offsetHeight - 8);
      const centerX = clamp(rect.left + rect.width / 2 - stageRect.left, 8 + halfWidth, maxX);
      const preferredTop = clamp(rect.top - stageRect.top - label.offsetHeight - 8, 8, maxY);
      const belowTop = clamp(rect.bottom - stageRect.top + 8, 8, maxY);
      const candidates = [preferredTop, belowTop];
      for (let offset = 1; offset <= 6; offset++) {
        candidates.push(clamp(preferredTop - offset * (label.offsetHeight + 6), 8, maxY));
        candidates.push(clamp(belowTop + offset * (label.offsetHeight + 6), 8, maxY));
      }
      let top = candidates.find((candidateTop) => !overlaps({ left: centerX - halfWidth, right: centerX + halfWidth, top: candidateTop, bottom: candidateTop + label.offsetHeight }));
      if (top === undefined) {
        label.remove();
        return;
      }
      label.style.left = centerX + 'px';
      label.style.top = top + 'px';
      // The live region reads its text in DOM order; separate readouts for screen readers without changing the paint.
      if (shown.length) {
        const separator = document.createElement('span');
        separator.textContent = '; ';
        separator.style.cssText = 'position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0);white-space:nowrap';
        layer.insertBefore(separator, label);
      }
      placed.push({ left: centerX - halfWidth, right: centerX + halfWidth, top, bottom: top + label.offsetHeight });
      shown.push(target);
    });
    if (!shown.length) {
      clearReveals(root);
      return [];
    }
    root.dataset.cfxRevealCount = String(shown.length);
    if (source) root.dataset.cfxRevealSource = source;
    else root.removeAttribute('data-cfx-reveal-source');
    if (emit !== false) emitHostEvent(root, 'cfxreveal', { target: shown[0], targets: shown, count: shown.length, source: source || '' });
    if (sync !== false) emitSync(root, { action: 'reveal', target: shown[0], targets: shown, count: shown.length, source: source || '' });
    return shown;
  };
  const revealTargets = (root, targets, emit, sync, source) => {
    if (!targets || !targets.length) return [];
    const nodes = [];
    const seen = new Set();
    targets.forEach((target) => {
      interactiveTargets(root).forEach((node) => {
        if (!matchesTargetIdentity(node, target)) return;
        const key = targetKey(targetIdentity(node));
        if (!key || seen.has(key)) return;
        seen.add(key);
        nodes.push(node);
      });
    });
    if (!nodes.length) return [];
    return revealNodes(root, nodes, emit, sync, source);
  };
  const setHover = (root, node, emit, sync, mode) => {
    const target = targetIdentity(node);
    clearHover(root, false, false, true);
    applyHoverByTarget(root, target, mode);
    root.dataset.cfxHoverKey = targetKey(target);
    recordFocusTrail(root, target, emit, sync);
    revealNodes(root, [node], emit, sync, 'hover');
    if (emit !== false || sync !== false) delete root._cfxCrosshairMode;
    if (emit !== false) emitHostEvent(root, 'cfxhover', { label: text(node), target });
    if (sync !== false) emitSync(root, { action: 'hover', label: text(node), target });
  };
  // A host may stop painting the guide's mark under a still pointer, and the browser recomputes hover only after a
  // layout, so no boundary event may come to settle the guide. The guide watches its own mark rather than relying on a
  // shown tooltip to notice, and goes with the mark in the same task as the change.
  const watchCrosshairMark = (root, node, event) => {
    if (typeof MutationObserver === 'undefined') return;
    let watch = root._cfxCrosshairWatch;
    if (!watch) {
      watch = root._cfxCrosshairWatch = { node: null, event: null, observer: new MutationObserver(records => {
        const { node } = watch;
        if (!node || !records.some(record => !node.isConnected || record.target.contains(node) || node.contains(record.target))) return;
        if (node.isConnected && root.contains(node) && tooltipReadoutAvailable(node, watch.event)) return;
        clearUnavailableHover(root, node);
        hideCrosshair(root, root.querySelector('.cfx-crosshair'));
      }) };
      ownChartWork(root, () => { watch.observer.disconnect(); delete root._cfxCrosshairWatch; });
    }
    if (!watch.node) watch.observer.observe(root, { subtree: true, childList: true, attributes: true, attributeFilter: paintAvailabilityAttributes });
    watch.node = node; watch.event = event;
  };
  const hideCrosshair = (root, crosshair) => {
    const watch = root._cfxCrosshairWatch;
    if (watch?.node) { watch.observer.disconnect(); watch.node = watch.event = null; }
    if (crosshair) crosshair.hidden = true;
    uncoverCrosshairTicks(root);
    root.removeAttribute('data-cfx-crosshair');
    delete root._cfxCrosshairMode;
  };

  const usesPolarCoordinates = (node) => !!node.closest('[data-cfx-coordinate-system="polar"]');
  const usesCartesianCoordinates = (node) => node.closest('[data-cfx-coordinate-system]')?.dataset.cfxCoordinateSystem === 'cartesian';
  const inferredPlotSurfaceRoles = new Set(['background', 'frame-card', 'frame-card-shadow', 'content-surface',
    'grid-x', 'grid-y', 'axis-x', 'axis-y', 'axis-secondary-y']);

  const categoricalPointerKind = node => ['line', 'stepline', 'area', 'steparea', 'stackedarea', 'bar', 'horizontalbar'].includes((node.dataset.cfxKind || '').toLowerCase());
  const eventCoarsePointer = root => root.ownerDocument.defaultView.matchMedia?.('(pointer: coarse)').matches === true;
  const radarPointerPoint = (root, event, styles) => {
    const spoke = chartNodes(root, '[data-cfx-role="radar-spoke"]')[0], matrix = spoke && svgScreenMatrix(spoke);
    if (!matrix) return null;
    const center = new DOMPoint(Number(spoke.getAttribute('x1')), Number(spoke.getAttribute('y1'))).matrixTransform(matrix);
    const edge = new DOMPoint(Number(spoke.getAttribute('x2')), Number(spoke.getAttribute('y2'))).matrixTransform(matrix);
    if (Math.hypot(event.clientX - center.x, event.clientY - center.y) > Math.hypot(edge.x - center.x, edge.y - center.y) + 12) return null;
    const angle = Math.atan2(event.clientY - center.y, event.clientX - center.x);
    const tip = root.querySelector('.cfx-tooltip');
    const points = Array.from(root.querySelectorAll('[data-cfx-role="radar-point-source"][data-cfx-angle]'))
      .filter(node => isInteractiveTarget(node) && pointerTargetPaint(node, styles) && tooltipSourceInView({ node, tip: tip || node })).map(node => {
        const box = node.getBoundingClientRect(), x = box.left + box.width / 2, y = box.top + box.height / 2;
        const theta = Math.atan2(y - center.y, x - center.x);
        return { node, x, y, distance: Math.hypot(x - event.clientX, y - event.clientY),
          rank: Math.abs(Math.atan2(Math.sin(theta - angle), Math.cos(theta - angle))), exact: true };
      });
    return points.sort((a, b) => a.rank - b.rank || a.distance - b.distance)[0] || null;
  };

  const pointerCandidates = (root, event, searchNearest, nativeTarget = event.target, withinSeries = null) => {
    const stage = root.querySelector('.cfx-stage');
    if (!stage) return null;
    const stageRect = stage.getBoundingClientRect();
    if (event.clientX < stageRect.left || event.clientX > stageRect.right || event.clientY < stageRect.top || event.clientY > stageRect.bottom) return null;
    const styles = new Map();
    const caption = pointLabelTarget(root, nativeTarget);
    let hit = caption || (nativeTarget instanceof Element ? nativeTarget.closest(targetSelector) : null);


    while (hit && root.contains(hit) && !isInteractiveTarget(hit)) {
      if (hit.dataset.cfxRole === 'legend-entry-omitted') { hit = null; break; }
      hit = hit.parentElement && hit.parentElement.closest(targetSelector);
    }
    let native = null, enlarged = false;
    const svg = stage.querySelector('svg');
    const plotSurface = nativeTarget === stage || nativeTarget === svg || nativeTarget instanceof SVGElement
      && svg?.contains(nativeTarget) && !nativeTarget.closest('foreignObject')
      && (isPassiveTarget(nativeTarget) || inferredPlotSurfaceRoles.has(nativeTarget.dataset.cfxRole));
    const radar = chartNodes(root, '[data-cfx-role="radar-spoke"]')[0];
    if (radar && !caption && (hit || plotSurface) && !hit?.closest('[data-cfx-role="legend-item"]') && nativeTarget instanceof SVGElement) {
      const point = radarPointerPoint(root, event, styles);
      if (point) return { native: point, observation: point };
    }
    // A painted bar owns its interior even when a line or a generous point hit
    // area sits above it in the SVG paint order.
    const points = modelled(root, 'points', () => Array.from(root.querySelectorAll('[data-cfx-point]')));
    const bar = modelled(root, 'bars', () => points.filter(node => ['bar', 'horizontalbar'].includes((node.dataset.cfxKind || '').toLowerCase()))).find(node => {
      if (!pointerTargetPaint(node, styles)) return false;
      const box = node.querySelector('[data-cfx-role="bar"],[data-cfx-role="horizontal-bar"]')?.getBoundingClientRect() || nativeRegionScreenBox(node) || node.getBoundingClientRect();
      return event.clientX >= box.left && event.clientX <= box.right && event.clientY >= box.top && event.clientY <= box.bottom;
    });
    if (bar && (hit || plotSurface) && !hit?.closest('[data-cfx-role="legend-item"]')) {
      const box = bar.querySelector('[data-cfx-role="bar"],[data-cfx-role="horizontal-bar"]')?.getBoundingClientRect() || nativeRegionScreenBox(bar) || bar.getBoundingClientRect();
      native = { node: bar, x: (box.left + box.right) / 2, y: (box.top + box.bottom) / 2, distance: 0, exact: true };
      return { native, observation: native };
    }
    if (hit && root.contains(hit) && pointerTargetPaint(hit, styles)) {
      const box = hit.getBoundingClientRect();
      const summary = renderedTargetKind(hit) === 'series' && !hit.hasAttribute('data-cfx-point') && !hit.hasAttribute('data-cfx-value');
      native = { node: hit, x: usesPolarCoordinates(hit) || summary ? event.clientX : box.left + box.width / 2,
        y: usesPolarCoordinates(hit) || summary ? event.clientY : box.top + box.height / 2, distance: 0, exact: true, summary };
      enlarged = nativeTarget instanceof Element && nativeTarget.closest('[data-cfx-browser-hit-area]') && hit.hasAttribute('data-cfx-point') && usesCartesianCoordinates(hit);
      if (!summary && !enlarged) return { native, observation: hit.hasAttribute('data-cfx-point') && usesCartesianCoordinates(hit) ? native : null };
    }


    if (!searchNearest && !enlarged || !native && !plotSurface) return { native, observation: null };
    return { native, observation: nearestPlace(root, chartPlaces(root, svg, root._cfxDataProjection?.horizontal ? 'y' : 'x'), event, enlarged, withinSeries, styles) };
  };
  const pointerActivationTarget = (root, node, event) => {
    if (event instanceof MouseEvent && event.detail > 0 && isDataTarget(node)) {
      const candidates = pointerCandidates(root, event, true, event.target);
      const acquired = candidates?.observation?.exact ? candidates.observation : acquiredTooltipPoint(root, candidates);
      if (acquired && isDataTarget(acquired.node)) return acquired.node;
    }
    if (isDataTarget(node) || renderedTargetKind(node) !== 'series' || !usesCartesianCoordinates(node)
      || !(event instanceof MouseEvent) || event.detail <= 0) return node;


    const series = seriesTarget(node), candidates = pointerCandidates(root, event, true, event.target, series);
    const fill = event.target instanceof Element ? event.target.closest('[data-cfx-role]') : null;
    return candidates?.native?.summary && matchesLocalSeriesTarget(candidates.native.node, series)
      && candidates.observation && isDataTarget(candidates.observation.node)
      && fill && cartesianFillObservation(fill, candidates.observation.node) ? candidates.observation.node : node;
  };
  const tooltipAcquiresPoint = (root, point) => {
    if (!point || !hasFeature(root, 'Tooltips')) return false;
    if (point.exact) return true;
    const range = root.dataset.cfxTooltipRange || 'distance';
    return range === 'nearest' || (range === 'distance' || range === 'auto') && (point.category ? point.rank : point.distance) <= Math.max(
      eventCoarsePointer(root) ? 24 : 0, Number(root.dataset.cfxTooltipDistance ?? 120));
  };
  const acquiredTooltipPoint = (root, candidates) => candidates && (tooltipAcquiresPoint(root, candidates.observation)
    ? candidates.observation : tooltipAcquiresPoint(root, candidates.native) ? candidates.native : null);
  // A bar reads at the end that carries its value, not at its middle: the end away from its baseline, a stacked
  // segment's own outer end, a waterfall step's running level, the start a range bar's value pill names, and a
  // lollipop's marker, or its stem where markers are off.
  const barValueEnd = (root, { node }) => {
    const data = node.dataset, kind = (data.cfxKind || '').toLowerCase(), range = kind === 'rangebar';
    if (!range && !['bar', 'horizontalbar', 'waterfall', 'lollipop'].includes(kind)) return null;
    // A bar still growing in would leave the guide where its end was at that moment.
    for (const motion of node.getAnimations?.() || []) if (motion.id === 'cfx-enter') motion.finish();
    const horizontal = root._cfxDataProjection?.horizontal, dot = node.querySelector('[data-cfx-role="lollipop-marker"]')?.getBoundingClientRect();
    if (dot) return horizontal ? { x: dot.left + dot.width / 2 } : { y: dot.top + dot.height / 2 };
    const box = node.querySelector('[data-cfx-role="lollipop-stem"]')?.getBoundingClientRect() || nativeRegionScreenBox(node) || node.getBoundingClientRect();
    const base = Number(data.cfxStart ?? data.cfxBase ?? 0), rises = Number(data.cfxEnd ?? data.cfxStackEnd ?? data.cfxValue ?? data.cfxY) >= base;
    const high = (rises !== range) !== !!tooltipMetadata(node).series?.[Number(data.cfxSeries)]?.reversed;
    return horizontal ? { x: high ? box.right : box.left } : { y: high ? box.top : box.bottom };
  };
  const showCrosshair = (root, crosshair, point, event, nativeTarget = event.target) => {
    if (!crosshair || !point) return;
    const stage = root.querySelector('.cfx-stage');
    if (!stage) return;
    const bounds = visibleCartesianPlot(root, stage), end = barValueEnd(root, point), local = stagePoint(stage, { x: point.x, y: point.y, ...end });
    // A zoomed window can cut a bar short of its value; the guide then waits at the plot edge the bar runs through.
    if (bounds && end) {
      if (end.x !== undefined) local.x = clamp(local.x, bounds.left, bounds.left + bounds.width);
      else local.y = clamp(local.y, bounds.top, bounds.top + bounds.height);
      // It can cut through the bar's width as well; the part that is still shown keeps the guide, at the edge beside it.
      const box = point.node.getBoundingClientRect(), from = stagePoint(stage, { x: box.left, y: box.top }), to = stagePoint(stage, { x: box.right, y: box.bottom });
      if (from.x < bounds.left + bounds.width && to.x > bounds.left && from.y < bounds.top + bounds.height && to.y > bounds.top) {
        local.x = clamp(local.x, bounds.left, bounds.left + bounds.width); local.y = clamp(local.y, bounds.top, bounds.top + bounds.height);
      }
    }
    if (!bounds || !Number.isFinite(local.x) || !Number.isFinite(local.y)
      || local.x < bounds.left - bounds.precisionX || local.x > bounds.left + bounds.width + bounds.precisionX
      || local.y < bounds.top - bounds.precisionY || local.y > bounds.top + bounds.height + bounds.precisionY) {
      hideCrosshair(root, crosshair);
      return;
    }
    crosshair.style.left = bounds.left + 'px';
    crosshair.style.top = bounds.top + 'px';
    crosshair.style.width = bounds.width + 'px';
    crosshair.style.height = bounds.height + 'px';

    const x = clamp(local.x - bounds.left, 0, bounds.width), y = clamp(local.y - bounds.top, 0, bounds.height);
    crosshair.style.setProperty('--cfx-crosshair-x', x + 'px');
    crosshair.style.setProperty('--cfx-crosshair-y', y + 'px');
    delete crosshair.dataset.cfxCrosshairShape;
    crosshair.hidden = false;
    watchCrosshairMark(root, point.node, event);
    const label = crosshair.querySelector('[data-cfx-crosshair-label]');
    if (label) label.hidden = true;
    paintCrosshairAxisLabels(root, crosshair, point.node, x, y, bounds, bounds.left - stage.scrollLeft);
    announceCrosshair(root, point.node, event, crosshairHoverMode(event, point.node, nativeTarget));
  };
  const announceCrosshair = (root, node, event, mode) => {
    const target = targetIdentity(node), key = targetKey(target);
    const changed = root.dataset.cfxCrosshair !== key || root._cfxCrosshairMode !== mode;
    root.dataset.cfxCrosshair = key;
    root._cfxCrosshairMode = mode;
    if (changed) {
      emitHostEvent(root, 'cfxcrosshair', { label: text(node), target, x: event.clientX, y: event.clientY });
      emitSync(root, { action: 'crosshair', label: text(node), target, mode });
    }
  };


  // Keyboard focus guides to the focused observation with the pointer's axis-edge or polar values.
  const showFocusCrosshair = (root, crosshair, node) => {
    const polar = polarGuideTarget(node);
    if (!hasFeature(root, 'Crosshair') || !polar && (!node.hasAttribute('data-cfx-point') || !usesCartesianCoordinates(node))) {
      hideCrosshair(root, crosshair); return;
    }
    const box = node.getBoundingClientRect(), x = box.left + box.width / 2, y = box.top + box.height / 2, event = { clientX: x, clientY: y, target: node };
    if (polar) showPolarCrosshair(root, crosshair, node, event, node);
    else showCrosshair(root, crosshair, { node, x, y }, event);
  };
  // The drawing or its stage changed under the guide. A pointer brings it back with its next move, but a focused mark
  // gets no further event, so its guide returns here once the window has stopped easing.
  const resetCrosshair = (root) => {
    const crosshair = root.querySelector('.cfx-crosshair'), active = root.getRootNode().activeElement;
    hideCrosshair(root, crosshair);
    // A pointer that has visited the chart no longer leaves the readout to the keyboard, so the focused mark is looked up.
    const node = crosshair && root.contains(active) && active.matches(':focus-visible') && interactiveTargets(root).find(node => targetFocusNode(node) === active);
    if (!node || root._cfxStandaloneViewport?.motionTarget
      || root.dataset.cfxHoverKey !== targetKey(targetIdentity(node)) || !tooltipReadoutAvailable(node)) return;
    showFocusCrosshair(root, crosshair, node);
  };
  const crosshairHoverMode = (event, node, nativeTarget = event && event.target) => {
    const hit = nativeTarget instanceof Element ? nativeTarget.closest('[data-cfx-series]') : null;
    return hit && (hit.dataset || {}).cfxSeries === (node.dataset || {}).cfxSeries ? 'series' : 'shared';
  };
  const updateNearestPoint = (root, crosshair, tip, event, nativeTarget = event.target) => {
    if (event instanceof PointerEvent && pointerReadoutSuspended(root)) return;
    const guideEnabled = hasFeature(root, 'Crosshair');
    if (!guideEnabled && !hasFeature(root, 'Tooltips')) return;
    const legend = nativeTarget instanceof Element && nativeTarget.closest('[data-cfx-role="legend-item"]');
    if (legend && root.contains(legend)) {


      hideCrosshair(root, crosshair);
      const available = hasFeature(root, 'Tooltips') ? currentPointerTooltip(root, event) === legend : pointerTargetPaint(legend);
      if (available) {
        const key = targetKey(targetIdentity(legend));
        if (!legendEntryShown(root, legend)) clearHover(root, true, true);
        else if (root.dataset.cfxHoverKey !== key) setHover(root, legend, true, true);
        showTip(root, tip, legend, event);
      } else {
        clearHover(root, true, true);
        hideTip(root, tip, false);
      }
      return;
    }
    const searchNearest = guideEnabled || root.dataset.cfxTooltipRange !== 'exact';
    const candidates = pointerCandidates(root, event, searchNearest, nativeTarget);
    const observation = candidates && candidates.observation;

    const tooltipPoint = acquiredTooltipPoint(root, candidates);
    const guidePoint = guideEnabled && observation && usesCartesianCoordinates(observation.node)
      && (observation.exact || (observation.category ? observation.rank : observation.distance) <= 120) ? observation : null;
    // Polar observations guide only from the readout's own point or an exact hit, never an inferred neighbour.
    const polarCandidate = tooltipPoint || [observation, candidates?.native].find(candidate => candidate?.exact);
    const polarPoint = guideEnabled && !guidePoint && polarGuideTarget(polarCandidate?.node) ? polarCandidate : null;
    if (!tooltipPoint && !guidePoint && !polarPoint) {
      hideCrosshair(root, crosshair);
      clearHover(root, true, true);
      hideTip(root, tip, false);
      return;
    }
    const point = tooltipPoint || guidePoint || polarPoint;
    const key = targetKey(targetIdentity(point.node));
    const mode = hoverModeForTarget(root, point.node, point.node.hasAttribute('data-cfx-point') && usesCartesianCoordinates(point.node)
      ? crosshairHoverMode(event, point.node, nativeTarget) : 'series');
    const changed = root.dataset.cfxHoverKey !== key || root.dataset.cfxHoverMode !== mode;
    if (changed) setHover(root, point.node, true, true, mode);
    if (guidePoint) showCrosshair(root, crosshair, guidePoint, event, nativeTarget);
    else if (polarPoint) showPolarCrosshair(root, crosshair, polarPoint.node, event, nativeTarget);
    else hideCrosshair(root, crosshair);

    if (tooltipPoint) showTip(root, tip, tooltipPoint.node, event);
    else hideTip(root, tip, false);
  };
