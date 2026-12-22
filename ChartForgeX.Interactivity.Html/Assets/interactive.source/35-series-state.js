  const seriesTarget = (node) => {
    const data = node.dataset || {};
    const reference = legendTarget(node) || (['node', 'link', 'region'].includes(data.cfxTargetKind)
      ? { targetKind: data.cfxTargetKind, targetId: data.cfxTargetId } : null);
    if (boxPlotGroup(node)) return { series: data.cfxSeries, point: data.cfxGroupIndex, seriesKey: seriesKey(node), seriesScope: data.cfxSeriesScope,
      groupIndex: Number(data.cfxGroupIndex), groupId: data.cfxGroupId, derived: 'five-number-summary',
      label: data.cfxLabel || seriesLabel(node), targetKind: 'point', targetId: boxPlotGroupTargetId(node) };
    return { series: data.cfxSeries, point: data.cfxPoint, seriesKey: seriesKey(node), seriesScope: data.cfxSeriesScope,
      observationId: data.cfxObservationId, label: data.cfxLabel || seriesLabel(node),
      targetKind: data.cfxPoint === undefined ? 'series' : 'point',
      targetId: data.cfxPoint === undefined ? seriesKey(node) : pointTargetId(node), ...reference };
  };
  const seriesTargetToken = (target) => !target ? '' : target.targetKind
    ? [target.series ?? '', target.targetKind, target.targetId].join(':') : [target.series ?? '', target.point ?? ''].join(':');
  const matchesLocalSeriesTarget = (node, target) => {
    if (!target) return false;
    const data = node.dataset || {};
    if (data.cfxSeries !== String(target.series)) return false;
    if (target.derived === 'five-number-summary' && target.groupIndex !== undefined)
      return boxPlotGroup(node) && (target.groupId !== undefined ? data.cfxGroupId === target.groupId : data.cfxGroupIndex === String(target.groupIndex));
    if (target.targetKind && target.targetKind !== 'series' && target.targetId) {
      if (target.targetKind === 'point') return data.cfxPoint !== undefined && pointTargetId(node) === target.targetId;
      const reference = legendTarget(node);
      return reference ? reference.targetKind === target.targetKind && reference.targetId === target.targetId
        : data.cfxTargetKind === target.targetKind && data.cfxTargetId === target.targetId;
    }
    return target.point === undefined || data.cfxPoint === String(target.point);
  };
  const resolveSeriesTarget = (root, target) => {
    if (!target || !target.seriesKey) return null;
    const legends = Array.from(root.querySelectorAll('[data-cfx-role="legend-item"][data-cfx-series]'));
    let matchingSeries = legends.filter((item) => seriesKey(item) === target.seriesKey);
    if (!matchingSeries.length) matchingSeries = Array.from(root.querySelectorAll('[data-cfx-series]')).filter((item) => seriesKey(item) === target.seriesKey);
    if (!matchingSeries.length) return null;
    if (['node', 'link', 'region'].includes(target.targetKind) && target.targetId) {
      const exact = matchingSeries.find((node) => {
        const reference = legendTarget(node);
        return reference && reference.targetKind === target.targetKind && reference.targetId === target.targetId;
      }) || referencedTargetNode(root, target);
      return exact ? seriesTarget(exact) : null;
    }
    if (target.point === undefined) {
      const localSeries = (matchingSeries[0].dataset || {}).cfxSeries;
      return localSeries === undefined ? null : { series: localSeries, seriesKey: target.seriesKey, label: target.label };
    }
    if (target.targetId) {
      const exact = matchingSeries.find((item) => (item.dataset || {}).cfxPoint !== undefined && pointTargetId(item) === target.targetId)
        || Array.from(root.querySelectorAll('[data-cfx-series][data-cfx-point]'))
          .find((item) => seriesKey(item) === target.seriesKey && pointTargetId(item) === target.targetId);
      return exact ? seriesTarget(exact) : null;
    }
    const exactLabel = matchingSeries.find((item) => (item.dataset || {}).cfxLabel === target.label);
    const exactPoint = matchingSeries.find((item) => (item.dataset || {}).cfxPoint === String(target.point));
    return seriesTarget(exactLabel || exactPoint || matchingSeries.find((item) => (item.dataset || {}).cfxPoint === undefined) || matchingSeries[0]);
  };
  const setSeriesMuted = (root, target, muted) => {
    if (muted && nativeLegendConnected(root)) return;
    clearLegendReadout(root);
    root.querySelectorAll('[data-cfx-series]').forEach((node) => {
      if (!matchesLocalSeriesTarget(node, target)) return;
      const role = node.dataset ? node.dataset.cfxRole || '' : '';
      if (role.indexOf('legend') === 0) {
        node.dataset.cfxMuted = muted ? 'true' : 'false';
        return;
      }
      node.classList.toggle('cfx-series-muted', muted);
      pointLabelSurfaces(root, node).forEach(label => label.classList.toggle('cfx-series-muted', muted));
    });
    syncLegendButtons(root);
    refreshKeyboardNavigation(root);
    rescaleStandaloneSeries(root);
    syncSelectionAppearance(root);
    syncLegendOverflow(root);
    syncResetControl(root);
  };
  const paintSeriesIsolation = (node, inside, outside) => {
    node.classList.toggle('cfx-series-isolated-in', inside);
    node.classList.toggle('cfx-series-isolated-out', outside);
  };
  const syncSeriesIsolation = (root, node) => {
    const target = root._cfxSeriesIsolationTarget, inside = matchesLocalSeriesTarget(node, target);
    paintSeriesIsolation(node, inside, !!target && !inside);
  };
  const setSeriesIsolation = (root, target, isolated) => {
    if (isolated && nativeLegendConnected(root)) return;
    clearLegendReadout(root);
    if (isolated && !root._cfxIsolationMutes) {
      root._cfxIsolationMutes = new Map(Array.from(root.querySelectorAll('[data-cfx-series],.cfx-series-muted'), node =>
        [node, { muted: node.classList.contains('cfx-series-muted'), legend: node.dataset.cfxMuted }]));
      root._cfxIsolationMutes.forEach((value, node) => {
        node.classList.remove('cfx-series-muted');
        if (node.dataset.cfxMuted !== undefined) node.dataset.cfxMuted = 'false';
      });
    }
    if (!isolated && root._cfxIsolationMutes) {
      root._cfxIsolationMutes.forEach((value, node) => {
        node.classList.toggle('cfx-series-muted', value.muted);
        if (value.legend === undefined) delete node.dataset.cfxMuted; else node.dataset.cfxMuted = value.legend;
      });
      delete root._cfxIsolationMutes;
    }
    const item = target && target.targetKind ? referencedTargetNode(root, target) : null;
    root.querySelectorAll('[data-cfx-series]').forEach((node) => {
      const data = node.dataset || {};
      const role = data.cfxRole || '';
      const sameSeries = matchesLocalSeriesTarget(node, target);
      if (role.indexOf('legend') === 0) {
        if (isolated && sameSeries) {
          data.cfxIsolated = 'true';
          node.setAttribute('aria-current', 'true');
        } else {
          delete data.cfxIsolated;
          node.removeAttribute('aria-current');
        }
        return;
      }
      const context = item && (node.contains(item) || item.contains(node));
      const pointContainer = target && target.point !== undefined && data.cfxSeries === String(target.series)
        && role === 'series' && data.cfxPoint === undefined;
      const inside = isolated && sameSeries, outside = isolated && !sameSeries && !context && !pointContainer;
      paintSeriesIsolation(node, inside, outside);
      pointLabelSurfaces(root, node).forEach(label => paintSeriesIsolation(label, inside, outside));
    });
    if (isolated) {
      root._cfxSeriesIsolationTarget = target;
      root.dataset.cfxIsolatedSeries = seriesTargetToken(target);
    } else {
      delete root._cfxSeriesIsolationTarget;
      root.removeAttribute('data-cfx-isolated-series');
    }
    syncLegendButtons(root);
    refreshKeyboardNavigation(root);
    rescaleStandaloneSeries(root);
    syncSelectionAppearance(root);
    syncLegendOverflow(root);
    syncResetControl(root);
  };
  const toggleSeriesFocus = (root, item, emit, sync) => {
    if (nativeLegendConnected(root)) return;
    if (!hasFeature(root, 'LegendToggles')) return;
    const target = seriesTarget(item);
    if (target.series === undefined) return;
    const isolated = root.dataset.cfxIsolatedSeries !== seriesTargetToken(target);
    setSeriesIsolation(root, target, isolated);
    announceChartTarget(root, item, isolated ? uiText(root, 'Isolated', 'isolated') : uiText(root, 'Restored', 'restored'));
    emitHostEvent(root, 'cfxseriesfocus', { ...target, isolated });
    if (sync !== false) emitSync(root, { action: 'series-focus', target, isolated });
  };
  // A legend outside the chart names the state it wants and says so itself.
  const toggleSeries = (root, item, shown) => {
    if (!hasFeature(root, 'LegendToggles')) return;
    if (nativeLegendConnected(root)) { clearLegendReadout(root); requestNativeSeriesVisibility(root, item); return; }
    const target = seriesTarget(item);
    if (target.series === undefined) return;
    if (root.dataset.cfxIsolatedSeries) setSeriesIsolation(root, null, false);
    const muted = shown === undefined ? item.dataset.cfxMuted !== 'true' : !shown;
    setSeriesMuted(root, target, muted);
    if (shown === undefined) announceChartTarget(root, item, muted ? uiText(root, 'Hidden', 'hidden') : uiText(root, 'Shown', 'shown'));
    emitHostEvent(root, 'cfxseries', { ...target, muted });
    emitSync(root, { action: 'series', target, muted });
  };
