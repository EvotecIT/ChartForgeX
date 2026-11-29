  const setNodePosition = (node) => {
    const transform = `translate(${node.x.toFixed(3)} ${node.y.toFixed(3)})`;
    node.el.setAttribute('transform', transform);
    node.detailsEl?.setAttribute('transform', transform);
    node.el.setAttribute('data-node-x', node.x.toFixed(3));
    node.el.setAttribute('data-node-y', node.y.toFixed(3));
    node.__cfxSvgX = node.x; node.__cfxSvgY = node.y;
  };
  const syncNodeDetailLayers = (state) => state.nodes.forEach(node => {
    if (!node.detailsEl) return;
    ['cfx-graph-hidden', 'cfx-graph-cluster-collapsed-member', 'cfx-graph-hierarchy-hidden', 'cfx-graph-neighborhood-hidden', 'cfx-graph-neighborhood-dim', 'cfx-graph-neighborhood-related', 'cfx-graph-neighborhood-primary', 'cfx-graph-selected'].forEach(name => node.detailsEl.classList.toggle(name, node.el.classList.contains(name)));
    node.detailsEl.setAttribute('data-cfx-status', attr(node.el, 'data-cfx-status'));
    setNodePosition(node);
  });
  const updateEdges = (root, edges) => {
    const labels = new Map(items(root, '[data-cfx-role="graph-edge-label"]').map(label => [attr(label, 'data-edge-label-for'), label]));
    const state = root.__cfxGraphState || graphState(root);
    const byId = state.byId || new Map(state.nodes.map(node => [node.id, node]));
    const labelObstacles = graphEdgeLabelObstacles(root, state);
    edges.forEach(edge => {
      const rendered = visualEdge(edge, byId);
      const control = edgeControl(rendered);
      const label = labels.get(attr(edge.el, 'data-edge-id'));
      syncGraphEdgeGeometry(edge.el, label, rendered, control, labelObstacles);
    });
  };
  const updateClusters = (clusters, byId) => clusters.forEach(cluster => {
    const metrics = clusterMetrics(cluster, byId);
    if (!metrics) return;
    cluster.el.setAttribute('transform', `translate(${metrics.x.toFixed(3)} ${metrics.y.toFixed(3)})`);
    const circle = cluster.el.querySelector('circle');
    if (circle) circle.setAttribute('r', metrics.radius.toFixed(3));
  });
  const syncSvgLayout = (root, state) => {
    const byId = state.byId || new Map(state.nodes.map(node => [node.id, node]));
    state.nodes.forEach(setNodePosition);
    updateEdges(root, state.edges);
    updateClusters(state.clusters, byId);
  };
  const applyLayout = (root, state) => {
    if (root.dataset.cfxGraphRendererActive === 'svg') syncSvgLayout(root, state);
    indexHitTesting(root, state);
    drawCanvas(root, state);
    if (typeof updateOverview === 'function') updateOverview(root, state);
  };
  const syncRendererAccessibility = (root, renderer) => {
    const canvas = root.querySelector('[data-cfx-role="graph-canvas"]');
    const webgl = root.querySelector('[data-cfx-role="graph-webgl"]');
    const svg = root.querySelector('[data-cfx-role="graph-scene"]');
    if (canvas) canvas.setAttribute('aria-hidden', renderer === 'canvas' ? 'false' : 'true');
    if (webgl) webgl.setAttribute('aria-hidden', renderer === 'webgl' ? 'false' : 'true');
    if (svg) svg.setAttribute('aria-hidden', renderer === 'svg' ? 'false' : 'true');
  };
  const setGraphRenderer = (root, renderer) => {
    const previous = root.dataset.cfxGraphRendererActive;
    const focused = root.ownerDocument?.activeElement;
    const role = attr(focused, 'data-cfx-role');
    const ownedFocus = focused && root.contains(focused) && (
      ['graph-canvas', 'graph-webgl', 'graph-scene'].includes(role) ||
      focused.closest?.('[data-cfx-role="graph-node"],[data-cfx-role="graph-edge"],[data-cfx-role="graph-cluster"]'));
    root.classList.toggle('cfx-graph-render-canvas', renderer === 'canvas');
    root.classList.toggle('cfx-graph-render-webgl', renderer === 'webgl');
    root.classList.toggle('cfx-graph-render-svg', renderer === 'svg');
    root.dataset.cfxGraphRendererActive = renderer;
    root.dataset.cfxGraphRendererFallback = attr(root, 'data-cfx-graph-renderer') === 'webgl' && renderer !== 'webgl' ? renderer : '';
    syncRendererAccessibility(root, renderer);
    syncGraphItemTabStops(root);
    if (previous !== renderer && ownedFocus) {
      const target = renderer === 'svg'
        ? root.querySelector('[data-cfx-role="graph-scene"][tabindex="0"],[data-cfx-role="graph-node"][tabindex="0"],[data-cfx-role="graph-edge"][tabindex="0"],[data-cfx-role="graph-cluster"][tabindex="0"]') || root.querySelector('[data-cfx-role="graph-scene"]')
        : root.querySelector(`[data-cfx-role="graph-${renderer}"]`);
      target?.focus?.({ preventScroll: true });
    }
  };
  const applyLod = (root) => {
    const state = root.__cfxGraphState || graphState(root);
    const nodes = state.nodes.filter(node => visible(node.el)).length;
    const edges = state.edges.filter(edge => visible(edge.el)).length;
    const totalNodes = Number(attr(root, 'data-cfx-graph-node-count'));
    const totalEdges = Number(attr(root, 'data-cfx-graph-edge-count'));
    const compact = nodes >= num(root, 'data-cfx-lod-compact-node-threshold', 500);
    const hideEdgeLabels = edges >= num(root, 'data-cfx-lod-hide-edge-labels-threshold', 250);
    const preferCanvas = nodes >= num(root, 'data-cfx-lod-canvas-threshold', 1200) || (edges > num(root, 'data-cfx-performance-max-svg-edges', 3000) && edges <= num(root, 'data-cfx-performance-max-canvas-edges', 12000));
    const preferWebGl = nodes >= num(root, 'data-cfx-lod-webgl-threshold', 3000) || edges > num(root, 'data-cfx-performance-max-canvas-edges', 12000);
    const configured = attr(root, 'data-cfx-graph-renderer');
    const allowFallback = attr(root, 'data-cfx-graph-canvas-fallback') !== 'false';
    let renderer = configured === 'canvas' ? 'canvas' : configured === 'webgl' && webGlAvailable(root) ? 'webgl' : configured === 'webgl' ? 'canvas' : 'svg';
    if (configured === 'svg' && allowFallback && preferWebGl && webGlAvailable(root)) renderer = 'webgl';
    else if (configured === 'svg' && allowFallback && preferCanvas) renderer = 'canvas';
    root.classList.toggle('cfx-graph-lod-compact', compact);
    root.classList.toggle('cfx-graph-lod-hide-edge-labels', hideEdgeLabels);
    root.dataset.cfxGraphLod = preferWebGl ? 'webgl-preferred' : preferCanvas ? 'canvas-preferred' : compact ? 'compact' : hideEdgeLabels ? 'edge-labels-hidden' : 'full';
    root.dataset.cfxGraphClusterLod = nodes >= num(root, 'data-cfx-lod-cluster-threshold', Number.POSITIVE_INFINITY) ? 'threshold' : 'none';
    setGraphRenderer(root, renderer);
    root.dataset.cfxGraphVisibleNodes = String(nodes);
    root.dataset.cfxGraphVisibleEdges = String(edges);
    emit(root, 'cfxgraphlod', { graphId: attr(root, 'data-cfx-graph-id'), mode: root.dataset.cfxGraphLod, renderer: root.dataset.cfxGraphRendererActive, nodes, edges, totalNodes, totalEdges });
  };
  const applyClusterState = (root, collapsed, clusterId, options) => {
    const state = root.__cfxGraphState || graphState(root);
    const hiddenNodeIds = new Set();
    state.clusters.forEach(cluster => {
      const applies = !clusterId || cluster.id === clusterId;
      const isCollapsed = applies && collapsed !== undefined ? collapsed : attr(cluster.el, 'data-cluster-collapsed') === 'true';
      cluster.collapsed = isCollapsed;
      cluster.el.classList.toggle('cfx-graph-cluster-expanded', !isCollapsed);
      cluster.el.setAttribute('data-cluster-collapsed', isCollapsed ? 'true' : 'false');
      cluster.el.setAttribute('tabindex', isCollapsed ? '0' : '-1');
      cluster.el.setAttribute('aria-hidden', isCollapsed ? 'false' : 'true');
      cluster.nodeIds.forEach(id => { if (isCollapsed) hiddenNodeIds.add(id); });
    });
    state.nodes.forEach(node => node.el.classList.toggle('cfx-graph-cluster-collapsed-member', hiddenNodeIds.has(node.id)));
    const collapsedEdgeIds = new Set();
    state.edges.forEach(edge => {
      const sourceHidden = hiddenNodeIds.has(edge.source.id);
      const targetHidden = hiddenNodeIds.has(edge.target.id);
      const sameCollapsedCluster = sourceHidden && targetHidden && edge.sourceCluster && edge.sourceCluster === edge.targetCluster;
      edge.el.classList.toggle('cfx-graph-cluster-collapsed-member', sameCollapsedCluster);
      if (sameCollapsedCluster) collapsedEdgeIds.add(attr(edge.el, 'data-edge-id'));
    });
    items(root, '[data-cfx-role="graph-edge-label"]').forEach(label => label.classList.toggle('cfx-graph-cluster-collapsed-member', collapsedEdgeIds.has(attr(label, 'data-edge-label-for'))));
    root.dataset.cfxGraphClusters = hiddenNodeIds.size ? 'collapsed' : 'expanded';
    clearInvalidatedNeighborhoodFocus(root, state);
    const selectionChanged = carryClusterSelection(root, state);
    syncGraphItemTabStops(root); clearHiddenSelections(root, selectionChanged); if (typeof syncClusterControls === 'function') syncClusterControls(root);
    emit(root, 'cfxgraphcluster', { graphId: attr(root, 'data-cfx-graph-id'), clusterId: clusterId || '', collapsed: hiddenNodeIds.size > 0, hiddenNodeCount: hiddenNodeIds.size });
    applyFilters(root); syncBundledEdgePresentation(root, state); updateEdges(root, state.edges); indexHitTesting(root, state); drawCanvas(root, state); if (typeof updateOverview === 'function') updateOverview(root, state);
    if (options?.reheat !== false && attr(root, 'data-cfx-graph-reheat-cluster') !== 'false' && hasFeature(root, 'RuntimePhysics')) reheatPhysics(root, 'cluster-change', { rebuild: true, fit: false });
  };
  const metadataDetail = (node) => {
    const raw = attr(node, 'data-cfx-metadata');
    if (!raw) return {};
    try {
      const parsed = JSON.parse(raw);
      return parsed && typeof parsed === 'object' && !Array.isArray(parsed) ? parsed : {};
    } catch {
      return {};
    }
  };
  const selectionDetail = (root, node) => ({
      graphId: attr(root, 'data-cfx-graph-id'),
      id: attr(node, 'data-node-id') || attr(node, 'data-edge-id') || attr(node, 'data-cluster-id'),
      label: attr(node, 'data-node-label') || attr(node, 'data-edge-label') || attr(node, 'data-cluster-label'),
      secondaryLabel: attr(node, 'data-node-secondary-label'),
      badge: attr(node, 'data-node-badge'),
      kind: attr(node, 'data-node-kind') || attr(node, 'data-edge-kind') || attr(node, 'data-cluster-kind'),
      status: attr(node, 'data-cfx-status'),
      role: attr(node, 'data-cfx-role'),
      metadata: metadataDetail(node),
      ...(attr(node, 'data-cfx-hover-text') ? { tooltip: attr(node, 'data-cfx-hover-text') } : {}),
      ...(attr(node, 'data-cfx-role') === 'graph-edge' ? { sourceNodeId: attr(node, 'data-source-node-id'), targetNodeId: attr(node, 'data-target-node-id') } : {})
    });
  // Raw selection labels remain authored facts; chrome uses the current canonical name.
  const graphSelectionName = (root, detail, item) => graphLabelText(detail.label)
    || graphLabelText(attr(item || graphRequestedItems(root, [detail])[0], 'aria-label')) || detail.id;
  const selectedItems = (root) => items(root, '[data-cfx-role="graph-node"].cfx-graph-selected,[data-cfx-role="graph-edge"].cfx-graph-selected,[data-cfx-role="graph-cluster"].cfx-graph-selected').map(node => selectionDetail(root, node));
  const updateSelectionState = (root, shouldEmit = true) => {
    syncSelectedEdgeLabels(root); const details = selectedItems(root);
    forgetDeselectedClusterMembers(root, details);
    items(root, '[data-cfx-role="graph-node"],[data-cfx-role="graph-edge"],[data-cfx-role="graph-cluster"]').forEach(item => item.setAttribute('aria-pressed', item.classList.contains('cfx-graph-selected') ? 'true' : 'false'));
    const primaryNode = details.find(item => item.role === 'graph-node');
    root.dataset.cfxGraphSelectionCount = String(details.length);
    root.dataset.cfxGraphSelectionIds = details.map(item => item.id).join(',');
    root.dataset.cfxGraphSelectionRoles = details.map(item => item.role).join(',');
    root.dataset.cfxGraphSelectionPrimary = primaryNode ? primaryNode.id : details[0]?.id || '';
    if (shouldEmit) emit(root, 'cfxgraphselection', { graphId: attr(root, 'data-cfx-graph-id'), count: details.length, items: details });
    return details;
  };
  const clearSelection = (root) => {
    items(root, '.cfx-graph-selected').forEach(item => item.classList.remove('cfx-graph-selected'));
    updateSelectionState(root);
    const tip = root.querySelector('.cfx-graph-tooltip');
    if (tip) tip.hidden = true;
    if (root.dataset.cfxGraphFocus === 'active') clearNeighborhoodFocus(root, { restoreSelection: false });
    else {
      const state = graphState(root);
      drawCanvas(root, state);
      if (typeof updateOverview === 'function') updateOverview(root, state);
    }
  };
  const select = (root, node, options) => {
    if (options?.activateBundle !== false && attr(node, 'data-cfx-role') === 'graph-edge' && num(node, 'data-cfx-bundle-count', 0) > 1 && hasFeature(root, 'Clustering')) {
      const source = attr(node, 'data-source-cluster-id');
      const target = attr(node, 'data-target-cluster-id');
      if (source && target && source !== target) {
        applyClusterState(root, false, source, { reheat: false });
        applyClusterState(root, false, target, { reheat: false });
        if (!graphPrefersReducedMotion(root) && attr(root, 'data-cfx-graph-reheat-cluster') !== 'false' && hasFeature(root, 'RuntimePhysics') && reheatPhysics(root, 'bundle-expand', { rebuild: true, fit: true })) return;
        if (hasFeature(root, 'Viewport')) fitViewport(root);
        return;
      }
    }
    if (!hasFeature(root, 'Selection')) return;
    const additive = hasFeature(root, 'MultiSelection') && !!options?.additive;
    const toggle = additive && !!options?.toggle;
    const selected = node.classList.contains('cfx-graph-selected');
    if (!additive) items(root, '.cfx-graph-selected').forEach(item => item.classList.remove('cfx-graph-selected'));
    if (toggle && selected) node.classList.remove('cfx-graph-selected');
    else node.classList.add('cfx-graph-selected');
    const detail = selectionDetail(root, node);
    const details = updateSelectionState(root);
    syncSelectionTooltip(root, details, detail);
    if (hasFeature(root, 'NeighborhoodFocus') && root.dataset.cfxGraphFocus === 'active') {
      const primary = details.find(item => item.role === 'graph-node');
      if (primary) applyNeighborhoodFocus(root, primary.id);
      else clearNeighborhoodFocus(root, { restoreSelection: false });
    }
    const state = graphState(root);
    drawCanvas(root, state);
    if (typeof updateOverview === 'function') updateOverview(root, state);
    const announcer = root.querySelector('[data-cfx-role="graph-announcer"]');
    const name = graphSelectionName(root, detail, node);
    if (announcer) announcer.textContent = node.classList.contains('cfx-graph-selected') ? uiText(root, details.length === 1 ? 'GraphSelectedOne' : 'GraphSelectedMany', details.length === 1 ? '{label} selected. {count} item selected.' : '{label} selected. {count} items selected.', { label: name, count: details.length }) : uiText(root, 'GraphRemovedFromSelection', '{label} removed from selection.', { label: name });
    emit(root, 'cfxgraphselect', { ...detail, selected: node.classList.contains('cfx-graph-selected'), selectionCount: details.length });
  };
  const selectedGraphNodeId = (root) => {
    const selected = selectedItems(root).find(item => item.role === 'graph-node');
    return selected ? selected.id : '';
  };
  const applyFilters = (root) => {
    root.__cfxGraphHitGrid = null;
    root.__cfxGraphHitVersion = (root.__cfxGraphHitVersion || 0) + 1;
    applyCollapsedEdgeBundles(root);
    syncBundledEdgePresentation(root, root.__cfxGraphState);
    const query = (root.querySelector('[data-cfx-graph-search]')?.value || '').trim().toLowerCase();
    const filters = {};
    items(root, '[data-cfx-graph-filter]').forEach(filter => { filters[attr(filter, 'data-cfx-graph-filter')] = filter.value || ''; });
    const visibleNodes = new Set();
    const hiddenMemberHits = new Set();
    const nodeMatches = new Map();
    items(root, '[data-cfx-role="graph-node"]').forEach(node => {
      const queryOk = !query || searchable(node).includes(query);
      const statusOk = !filters.status || attr(node, 'data-cfx-status') === filters.status;
      const kindOk = !filters.kind || attr(node, 'data-node-kind') === filters.kind;
      const id = attr(node, 'data-node-id');
      const collapsedMember = node.classList.contains('cfx-graph-cluster-collapsed-member');
      const intrinsicHidden = attr(node, 'data-node-hidden') === 'true';
      const matches = queryOk && statusOk && kindOk && !collapsedMember && !intrinsicHidden;
      if (queryOk && statusOk && kindOk && collapsedMember) hiddenMemberHits.add(id);
      nodeMatches.set(id, { node, matches, intrinsicHidden });
      if (matches) visibleNodes.add(id);
    });
    const edgeMatches = items(root, '[data-cfx-role="graph-edge"]').map(edge => {
      const edgeQueryOk = !query || searchable(edge).includes(query);
      const edgeStatusOk = !filters.status || attr(edge, 'data-cfx-status') === filters.status;
      const edgeKindOk = !filters.kind || attr(edge, 'data-edge-kind') === filters.kind;
      const collapsedMember = edge.classList.contains('cfx-graph-cluster-collapsed-member') || edge.classList.contains('cfx-graph-bundle-member') || edge.classList.contains('cfx-graph-overview-member');
      const intrinsicHidden = attr(edge, 'data-edge-hidden') === 'true';
      const edgeMatchesFacet = edgeQueryOk && edgeStatusOk && edgeKindOk;
      const matches = edgeMatchesFacet && !collapsedMember && !intrinsicHidden;
      if (edgeMatchesFacet && collapsedMember && !intrinsicHidden) {
        hiddenMemberHits.add(attr(edge, 'data-source-node-id'));
        hiddenMemberHits.add(attr(edge, 'data-target-node-id'));
      }
      if (matches) {
        visibleNodes.add(attr(edge, 'data-source-node-id'));
        visibleNodes.add(attr(edge, 'data-target-node-id'));
      }
      return { edge, matches, intrinsicHidden };
    });
    items(root, '[data-cfx-role="graph-cluster"]').forEach(cluster => {
      const queryOk = !query || searchable(cluster).includes(query);
      const statusOk = !filters.status || attr(cluster, 'data-cfx-status') === filters.status;
      const kindOk = !filters.kind || attr(cluster, 'data-cluster-kind') === filters.kind;
      const expanded = attr(cluster, 'data-cluster-collapsed') !== 'true';
      if (expanded && queryOk && statusOk && kindOk) idList(attr(cluster, 'data-cluster-node-ids')).forEach(id => visibleNodes.add(id));
    });
    nodeMatches.forEach((entry, id) => {
      const visible = visibleNodes.has(id);
      entry.node.classList.toggle('cfx-graph-hidden', entry.intrinsicHidden || !visible);
    });
    const labels = new Map(items(root, '[data-cfx-role="graph-edge-label"]').map(label => [attr(label, 'data-edge-label-for'), label]));
    const endpointAvailable = (id) => visibleNodes.has(id) || nodeMatches.get(id)?.intrinsicHidden === true;
    edgeMatches.forEach(({ edge, matches, intrinsicHidden }) => {
      const endpointsVisible = endpointAvailable(attr(edge, 'data-source-node-id')) && endpointAvailable(attr(edge, 'data-target-node-id'));
      const edgeVisible = matches && endpointsVisible && !intrinsicHidden;
      edge.classList.toggle('cfx-graph-hidden', !edgeVisible);
      const label = labels.get(attr(edge, 'data-edge-id'));
      if (label) label.classList.toggle('cfx-graph-hidden', !edgeVisible);
    });
    items(root, '[data-cfx-role="graph-cluster"]').forEach(cluster => {
      const queryOk = !query || searchable(cluster).includes(query);
      const statusOk = !filters.status || attr(cluster, 'data-cfx-status') === filters.status;
      const kindOk = !filters.kind || attr(cluster, 'data-cluster-kind') === filters.kind;
      const memberIds = idList(attr(cluster, 'data-cluster-node-ids'));
      const memberVisible = memberIds.some(id => visibleNodes.has(id));
      const hiddenMemberHit = memberIds.some(id => hiddenMemberHits.has(id));
      cluster.classList.toggle('cfx-graph-hidden', !(queryOk && statusOk && kindOk) && !memberVisible && !hiddenMemberHit);
    });
    const focusNode = root.dataset.cfxGraphFocus === 'active' ? root.dataset.cfxGraphFocusNode : '';
    const focusVisible = focusNode && items(root, '[data-cfx-role="graph-node"]').some(node => attr(node, 'data-node-id') === focusNode && visible(node));
    if (focusNode && !focusVisible) clearNeighborhoodFocus(root, { restoreSelection: false, restoreViewport: false });
    clearHiddenSelections(root);
    if (focusVisible) applyNeighborhoodFocus(root, focusNode, root.__cfxGraphNeighborhood, { refresh: true, fit: false });
    else { const state = graphState(root); drawCanvas(root, state); if (typeof updateOverview === 'function') updateOverview(root, state); }
    const actualVisibleNodes = items(root, '[data-cfx-role="graph-node"]').filter(node => visible(node));
    const searchStatus = root.querySelector('[data-cfx-role="graph-search-status"]');
    root.dataset.cfxGraphSearchMatches = String(actualVisibleNodes.length);
    if (searchStatus) searchStatus.textContent = query ? uiText(root, actualVisibleNodes.length === 1 ? 'GraphOneMatch' : 'GraphMatches', actualVisibleNodes.length === 1 ? '{count} match' : '{count} matches', { count: actualVisibleNodes.length }) : '';
    syncGraphItemTabStops(root);
    emit(root, 'cfxgraphfilter', { graphId: attr(root, 'data-cfx-graph-id'), query, filters, visibleNodeCount: actualVisibleNodes.length });
  };
