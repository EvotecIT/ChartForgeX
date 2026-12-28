  const graphLifetime = root => window[Symbol.for('ChartForgeX.adapterLifetimes')].get(root, 'graph');
  const listenGraph = (root, target, name, listener, options) => target?.__cfxVirtual
    ? () => {} : graphLifetime(root)?.listen(target, name, listener, options) || (() => {});
  const beginGraphLifetime = root => {
    window[Symbol.for('ChartForgeX.strictStyles')]?.(root);
    const lifetime = window[Symbol.for('ChartForgeX.adapterLifetimes')].create(root, 'graph');
    lifetime.own(() => {
      stopWorkerPhysics(root); stopMainPhysics(root);
      if (typeof finishLayoutProgress === 'function') finishLayoutProgress(root);
      delete root.dataset.cfxGraphLayoutProgress;
      if (root.dataset.cfxGraphPhysicsState === 'running') root.dataset.cfxGraphPhysicsState = 'paused';
      if (root.__cfxGraphState) syncSvgLayout(root, root.__cfxGraphState);
      graphHover(root, null);
      const runtime = root.__cfxGraphWebGl;
      if (runtime) {
        for (const name of ['positionBuffer', 'colorBuffer', 'pointPositionBuffer', 'pointColorBuffer', 'strokeBuffer', 'pointBuffer'])
          if (runtime[name]) runtime.gl.deleteBuffer(runtime[name]);
        runtime.gl.deleteProgram(runtime.program);
      }
      delete root.__cfxGraphWebGl; delete root.__cfxGraphEdgeMesh; delete root.__cfxGraphBadgeMeasurements;
      delete root.__cfxGraphClusterSelection;
      delete root.__cfxGraphHoverKey; delete root.__cfxGraphHoverDetail;
      delete root.__cfxGraphSuppressClickId; delete root.__cfxGraphPointerSelectionId;
      delete root.__cfxGraphPointerSelectionTick; delete root.__cfxGraphLastPointerHitTick;
      root.classList.remove('cfx-graph-panning', 'cfx-graph-dragging-node', 'cfx-graph-box-selecting');
      const box = root.querySelector('[data-cfx-role="graph-selection-box"]'); if (box) box.hidden = true;
      items(root, '[data-cfx-graph-selection-bound]').forEach(item => item.removeAttribute('data-cfx-graph-selection-bound'));
      root.querySelector('[data-cfx-role="graph-physics-configurator"]')?.removeAttribute('data-cfx-physics-bound');
      root.removeAttribute('data-cfx-graph-bound');
    });
    const invalidateText = () => {
      root.__cfxGraphBadgeMeasurements?.clear();
      delete root.__cfxGraphEdgeMesh;
      if (lifetime.active && root.isConnected) {
        if (root.__cfxGraphPrintFonts || root.ownerDocument.defaultView.matchMedia('print').matches) {
          (root.__cfxGraphPrintFonts ||= { dirty: false }).dirty = true;
          root.__cfxGraphScreenPaintPending = true;
          return;
        }
        applyLayout(root, root.__cfxGraphState || graphState(root));
        if (hasFeature(root, 'Viewport') && !root.__cfxGraphViewportTouched && graphStageHasLayout(root))
          fitViewport(root, { notifyUnchanged: false, automatic: true });
      }
    };
    listenGraph(root, root.ownerDocument.fonts, 'loadingdone', invalidateText);
    return lifetime;
  };
