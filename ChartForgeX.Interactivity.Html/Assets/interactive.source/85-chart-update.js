
  const readChartSection = (value, fresh = false) => {
    let section = value;
    if (typeof value === 'string') {
      const template = document.createElement('template'); template.innerHTML = value.trim();
      // A strict-style section arrives with its own stylesheet first; its rules become the section's inline styles.
      const strict = template.content.firstElementChild?.matches('style[data-cfx-strict-styles]') ? template.content.firstElementChild : null;
      strict?.remove();
      if (template.content.children.length !== 1) throw new TypeError('Section: one generated chart; no assets.');
      section = template.content.firstElementChild;
      // Markup without its stylesheet resolves from the rules the page already holds.
      if (section) window[Symbol.for('ChartForgeX.strictStyles')]?.(section, strict?.textContent);
    } else if (section instanceof Element) {
      // A strict section passed as an element resolves its classes from the page's stylesheets.
      window[Symbol.for('ChartForgeX.strictStyles')]?.(section);
    }
    if (!(section instanceof Element) || !section.matches('section.cfx-interactive-chart'))
      throw new TypeError('Section: generated interactive chart required.');
    if (fresh && section.dataset.cfxRuntimeBound === 'true') throw new TypeError('Update: fresh generated section required.');
    if (section.querySelector('script') || section.querySelectorAll('.cfx-stage').length !== 1
      || section.querySelectorAll('.cfx-stage svg').length !== 1 || section.querySelectorAll('.cfx-tooltip').length !== 1)
      throw new TypeError('Section: scene/readout; no scripts.');
    unpackMarks(section);
    const svg = section.querySelector('.cfx-stage svg');
    const box = svg.getAttribute('viewBox')?.trim().split(/[\s,]+/).map(Number);
    let metadata;
    try { metadata = JSON.parse(section.dataset.cfxPreparedChart); } catch { throw new TypeError('Section: prepared metadata required.'); }
    if (!section.dataset.cfxChartId || svg.namespaceURI !== 'http://www.w3.org/2000/svg' || !box || box.length !== 4 || !box.every(Number.isFinite) || box[2] <= 0 || box[3] <= 0
      || !metadata || !Array.isArray(metadata.series) || !Array.isArray(metadata.regions) || !Array.isArray(metadata.xLabels)
      || metadata.series.some(item => !item || typeof item.name !== 'string' || typeof item.key !== 'string' || !item.key
        || typeof item.local !== 'boolean' || typeof item.kind !== 'string' || typeof item.state !== 'string'
        || !Array.isArray(item.indices) || item.indices.some(index => !Number.isSafeInteger(index) || index < 0))
      || new Set(metadata.series.map(item => item.key)).size !== metadata.series.length
      || metadata.xProjection !== undefined && !validXProjection(metadata.xProjection)
      || metadata.yProjection !== undefined && !validXProjection(metadata.yProjection)
      || metadata.secondaryXProjection !== undefined && !validXProjection(metadata.secondaryXProjection)
      || metadata.secondaryYProjection !== undefined && !validXProjection(metadata.secondaryYProjection)
      || metadata.valueDomain !== undefined && !['fullData', 'visibleCategories'].includes(metadata.valueDomain)
      || metadata.orientation !== undefined && metadata.orientation !== 'horizontal'
      || metadata.dataProjection !== undefined && !validDataProjection(metadata.dataProjection)
      || metadata.visibility !== undefined && !validNativeVisibilityMetadata(metadata)
      || metadata.xLabels.some(item => !item || !Number.isFinite(item.value) || typeof item.text !== 'string')
      || metadata.categoryLabels !== undefined && (!Array.isArray(metadata.categoryLabels)
        || metadata.categoryLabels.some(item => !item || !Number.isFinite(item.value) || typeof item.text !== 'string'
          || item.groups !== undefined && (!Array.isArray(item.groups) || item.groups.some(group => typeof group !== 'string' || !group.trim()))))
      || metadata.regions.some(item => !item || typeof item.id !== 'string' || typeof item.role !== 'string'
        || ![item.x, item.y, item.width, item.height].every(Number.isFinite) || item.width < 0 || item.height < 0
        || item.fillInteriors !== undefined && (!Array.isArray(item.fillInteriors)
          || item.fillInteriors.some(box => !Array.isArray(box) || box.length !== 3 || !box.every(Number.isFinite)))))
      throw new TypeError('Section: invalid metadata/scene bounds.');
    if (Array.from(svg.querySelectorAll('[data-cfx-series]')).some(node => {
      const index = Number(node.dataset.cfxSeries);
      return !Number.isInteger(index) || index < 0 || index >= metadata.series.length;
    })) throw new TypeError('Section: prepared series/scene mismatch.');
    validateNativeHierarchyVisibilitySection(section, metadata);
    validateNativeValueSourceSection(section, metadata);
    annotationCatalog(svg, metadata);
    return section;
  };
  const durableChartTarget = target => !!target && target.seriesScope === 'shared'
    && (target.targetKind === 'annotation' ? target.annotationId !== undefined : !!target.seriesKey
    && (target.targetKind !== 'point' || target.observationId !== undefined || target.derived === 'five-number-summary' && target.groupId !== undefined)
    && (target.targetKind !== 'legend' || target.point === undefined || target.observationId !== undefined
      || target.derived === 'five-number-summary' && target.groupId !== undefined));
  const chartLegendStateTargets = (root, isolated) => {


    const attribute = isolated ? 'cfxIsolated' : 'cfxMuted';
    const className = isolated ? 'cfx-series-isolated-in' : 'cfx-series-muted';
    const targets = interactiveTargets(root, '[data-cfx-series]')
      .filter(node => node.dataset[attribute] === 'true' || node.classList.contains(className)).map(seriesTarget);
    const wholeSeries = new Set(targets.filter(target => target.targetKind === 'series').map(target => target.seriesKey));
    const captured = new Set();
    return targets.filter(target => {
      if (target.targetKind !== 'series' && wholeSeries.has(target.seriesKey)) return false;
      const key = JSON.stringify([target.seriesKey, target.targetKind, target.targetId]);
      if (captured.has(key)) return false;
      captured.add(key); return true;
    });
  };
  const chartUpdateState = (root, sameSource = false) => {
    const active = root._cfxContextMenuSourceFocus || root.getRootNode().activeElement;
    const focused = interactiveTargets(root).find(node => targetFocusNode(node) === active);
    return {
      selected: selectedTargets(root).filter(target => sameSource || durableChartTarget(target)),
      muted: chartLegendStateTargets(root, false).filter(target => sameSource || durableChartTarget(target)),
      isolated: chartLegendStateTargets(root, true).filter(target => sameSource || durableChartTarget(target)),
      focused: focused && (sameSource || durableChartTarget(targetIdentity(focused))) ? targetIdentity(focused) : null,
      laneFocus: chartFeature('schedule')?.captureFocus(root, active),
      highlight: captureHostHighlight(root, sameSource),
      ownedFocus: !!active && root.contains(active), comparePage: root._cfxComparePage,
      legendOverflow: captureLegendOverflow(root, sameSource), viewport: getState(root),
      mode: root.dataset.cfxMode, scenario: hasFeature(root, 'Scenarios') ? capturedScenario(root) : null, movedFits: movedFits(root)
    };
  };
  const installChartSection = (root, next) => {
    // The reading trail and the dashboard's legend belong to the mounted root, across drawing replacements.
    const drawingAttribute = name => /^data-cfx-(?!drill-(level|hidden)$|legend-panel$)/.test(name);
    for (const attribute of Array.from(root.attributes)) if (drawingAttribute(attribute.name)) root.removeAttribute(attribute.name);
    for (const property of Array.from(root.style)) if (property.startsWith('--cfx-') && property !== '--cfx-host-accent') root.style.removeProperty(property);
    // runtime-bound and shared-legend describe the page a drawing came from.
    for (const attribute of Array.from(next.attributes)) {
      if (drawingAttribute(attribute.name) && !/e-bound|shared/.test(attribute.name)
        || attribute.name === 'role' || attribute.name === 'aria-label' || attribute.name === 'lang' || attribute.name === 'dir') root.setAttribute(attribute.name, attribute.value);
    }
    for (const property of Array.from(next.style)) if (property.startsWith('--cfx-'))
      root.style.setProperty(property, next.style.getPropertyValue(property), next.style.getPropertyPriority(property));
    root.replaceChildren(...Array.from(next.childNodes).map(node => node.cloneNode(true)));
    // A drawing the dashboard's legend doesn't describe shows its own.
    if (root.dataset.cfxLegendPanel?.endsWith(root.dataset.cfxLegendKeys)) root.dataset.cfxSharedLegend = '1';
    else chartFeature('shared-legend')?.sync(root, chartFeatureKernel);
  };
  const restoreChartUpdateState = (root, state, nativeCommit = false) => {
    applyMode(root, state.mode);
    // A scenario the new drawing no longer offers gives way to the drawing's own.
    if (state.scenario && (!state.scenario.id || scenarioRoute(root, state.scenario.id))) restoreScenario(root, state.scenario);
    applySelectionSetByTargets(root, state.selected, true);
    root._cfxComparePage = state.comparePage;
    for (const target of state.muted) { const resolved = resolveSeriesTarget(root, target); if (resolved) setSeriesMuted(root, resolved, true); }
    for (const target of state.isolated) { const resolved = resolveSeriesTarget(root, target); if (resolved) setSeriesIsolation(root, resolved, true); }
    applyHostHighlight(root, state.highlight);
    syncSelectionAppearance(root);
    applyViewport(root, nativeCommit ? { zoom: 1, panX: 0, panY: 0 } : state.viewport);
    renderCompare(root); refreshKeyboardNavigation(root); syncResetControl(root);
    const focused = state.focused && interactiveTargets(root).find(node => seriesKey(node) === state.focused.seriesKey && matchesTargetIdentity(node, state.focused));
    if (focused && keyboardTargetAvailable(focused)) focusKeyboardTarget(root, focused, pointerReadoutSuspended(root));
    else if (state.ownedFocus && !chartFeature('schedule')?.restoreFocus(root, state.laneFocus)) {
      root.setAttribute('tabindex', '-1'); root.focus({ preventScroll: true });
    }
    restoreLegendOverflow(root, state.legendOverflow);

    hideTip(root, root.querySelector('.cfx-tooltip'), true); clearHover(root, false, false);
  };
