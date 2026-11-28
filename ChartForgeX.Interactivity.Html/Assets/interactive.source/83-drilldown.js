  // Configured category drill-down lives in the drilldown feature bundle. The runtime only recognises a
  // category that opens a child chart and hands it over, so charts without targets pay for one attribute check.
  const drillConfig = root => {
    const source = root.dataset.cfxDrill;
    if (!source) return null;
    if (root._cfxDrillConfig?.source !== source) {
      let value = null;
      try { value = JSON.parse(source); } catch { value = null; }
      root._cfxDrillConfig = { source, value: value && Array.isArray(value.targets) ? value : null };
    }
    return root._cfxDrillConfig.value;
  };
  const drillTargetFor = (root, node) => {
    const config = node?.dataset?.cfxRole === 'point' ? drillConfig(root) : null, x = Number(node?.dataset.cfxX);
    return config && Number.isFinite(x) && config.targets.find(target => target.x === x) || null;
  };
  const activateDrillTarget = (root, node) => {
    const target = drillTargetFor(root, node);
    if (!target) return false;
    const lifetime = chartLifetimes.get(root), revision = lifetime?.sceneRevision;
    const ready = chartFeature('drilldown');
    if (ready) ready.open(root, chartFeatureKernel, node, target);
    else loadChartFeature('drilldown').then(feature => {
      if (!root.isConnected || chartLifetimes.get(root) !== lifetime || lifetime?.sceneRevision !== revision || lifetime?.disposed) return;
      if (feature) { feature.open(root, chartFeatureKernel, node, target); return; }
      const config = drillConfig(root), live = root.querySelector('[data-cfx-live]');
      if (live) live.textContent = (config.text?.DrilldownFailed || '{label} could not be loaded.').replace(/\{label\}/g, () => target.label);
      emitHostEvent(root, 'cfxdrillerror', { targetId: target.id, category: target.category, label: target.label,
        level: 0, path: [{ id: null, label: config.label }], reason: 'Drill-down feature could not be loaded.' });
    });
    return true;
  };
  // The standalone reader replaces this with its own mount; the full runtime mounts a child with the host API.
  const mountDrillChild = section => mountChart(section);
  const drillFeatureKernel = {
    drillConfig, drillTargetFor,
    ownDrillTrail: (root, release) => { chartLifetimes.get(root).releaseDrillTrail = release; },
    mountChart: section => mountDrillChild(section),
    releaseChart: root => chartLifetimes.get(root)?.controller.dispose(),
    readSection: value => readChartSection(value, true),
    // An adaptive section keeps the embedded children with its wide drawing.
    drillTemplate: (root, id) => [root, chartLifetimes.get(root)?.adaptive?.wide].map(owner => owner && Array.from(owner.children)
      .find(node => node instanceof HTMLTemplateElement && node.dataset.cfxDrillChild === id)).find(Boolean) || null,
    captureView: root => ({ selected: selectedTargets(root), state: getState(root),
      windows: standaloneViewport(root) ? nativeViewportWindows(root, true) : null }),
    restoreView: (root, view) => {
      refreshKeyboardNavigation(root); refreshTooltipPosition(root);
      if (view.windows && standaloneViewport(root)) {
        if (JSON.stringify(nativeViewportWindows(root, true)) !== JSON.stringify(view.windows)) requestNativeCartesianWindow(root, view.windows, false);
      } else applyViewport(root, Object.assign({}, view.state));
      if (selectedTargets(root).map(targetKey).join('\n') !== view.selected.map(targetKey).join('\n')) {
        applySelectionSetByTargets(root, view.selected, true); syncSelectionAppearance(root);
      }
      syncResetControl(root);
    },
    focusTarget: (root, target) => {
      const node = target && interactiveTargets(root).find(candidate => matchesTargetIdentity(candidate, target));
      if (!node || !keyboardTargetAvailable(node)) return false;
      refreshKeyboardNavigation(root, node);
      focusKeyboardTarget(root, node);
      return root.getRootNode().activeElement === targetFocusNode(node);
    }
  };
