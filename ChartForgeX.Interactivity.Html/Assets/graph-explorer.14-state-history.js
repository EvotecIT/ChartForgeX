  const graphStateStorage = root => attr(root, 'data-cfx-graph-state-key') || `cfx-graph-state:${attr(root, 'data-cfx-graph-id') || 'graph'}`;
  const graphHistory = root => root.__cfxGraphHistory || (root.__cfxGraphHistory = { undo: [], redo: [], applying: false });
  const graphSnapshotDocument = root => {
    const document = exportGraphJson(root);
    return { nodes: document.nodes, edges: document.edges, clusters: document.clusters };
  };
  const captureGraphInteractionState = (root, source) => ({
    version: 1,
    graphId: attr(root, 'data-cfx-graph-id'),
    source: source || 'api',
    capturedAt: new Date().toISOString(),
    viewport: viewport(root),
    selection: selectedItems(root).map(item => ({ role: item.role, id: item.id })),
    focus: graphFocusSnapshot(root),
    hierarchy: { rootNodeId: root.dataset.cfxGraphHierarchyRoot || '', depth: Number(root.dataset.cfxGraphHierarchyDepth || attr(root, 'data-cfx-graph-hierarchy-depth') || 0) },
    clusters: items(root, '[data-cfx-role="graph-cluster"]').map(cluster => ({ id: attr(cluster, 'data-cluster-id'), collapsed: attr(cluster, 'data-cluster-collapsed') === 'true' })),
    positions: (root.__cfxGraphState || graphState(root)).nodes.map(node => ({ id: node.id, x: Number(node.x.toFixed(3)), y: Number(node.y.toFixed(3)), fixed: attr(node.el, 'data-node-fixed') === 'true' })),
    physics: captureGraphPhysics(root),
    document: hasFeature(root, 'IncrementalUpdates') ? graphSnapshotDocument(root) : null
  });
  const syncGraphHistoryControls = root => {
    const history = graphHistory(root);
    items(root, "[data-cfx-graph-action='undo']").forEach(button => { button.disabled = history.undo.length === 0; button.setAttribute('aria-disabled', button.disabled ? 'true' : 'false'); });
    items(root, "[data-cfx-graph-action='redo']").forEach(button => { button.disabled = history.redo.length === 0; button.setAttribute('aria-disabled', button.disabled ? 'true' : 'false'); });
    root.dataset.cfxGraphUndoCount = String(history.undo.length);
    root.dataset.cfxGraphRedoCount = String(history.redo.length);
  };
  // A running layout has no final positions yet, so its view is stored as unsettled and the next load finishes it. The
  // first layout repeats exactly from the page, so its passing positions are left out. A later run started from the
  // reader's arrangement and keeps them. The command that saves positions stores them as they are.
  const unsettledGraphView = (root, state, source) => {
    if (root.dataset.cfxGraphPhysicsState !== 'running' || source === 'positions') return {};
    return {
      unsettled: true,
      positions: root.dataset.cfxGraphPhysicsReason === 'initial-stabilization' ? [] : state.positions,
      viewport: root.__cfxGraphViewportTouched === true ? state.viewport : null
    };
  };
  const persistGraphInteractionState = (root, source) => {
    const state = captureGraphInteractionState(root, source || 'persistence');
    if (attr(root, 'data-cfx-graph-state-persist') === 'true') {
      const persisted = { ...state, physics: storedGraphPhysics(root), document: null, ...unsettledGraphView(root, state, source) };
      try { localStorage.setItem(graphStateStorage(root), JSON.stringify(persisted)); root.dataset.cfxGraphStatePersisted = 'true'; }
      catch (error) { root.dataset.cfxGraphStatePersisted = 'false'; root.dataset.cfxGraphStateError = error?.name || 'storage-error'; }
    }
    emit(root, 'cfxgraphstate', { graphId: attr(root, 'data-cfx-graph-id'), source: source || 'persistence', state });
    return state;
  };
  const restoreGraphClusterStates = (root, snapshots) => {
    (snapshots || []).forEach(snapshot => applyClusterState(root, !!snapshot.collapsed, String(snapshot.id || ''), { reheat: false }));
  };
  const restoreGraphSelection = (root, ids) => {
    const graphItems = items(root, '[data-cfx-role="graph-node"],[data-cfx-role="graph-edge"],[data-cfx-role="graph-cluster"]');
    const identity = item => attr(item, 'data-node-id') || attr(item, 'data-edge-id') || attr(item, 'data-cluster-id');
    const counts = new Map();
    graphItems.forEach(item => { const id = identity(item); counts.set(id, (counts.get(id) || 0) + 1); });
    const selected = new Set((ids || []).map(value => {
      if (value && typeof value === 'object') return `${String(value.role || '')}:${String(value.id || '')}`;
      const id = String(value);
      return counts.get(id) === 1 ? `:${id}` : '';
    }));
    graphItems.forEach(item => {
      const id = identity(item);
      const role = attr(item, 'data-cfx-role');
      item.classList.toggle('cfx-graph-selected', selected.has(`${role}:${id}`) || selected.has(`:${id}`));
    });
    const details = updateSelectionState(root);
    syncSelectionTooltip(root, details);
  };
  const graphSnapshotPatch = (root, snapshot) => {
    const current = graphSnapshotDocument(root), document = snapshot.document;
    const retained = (values, upserts) => {
      const ids = new Set((upserts || []).map(item => String(item.id)));
      return values.filter(id => !ids.has(String(id)));
    };
    return {
      removeNodeIds: retained(current.nodes.map(node => node.id), document.nodes),
      removeEdgeIds: retained(current.edges.map(edge => edge.id), document.edges),
      removeClusterIds: retained(current.clusters.map(cluster => cluster.id), document.clusters),
      upsertNodes: document.nodes,
      upsertEdges: document.edges,
      upsertClusters: document.clusters,
      removeIncidentReferences: true,
      fit: false
    };
  };
  const applyGraphInteractionState = (root, snapshot, options) => {
    if (!root || !snapshot || Number(snapshot.version) !== 1) return false;
    // Undo and redo step through graph edits and leave physics settings alone.
    const source = options?.source, hasPhysics = snapshot.physics !== undefined && snapshot.physics !== null && source !== 'undo' && source !== 'redo';
    // Settings from storage may come from an older page. Others are refused before anything changes.
    const physics = !hasPhysics ? null : source === 'storage' ? readStoredGraphPhysics(root, snapshot.physics) : readGraphPhysics(root, snapshot.physics);
    const history = graphHistory(root); history.applying = true;
    try {
      if (snapshot.document && options?.source !== 'storage' && hasFeature(root, 'IncrementalUpdates')) applyGraphRuntimePatch(root, graphSnapshotPatch(root, snapshot), { reheat: false, reason: 'state-restore' });
      const byId = new Map((root.__cfxGraphState || graphState(root)).nodes.map(node => [node.id, node]));
      // Restored positions are a bookmark: a running layout stops, as it does for a restored document, so neither
      // its next batch nor one already waiting for a frame can move them again. Resuming physics starts from them.
      let restoredPositions = false;
      (snapshot.positions || []).forEach(position => {
        const node = byId.get(String(position.id));
        if (!node || !Number.isFinite(Number(position.x)) || !Number.isFinite(Number(position.y))) return;
        node.x = Number(position.x); node.y = Number(position.y); node.vx = 0; node.vy = 0; node.fixed = !!position.fixed;
        node.el.setAttribute('data-node-x', node.x.toFixed(3)); node.el.setAttribute('data-node-y', node.y.toFixed(3)); node.el.setAttribute('data-node-fixed', node.fixed ? 'true' : 'false');
        restoredPositions = true;
      });
      const physicsChanged = !!physics && writeGraphPhysics(root, physics);
      // A progress listener can restart the solver synchronously when pause reports completion.
      if (restoredPositions && root.dataset.cfxGraphPhysicsState === 'running' && hasFeature(root, 'RuntimePhysics')) {
        root.dataset.cfxGraphPhysicsReason = 'state-restore'; pausePhysics(root);
      }
      // Without positions there is no bookmark to hold, so a running layout continues with the restored settings.
      if (physicsChanged) {
        if (root.dataset.cfxGraphPhysicsState === 'running') applyGraphPhysics(root, physics, 'state-restore');
        else publishGraphPhysics(root);
      }
      const state = root.__cfxGraphState || graphState(root); applyLayout(root, state);
      restoreGraphClusterStates(root, snapshot.clusters);
      if (snapshot.hierarchy && hasFeature(root, 'HierarchyNavigation')) applyHierarchyView(root, snapshot.hierarchy.rootNodeId || '', snapshot.hierarchy.depth, { fit: false, restartPhysics: false });
      if (snapshot.viewport && hasFeature(root, 'Viewport')) { root.__cfxGraphViewportTouched = true; setViewport(root, snapshot.viewport); }
      restoreGraphSelection(root, snapshot.selection);
      if (snapshot.focus?.active && snapshot.focus.nodeId) {
        if (applyNeighborhoodFocus(root, snapshot.focus.nodeId, snapshot.focus, { refresh: true, fit: false })) {
          root.__cfxGraphNeighborhoodOverview = snapshot.focus.overview || null;
          root.__cfxGraphNeighborhoodHistory = Array.isArray(snapshot.focus.history) ? snapshot.focus.history.slice(-50) : [];
          syncNeighborhoodNavigation(root, root.__cfxGraphNeighborhoodView);
        } else clearNeighborhoodFocus(root, { restoreSelection: false, restoreViewport: false });
      } else if (root.dataset.cfxGraphFocus === 'active') clearNeighborhoodFocus(root, { restoreSelection: false, restoreViewport: false });
      drawCanvas(root, state); if (typeof updateOverview === 'function') updateOverview(root, state);
      emit(root, 'cfxgraphstateapplied', { graphId: attr(root, 'data-cfx-graph-id'), source: options?.source || snapshot.source || 'api', state: snapshot });
      if (options?.persist !== false) persistGraphInteractionState(root, options?.source || 'state-apply');
      return true;
    } finally { history.applying = false; syncGraphHistoryControls(root); }
  };
  const checkpointGraphState = (root, label, snapshot, starts) => {
    if (!hasFeature(root, 'History')) return;
    const history = graphHistory(root), limit = Math.max(1, Number(attr(root, 'data-cfx-graph-history-limit')) || 40);
    history.undo.push({ label: label || 'Graph change', state: snapshot || captureGraphInteractionState(root, 'history'), starts: starts || new Map(root.__cfxGraphLayoutStart) });
    if (history.undo.length > limit) history.undo.splice(0, history.undo.length - limit);
    history.redo.length = 0; syncGraphHistoryControls(root);
  };
  const clearGraphHostHistory = root => {
    // Clear stale snapshots before mutation can dispatch synchronous observer callbacks.
    const history = graphHistory(root);
    history.undo.length = 0; history.redo.length = 0;
    syncGraphHistoryControls(root);
  };
  const traverseGraphHistory = (root, direction) => {
    if (!hasFeature(root, 'History')) return false;
    const history = graphHistory(root), source = direction === 'redo' ? history.redo : history.undo, destination = direction === 'redo' ? history.undo : history.redo;
    const entry = source.pop(); if (!entry) return false;
    destination.push({ label: entry.label, state: captureGraphInteractionState(root, 'history'), starts: root.__cfxGraphLayoutStart });
    root.__cfxGraphLayoutStart = entry.starts;
    const applied = applyGraphInteractionState(root, entry.state, { source: direction, persist: true });
    syncGraphHistoryControls(root);
    emit(root, 'cfxgraphhistory', { graphId: attr(root, 'data-cfx-graph-id'), action: direction, label: entry.label, undoCount: history.undo.length, redoCount: history.redo.length });
    return applied;
  };
  const initializeGraphInteractionState = root => {
    syncGraphHistoryControls(root);
    if (!hasFeature(root, 'StateSnapshots') || attr(root, 'data-cfx-graph-state-persist') !== 'true') return false;
    try {
      const value = localStorage.getItem(graphStateStorage(root));
      if (!value) return false;
      const view = JSON.parse(value), applied = applyGraphInteractionState(root, view, { source: 'storage', persist: false });
      if (!applied || view.unsettled !== true) return applied;
      // Without positions the caller runs the first layout.
      return Array.isArray(view.positions) && view.positions.length > 0 && startPhysics(root, { reason: 'saved-view' });
    } catch (error) { root.dataset.cfxGraphStateError = error?.name || 'storage-error'; return false; }
  };
  const bindGraphStatePersistence = root => {
    if (!hasFeature(root, 'StateSnapshots') || attr(root, 'data-cfx-graph-state-persist') !== 'true') return;
    let timer = 0;
    const schedule = event => {
      if (graphHistory(root).applying || event.detail?.source === 'storage') return;
      // What the page does by itself after load isn't the reader's change, and another tab may have saved a view since.
      if (event.detail?.automatic || event.type === 'cfxgraphstabilized' && ['initial-stabilization', 'saved-view'].includes(root.dataset.cfxGraphPhysicsReason)) return;
      if (timer) graphLifetime(root)?.clearTimeout(timer);
      timer = graphLifetime(root)?.timeout(() => { timer = 0; persistGraphInteractionState(root, event.type); }, 80);
    };
    ['cfxgraphselection', 'cfxgraphviewport', 'cfxgraphcluster', 'cfxgraphfocus', 'cfxgraphhierarchy', 'cfxgraphphysicschange', 'cfxgraphlayoutreset', 'cfxgraphstabilized'].forEach(name => listenGraph(root, root, name, schedule));
  };
