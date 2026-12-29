  const clamp = (value, min, max) => Math.max(min, Math.min(max, value));
  const getState = (root) => ({
    zoom: Number(root.dataset.cfxZoom || '1'),
    panX: Number(root.dataset.cfxPanX || '0'),
    panY: Number(root.dataset.cfxPanY || '0')
  });
  const applyViewport = (root, state) => {
    if (standaloneViewport(root)) {
      if (state.zoom === 1 && state.panX === 0 && state.panY === 0) resetStandaloneViewport(root);
      return;
    }
    // A declined family never scales its drawing, including from bookmarks and peer charts.
    if (syncStandaloneZoomDecline(root)) state = { zoom: 1, panX: 0, panY: 0 };
    state.zoom = clamp(state.zoom, 0.5, 6);
    state.panX = clamp(state.panX, -4000, 4000);
    state.panY = clamp(state.panY, -4000, 4000);
    root.dataset.cfxZoom = state.zoom.toFixed(3);
    root.dataset.cfxPanX = state.panX.toFixed(1);
    root.dataset.cfxPanY = state.panY.toFixed(1);
    syncResetControl(root);
    const stage = root.querySelector('.cfx-stage');
    if (!stage) return;
    hideCrosshair(root, root.querySelector('.cfx-crosshair'));
    stage.style.setProperty('--cfx-zoom', state.zoom);
    stage.style.setProperty('--cfx-pan-x', state.panX + 'px');
    stage.style.setProperty('--cfx-pan-y', state.panY + 'px');
    refreshTooltipPosition(root);
  };

  const viewportZoomed = root => {
    const view = root._cfxStandaloneViewport;
    if (view && Object.keys(view.motionTarget || view.windows).length) return true;
    if (polarViewportConnected(root) && nativePolarViewportChanged(root)) return true;
    if (connectedXViewport(root) && nativeViewportChanged(root)) return true;
    const state = getState(root);
    return Math.abs(state.zoom - 1) > 0.0005 || Math.abs(state.panX) > 0.05 || Math.abs(state.panY) > 0.05;
  };
  const viewChanged = (root) => {
    if (root._cfxStandaloneHierarchy?.rootId != null || viewportZoomed(root)) return true;
    if (hierarchyConnected(root) && hierarchyViewChanged(root)) return true;
    if (root.dataset.cfxBrush || root.dataset.cfxIsolatedSeries) return true;
    return root.querySelector('.cfx-selected,.cfx-series-muted,[data-cfx-muted="true"]') !== null;
  };
  const syncResetControl = (root) => {
    const zoomReset = root.querySelector('[data-cfx-zoom-reset]');
    if (zoomReset) {
      const zoomed = viewportZoomed(root);
      if (!zoomed && root.getRootNode().activeElement === zoomReset) zoomReset.previousElementSibling?.focus();
      zoomReset.hidden = !zoomed;
    }
    const reset = root.querySelector('[data-cfx-reset]');
    if (!reset) return;
    const changed = viewChanged(root) || nativeSeriesVisibilityChanged(root) || nativePreparationBackpressureBusy(root);
    if (!changed && document.activeElement === reset) {

      if (!root.hasAttribute('tabindex')) root.setAttribute('tabindex', '-1');
      try { root.focus({ preventScroll: true }); } catch { root.focus(); }
    }
    reset.hidden = !changed;
  };
  const sameGroup = (root, peer) => root !== peer && root.dataset.cfxInteractionGroup && root.dataset.cfxInteractionGroup === peer.dataset.cfxInteractionGroup;
  const emitHostEvent = (root, name, detail) => {
    root.dispatchEvent(new CustomEvent(name, { bubbles: true, composed: true, detail: Object.assign({ chartId: root.dataset.cfxChartId || '' }, detail || {}) }));
  };
  const emitSync = (root, payload) => {
    if (!hasFeature(root, 'SynchronizedCharts') || !root.dataset.cfxInteractionGroup) return;

    const sharedTarget = target => target && target.seriesScope !== 'local';
    if (payload.target?.seriesScope === 'local') {
      if (['hover', 'crosshair', 'navigate'].includes(payload.action) && root._cfxSharedHover) emitSync(root, { action: 'hover-clear' });
      return;
    }
    payload = { ...payload };
    if (Array.isArray(payload.previousTargets)) payload.previousTargets = payload.previousTargets.filter(sharedTarget);
    for (const field of ['targets', 'trail']) if (Array.isArray(payload[field])) {
      const shared = payload[field].filter(sharedTarget);
      const replacedSelection = field === 'targets' && (payload.action === 'compare' || payload.action === 'lasso' && Array.isArray(payload.previousTargets));
      if (payload[field].length && !shared.length && !replacedSelection) return;
      payload[field] = shared;
    }
    if (['compare', 'lasso'].includes(payload.action) && Array.isArray(payload.targets)) {

      if (Array.isArray(payload.previousTargets) && !payload.previousTargets.length && !payload.targets.length) return;
      payload.count = payload.targets.length;
    }
    if (payload.action === 'state' && payload.state) {
      const targets = payload.state.selectedTargets || [], shared = targets.filter(sharedTarget);
      if (targets.length && !shared.length) return;
      payload.state = { ...payload.state, selectedTargets: shared };
    }
    if (payload.action === 'hover-clear') {
      if (!root._cfxSharedHover) return;
      delete root._cfxSharedHover;
    } else if (['hover', 'crosshair', 'navigate'].includes(payload.action)) root._cfxSharedHover = true;
    const detail = Object.assign({ chartId: root.dataset.cfxChartId || '', group: root.dataset.cfxInteractionGroup }, payload);
    if (['viewport', 'state'].includes(payload.action)) detail.axes ||= linkedAxes(root);
    root.dispatchEvent(new CustomEvent('cfxsync', { bubbles: true, composed: true, detail }));
    document.querySelectorAll('.cfx-interactive-chart').forEach((peer) => {
      if (chartLifetimes.get(peer)?.disposed === false && sameGroup(root, peer) && hasFeature(peer, 'SynchronizedCharts')) applySync(peer, detail);
    });
  };
  const applyMode = (root, mode) => {
    if (mode === 'pan' && (!hasFeature(root, 'Pan') || standaloneZoomDeclined(root)) || mode === 'brush' && !hasFeature(root, 'Brush')) mode = '';
    root.dataset.cfxMode = mode || '';
    root.querySelectorAll('[data-cfx-mode-button]').forEach((button) => {
      button.setAttribute('aria-pressed', button.dataset.cfxModeButton === root.dataset.cfxMode ? 'true' : 'false');
    });
  };
  const setMode = (root, mode) => applyMode(root, root.dataset.cfxMode === mode ? '' : mode);

  const clearBrush = root => {
    const brush = root.querySelector('.cfx-brush-box');
    const changed = Boolean(root.dataset.cfxBrush || root.dataset.cfxMode === 'brush' || brush && !brush.hidden);
    root._cfxCancelBrushDrag?.();
    root.removeAttribute('data-cfx-brush');
    if (brush) {
      brush.hidden = true;
      for (const name of ['left', 'top', 'width', 'height']) brush.style.removeProperty(name);
    }
    if (root.dataset.cfxMode === 'brush') applyMode(root, '');
    syncResetControl(root);
    return changed;
  };
  const resetViewport = (root) => {
    suspendPointerReadout(root);
    if (root._cfxStandaloneHierarchy?.rootId != null) navigateStandaloneHierarchy(root, null);
    applyViewport(root, { zoom: 1, panX: 0, panY: 0 });
    clearBrush(root);
    applyMode(root, '');
    syncResetControl(root);
  };
  // Toolbar reset restores only the data window; selection, legend and brush state stay with Reset view.
  const emitViewportReset = root => {
    emitHostEvent(root, 'cfxviewport', { state: getState(root) });
    emitSync(root, { action: 'viewport', state: getState(root), ...(standaloneViewport(root) ? { viewport: nativeViewportWindows(root, true) } : {}) });
  };
  const resetZoom = root => {
    if (nativePreparationBinding(root, 'viewport')) { requestViewportReset(root); return; }
    applyViewport(root, { zoom: 1, panX: 0, panY: 0 }); emitViewportReset(root);
  };
  const storeInteractionState = (root, snapshot) => {
    try {
      root.dataset.cfxInteractionSnapshot = JSON.stringify(snapshot);
    } catch {
      root.removeAttribute('data-cfx-interaction-snapshot');
    }
  };
  const capturedScenario = root => ({
    id: root.dataset.cfxActiveScenario || '',
    stepIndex: root.dataset.cfxActiveScenarioStep || '',
    progress: root.dataset.cfxScenarioProgress || '',
    playback: root.dataset.cfxScenarioPlayback || ''
  });
  const restoreScenario = (root, scenario) => {
    setScenario(root, scenario.id || '', false, false);
    if (scenario.id && scenario.stepIndex !== undefined && scenario.stepIndex !== '') setScenarioStep(root, scenario.stepIndex, false, false);
    // A drawing without playback keeps the step and stands still.
    const playback = scenario.playback === 'playing' && !hasFeature(root, 'StepPlayback') ? 'paused' : scenario.playback;
    const route = scenarioRoute(root, root.dataset.cfxActiveScenario || '');
    if (playback === 'playing' && route && route.steps.length) {
      const current = Number(root.dataset.cfxActiveScenarioStep || '-1');
      const next = Number.isFinite(current) ? current + 1 : 0;
      startScenarioPlayback(root, route, next, false, false);
    } else if (playback) {
      setScenarioPlaybackState(root, playback, route, false);
    }
  };
  const captureInteractionState = (root, source) => {
    const snapshot = {
      version: 2,
      chartId: root.dataset.cfxChartId || '',
      source: source || '',
      viewport: getState(root),
      ...(polarViewportConnected(root) ? { nativePolarViewport: nativePolarViewport(root) } : {}),
      nativeViewport: polarViewportConnected(root) ? null : cartesianViewportConnected(root) || standaloneViewport(root) ? capturedViewportWindows(root)
        : connectedXViewport(root) ? { x: nativeXWindow(root) } : null,
      nativeHierarchy: hierarchyConnected(root) ? hierarchySnapshot(root) : null,
      mode: root.dataset.cfxMode || '',
      brush: root.dataset.cfxBrush || '',
      selectedTargets: selectedTargets(root),
      compareCount: Number(root.dataset.cfxCompareCount || '0'),
      scenario: capturedScenario(root)
    };
    storeInteractionState(root, snapshot);
    return snapshot;
  };
  const publishInteractionState = (root, source, sync) => {
    if (!hasFeature(root, 'StateBookmarks')) return null;
    // The axes describe the captured view, which a listener may change before linked charts hear of it.
    const snapshot = captureInteractionState(root, source || 'host'), axes = linkedAxes(root);
    emitHostEvent(root, 'cfxstate', { source: source || 'host', snapshot });
    if (sync !== false) emitSync(root, { action: 'state', state: snapshot, axes });
    return snapshot;
  };
  const applyInteractionState = (root, snapshot, emit, sync, nativeAccepted = false) => {
    if (!snapshot || !hasFeature(root, 'StateBookmarks') || snapshot.xWindow || snapshot.yWindow) return;
    if ([snapshot.nativeHierarchy, snapshot.nativeViewport, snapshot.nativePolarViewport].filter(Boolean).length > 1) return;
    // A newer bookmark can apply without waiting for a host, so an older one that is still waiting then brings only its view.
    const lifetime = chartLifetimes.get(root), latest = lifetime.appliedState;
    const replay = captured => { if (lifetime.appliedState === latest) applyInteractionState(root, captured, emit, sync, true); };
    if (!nativeAccepted && snapshot.nativePolarViewport) {
      const captured = copyHostValue(snapshot);
      requestNativePolarWindow(root, captured.nativePolarViewport, false, () => replay(captured));
      return;
    }
    if (!nativeAccepted && snapshot.nativeHierarchy) {
      const captured = copyHostValue(snapshot), requested = captured.nativeHierarchy, current = capturedHierarchy(root);
      if (!current || requested.kind !== current.kind || requested.seriesKey !== current.seriesKey || current.kind === 'topology' && requested.sourceId !== current.sourceId) return;
      if (current.kind === 'topology' && (!Array.isArray(requested.collapsedNodeIds) || !Array.isArray(requested.nodeOrder) || !Object.prototype.hasOwnProperty.call(requested, 'layoutDirection'))) return;
      const hierarchyView = current.kind === 'topology' ? { collapsedNodeIds: requested.collapsedNodeIds, nodeOrder: requested.nodeOrder, layoutDirection: requested.layoutDirection }
        : requested.rootId === null ? null : { rootId: requested.rootId };
      requestNativeHierarchy(root, hierarchyView, false,
        () => replay(captured));
      return;
    }
    if (!nativeAccepted && snapshot.nativeViewport) {
      const captured = copyHostValue(snapshot);
      const accepted = () => replay(captured);
      if (cartesianViewportConnected(root) || standaloneViewport(root))
        requestNativeCartesianWindow(root, captured.nativeViewport, false, accepted);
      else if (captured.nativeViewport.x && !cartesianAxisNames.some(name => name !== 'x' && captured.nativeViewport[name]) && connectedXViewport(root))
        requestNativeXWindow(root, captured.nativeViewport.x, false, accepted);

      return;
    }
    lifetime.appliedState = {};
    const previousSelection = selectedTargets(root).map(targetKey).join('\n');
    if (!nativeAccepted && snapshot.viewport) applyViewport(root, Object.assign({}, snapshot.viewport));
    if (snapshot.mode !== undefined) applyMode(root, snapshot.mode || '');
    if (snapshot.brush !== undefined) root.dataset.cfxBrush = snapshot.brush || '';
    const scenario = snapshot.scenario || {};
    if (scenario.id !== undefined) restoreScenario(root, scenario);
    applySelectionSetByTargets(root, snapshot.selectedTargets || [], true);
    renderCompare(root);
    syncResetControl(root);
    storeInteractionState(root, snapshot);
    syncSelectionAppearance(root);
    const axes = linkedAxes(root);
    if (emit !== false) {
      if (previousSelection !== selectedTargets(root).map(targetKey).join('\n')) publishSelectionChange(root, 'command');
      emitHostEvent(root, 'cfxstateapplied', { snapshot });
    }
    if (sync !== false) emitSync(root, { action: 'state', state: { ...snapshot, selectedTargets: selectedTargets(root) }, axes });
  };
  const zoomBy = (root, factor, logicalX, logicalY, animate = false, values = false) => {
    if (!hasFeature(root, 'Zoom') || standaloneZoomDeclined(root)) return;
    if (zoomStandaloneViewport(root, factor, logicalX, logicalY, [values ? 'y' : 'x'], animate)) return;
    if (connectedXViewport(root)) {
      requestXViewportZoom(root, factor, logicalX, logicalY, values);
      return;
    }
    const state = getState(root);
    state.zoom *= factor;
    applyViewport(root, state);
    emitHostEvent(root, 'cfxviewport', { state: getState(root) });
    emitSync(root, { action: 'viewport', state: getState(root) });
  };
