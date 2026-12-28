if (window[Symbol.for('ChartForgeX.graphRuntime')]) {
  // Self-contained fragments may register these assets repeatedly. The first
  // runtime owns every graph's cache, callbacks and public command closures.
  const installed = window[Symbol.for('ChartForgeX.graphRuntime')];
  window.ChartForgeXGraphExplorer = installed;
  const mountInstalled = () => installed.mount(document);
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', mountInstalled, { once: true });
  else mountInstalled();
} else {
  const uiText = window[Symbol.for('ChartForgeX.uiText')];
  const roots = (target = document) => target?.matches?.('.cfx-graph-explorer') ? [target] : Array.from(target.querySelectorAll('.cfx-graph-explorer'));
  const attr = (node, name) => node ? node.getAttribute(name) || '' : '';
  // Match native IsNullOrWhiteSpace while retaining authored nonblank padding.
  const graphLabelText = value => value != null && /\P{White_Space}/u.test(String(value)) ? String(value) : '';
  const num = (node, name, fallback) => {
    const raw = attr(node, name);
    if (raw === '') return fallback;
    const value = Number(raw);
    return Number.isFinite(value) ? value : fallback;
  };
  const items = (root, selector) => {
    const physical = Array.from(root.querySelectorAll(selector)).filter(item => attr(item, 'data-cfx-runtime-overlay') !== 'true');
    const virtual = (root.__cfxGraphVirtualItems || []).filter(item => !item.__cfxRemoved && graphVirtualMatches(item, selector));
    return physical.concat(virtual);
  };
  const emit = (root, name, detail, options) => root.dispatchEvent(new CustomEvent(name, { bubbles: true, composed: true, cancelable: !!options?.cancelable, detail }));
  const featureGroups = {
    Explorer: ['Selection', 'MultiSelection', 'Search', 'Filtering', 'Viewport', 'NeighborhoodFocus', 'Clustering', 'LevelOfDetail', 'BoxSelection', 'StateSnapshots']
  };
  const features = (root) => {
    const names = new Set();
    (attr(root, 'data-cfx-graph-features') || '').split(',').map(item => item.trim()).filter(Boolean).forEach(name => {
      names.add(name);
      (featureGroups[name] || []).forEach(groupFeature => names.add(groupFeature));
    });
    return names;
  };
  const hasFeature = (root, feature) => features(root).has(feature);
  const idList = (value) => value.split(',').map(item => item.trim()).filter(Boolean);
  const dashPattern = (value, fallback) => { const parts = (value || '').split(/[,\s]+/).map(Number).filter(item => Number.isFinite(item) && item > 0); return parts.length ? parts : fallback; };
  const routePoints = (value) => (value || '').split(';').map(item => item.split(',').map(Number)).filter(pair => pair.length === 2 && pair.every(Number.isFinite)).map(pair => ({ x: pair[0], y: pair[1] }));
  const sceneSize = (root) => {
    const svg = root.querySelector('[data-cfx-role="graph-scene"]');
    const parts = attr(svg, 'viewBox').split(/\s+/).map(Number);
    const width = Number.isFinite(parts[2]) && parts[2] > 0 ? parts[2] : 960, height = Number.isFinite(parts[3]) && parts[3] > 0 ? parts[3] : 560;
    return { width, height, centerX: width / 2, centerY: height / 2 };
  };
  // Hidden stages skip ordinary screen painting; explicit exports still render.
  const graphStageHasLayout = root => {
    const rect = root.querySelector('.cfx-graph-stage')?.getBoundingClientRect();
    return !!rect && rect.width > 0 && rect.height > 0;
  };
  const searchable = (node) => [
    attr(node, 'data-node-id'),
    attr(node, 'data-node-label'),
    attr(node, 'data-node-kind'),
    attr(node, 'data-node-group'),
    attr(node, 'data-node-cluster'),
    attr(node, 'data-node-icon'),
    attr(node, 'data-edge-id'),
    attr(node, 'data-edge-label'),
    attr(node, 'data-edge-kind'),
    attr(node, 'data-cluster-id'),
    attr(node, 'data-cluster-label'),
    attr(node, 'data-cluster-kind'),
    attr(node, 'data-cfx-search'),
    attr(node, 'data-cfx-status')
  ].join(' ').toLowerCase();
  const graphState = (root) => {
    ensureGraphDocument(root);
    const detailGroups = new Map(items(root, '[data-cfx-role="graph-node-details"]').map(el => [attr(el, 'data-node-details-for'), el]));
    let nodePalette;
    const nodes = items(root, '[data-cfx-role="graph-node"]').map((el, index) => ({
      el, root,
      detailsEl: detailGroups.get(attr(el, 'data-node-id')) || null,
      id: attr(el, 'data-node-id'),
      label: attr(el, 'data-node-label'),
      secondaryLabel: attr(el, 'data-node-secondary-label'),
      badge: attr(el, 'data-node-badge'),
      parentId: attr(el, 'data-node-parent'),
      cluster: attr(el, 'data-node-cluster'),
      groupId: attr(el, 'data-node-group'),
      kind: attr(el, 'data-node-kind'),
      shape: attr(el, 'data-node-shape') || 'circle',
      imageUrl: attr(el, 'data-node-image-url'),
      icon: attr(el, 'data-node-icon'),
      backgroundColor: graphNodeBackground(el, nodePalette ||= graphThemePalette(root)),
      borderColor: graphTopologyStatusAccent(root, el) || attr(el, 'data-node-border-color'),
      labelColor: attr(el, 'data-node-label-color'),
      labelBackgroundColor: attr(el, 'data-node-label-background-color'),
      shadow: attr(el, 'data-node-shadow') === 'true',
      card: attr(el, 'data-node-card') === 'true',
      size: Math.max(4, num(el, 'data-node-size', 8)),
      level: attr(el, 'data-node-level') === '' ? null : num(el, 'data-node-level', 0),
      degree: 0,
      fixed: attr(el, 'data-node-fixed') === 'true',
      x: num(el, 'data-node-x', 160 + index * 22),
      y: num(el, 'data-node-y', 160 + index * 17),
      homeX: num(el, 'data-node-x', 160 + index * 22),
      homeY: num(el, 'data-node-y', 160 + index * 17),
      vx: 0,
      vy: 0
    }));
    const byId = new Map(nodes.map(node => [node.id, node]));
    const clusters = items(root, '[data-cfx-role="graph-cluster"]').map(el => ({
      el,
      id: attr(el, 'data-cluster-id'),
      label: attr(el, 'data-cluster-label'),
      parentId: attr(el, 'data-cluster-parent'),
      nodeIds: idList(attr(el, 'data-cluster-node-ids')),
      collapsed: attr(el, 'data-cluster-collapsed') === 'true'
    }));
    const clusterById = new Map(clusters.map(cluster => [cluster.id, cluster]));
    const edges = items(root, '[data-cfx-role="graph-edge"]').map(el => {
      const source = byId.get(attr(el, 'data-source-node-id'));
      const target = byId.get(attr(el, 'data-target-node-id'));
      return {
        el,
        id: attr(el, 'data-edge-id'),
        source,
        target,
        sourceCluster: clusterById.get(attr(el, 'data-source-cluster-id') || source?.cluster || ''),
        targetCluster: clusterById.get(attr(el, 'data-target-cluster-id') || target?.cluster || ''),
        weight: Math.max(0.1, num(el, 'data-edge-weight', 1)),
        length: Math.max(0, num(el, 'data-edge-length', 0)),
        label: graphLabelText(attr(el, 'data-cfx-bundle-label')) || graphLabelText(attr(el, 'data-edge-label')),
        directed: attr(el, 'data-edge-directed') === 'true',
        sourceArrow: attr(el, 'data-edge-source-arrow') === 'true',
        targetArrow: attr(el, 'data-edge-target-arrow') === 'true',
        shape: attr(el, 'data-edge-shape') || 'line',
        routePoints: routePoints(attr(el, 'data-edge-route-points')),
        curvature: num(el, 'data-edge-curvature', 0),
        dashed: attr(el, 'data-edge-dashed') === 'true',
        dashPattern: dashPattern(attr(el, 'data-edge-dash-pattern'), [8, 6]),
        showLabel: attr(el, 'data-edge-show-label') !== 'false',
        strokeColor: attr(el, 'data-edge-color'),
        labelColor: attr(el, 'data-edge-label-color'),
        strokeWidth: num(el, 'data-edge-width', 0),
        hoverWidth: num(el, 'data-edge-hover-width', 0),
        selectionWidth: num(el, 'data-edge-selection-width', 0),
        arrowStyle: (attr(el, 'data-edge-arrows') || 'arrow,arrow,,1').split(','),
        physics: attr(el, 'data-edge-physics') !== 'false'
      };
    }).filter(edge => edge.source && edge.target);
    edges.filter(edge => edge.physics !== false).forEach(edge => {
      edge.source.degree += 1;
      edge.target.degree += 1;
    });
    syncGraphImageOwnership(root, nodes);
    return { nodes, edges, clusters, byId, clusterById };
  };
  const graphLinkOpacity = el => el.classList.contains('cfx-graph-link-dim') ? .3 : 1;
  const visible = (el) => !el.classList.contains('cfx-graph-neighborhood-hidden') && !el.classList.contains('cfx-graph-hidden') && !el.classList.contains('cfx-graph-cluster-collapsed-member') && !el.classList.contains('cfx-graph-bundle-member') && !el.classList.contains('cfx-graph-overview-member') && !el.classList.contains('cfx-graph-hierarchy-hidden');
  const viewport = (root) => ({
    x: num(root, 'data-cfx-viewport-x', 0),
    y: num(root, 'data-cfx-viewport-y', 0),
    scale: Math.min(4, Math.max(0.2, num(root, 'data-cfx-viewport-scale', 1)))
  });
  const setViewport = (root, next, { notifyUnchanged = true, automatic = false } = {}) => {
    const state = {
      x: Number.isFinite(next.x) ? next.x : 0,
      y: Number.isFinite(next.y) ? next.y : 0,
      scale: Math.min(4, Math.max(0.2, Number.isFinite(next.scale) ? next.scale : 1))
    };
    const x = state.x.toFixed(3), y = state.y.toFixed(3), scale = state.scale.toFixed(3);
    const notify = notifyUnchanged || attr(root, 'data-cfx-viewport-x') !== x ||
      attr(root, 'data-cfx-viewport-y') !== y || attr(root, 'data-cfx-viewport-scale') !== scale;
    root.setAttribute('data-cfx-viewport-x', x);
    root.setAttribute('data-cfx-viewport-y', y);
    root.setAttribute('data-cfx-viewport-scale', scale);
    const group = root.querySelector('[data-cfx-role="graph-viewport"]');
    if (group) group.setAttribute('transform', `translate(${x} ${y}) scale(${scale})`);
    const renderer = root.dataset.cfxGraphRendererActive || attr(root, 'data-cfx-graph-renderer');
    const currentState = root.__cfxGraphState || (renderer === 'canvas' || renderer === 'webgl' || typeof updateOverview === 'function' ? graphState(root) : null);
    if (typeof applySemanticZoom === 'function') applySemanticZoom(root, state.scale);
    if ((renderer === 'canvas' || renderer === 'webgl') && currentState) drawCanvas(root, currentState);
    if (typeof updateOverview === 'function') updateOverview(root, currentState);
    if (notify) emit(root, 'cfxgraphviewport', { graphId: attr(root, 'data-cfx-graph-id'), ...state, ...(automatic && { automatic }) });
  };
  const zoomViewport = (root, factor, anchor) => {
    const current = viewport(root);
    const scale = Math.min(4, Math.max(0.2, current.scale * factor));
    const size = sceneSize(root);
    const point = anchor || { x: size.centerX, y: size.centerY };
    setViewport(root, {
      scale,
      x: point.x - (point.x - current.x) * scale / current.scale,
      y: point.y - (point.y - current.y) * scale / current.scale
    });
  };
  const graphSurfaceFit = (size, width, height) => {
    const scale = Math.min(width / size.width, height / size.height);
    return { scale: scale > 0 ? scale : 1, offsetX: (width - size.width * scale) / 2, offsetY: (height - size.height * scale) / 2 };
  };
  // SVG meet scaling leaves usable space outside its logical design frame in
  // tall/wide hosts. Fit and detached exports must describe the same surface.
  const graphSurfaceFrame = root => {
    const size = sceneSize(root), rect = root.querySelector('[data-cfx-role="graph-scene"]')?.getBoundingClientRect();
    if (!(rect?.width > 0 && rect?.height > 0)) return root.__cfxGraphSurfaceFrame || { x: 0, y: 0, width: size.width, height: size.height, scale: 1, pixelWidth: size.width, pixelHeight: size.height };
    const fit = graphSurfaceFit(size, rect.width, rect.height), width = rect.width / fit.scale, height = rect.height / fit.scale;
    return root.__cfxGraphSurfaceFrame = { x: (size.width - width) / 2, y: (size.height - height) / 2, width, height, scale: fit.scale, pixelWidth: rect.width, pixelHeight: rect.height };
  };
  const graphPointerSurface = root => {
    const renderer = root.dataset.cfxGraphRendererActive || attr(root, 'data-cfx-graph-renderer');
    return root.querySelector(`[data-cfx-role="graph-${renderer === 'svg' ? 'scene' : renderer}"]`) || root.querySelector('.cfx-graph-stage') || root;
  };
  const scenePoint = (root, event) => {
    const rect = graphPointerSurface(root).getBoundingClientRect(), fit = graphSurfaceFit(sceneSize(root), rect.width, rect.height);
    const sx = (event.clientX - rect.left - fit.offsetX) / fit.scale;
    const sy = (event.clientY - rect.top - fit.offsetY) / fit.scale;
    const current = viewport(root);
    return { x: (sx - current.x) / current.scale, y: (sy - current.y) / current.scale, screenX: sx, screenY: sy };
  };
  const canvasContext = (root, role = 'graph-canvas') => {
    const canvas = root.querySelector(`[data-cfx-role="${role}"]`);
    if (!canvas) return null;
    const rect = canvas.getBoundingClientRect();
    const ratio = Math.max(1, window.devicePixelRatio || 1);
    const size = sceneSize(root);
    const hasLayoutBox = rect.width > 0 && rect.height > 0;
    const frame = hasLayoutBox ? null : graphSurfaceFrame(root);
    const width = Math.max(1, hasLayoutBox ? rect.width : frame.pixelWidth);
    const height = Math.max(1, hasLayoutBox ? rect.height : frame.pixelHeight);
    if (canvas.width !== Math.round(width * ratio) || canvas.height !== Math.round(height * ratio)) {
      canvas.width = Math.round(width * ratio);
      canvas.height = Math.round(height * ratio);
    }
    const context = canvas.getContext('2d');
    if (!context) return null;
    const fit = graphSurfaceFit(size, width, height), pixelX = canvas.width / width, pixelY = canvas.height / height;
    context.setTransform(pixelX * fit.scale, 0, 0, pixelY * fit.scale, pixelX * fit.offsetX, pixelY * fit.offsetY);
    return { canvas, context, bounds: { x: -fit.offsetX / fit.scale, y: -fit.offsetY / fit.scale, width: width / fit.scale, height: height / fit.scale } };
  };
  const drawCanvas = (root, state, options) => {
    if (typeof syncNodeDetailLayers === 'function') syncNodeDetailLayers(state);
    if ((root.dataset.cfxGraphRendererActive || attr(root, 'data-cfx-graph-renderer')) === 'svg' && !options?.force &&
      typeof syncPhysicalSvgEdgePaint === 'function') syncPhysicalSvgEdgePaint(root, state);
    if (!options?.force && !graphStageHasLayout(root)) return;
    // A synchronous host update can paint during a solver frame that would otherwise skip presentation.
    const physics = root.__cfxGraphMainPhysics;
    if (physics?.capturePaint && !options?.force && rememberMainPhysicsPaint(physics, state)) {
      delete root.__cfxGraphHitGrid;
      delete root.__cfxGraphEdgeHitIndex;
    }
    if ((root.dataset.cfxGraphRendererActive || attr(root, 'data-cfx-graph-renderer')) === 'svg' && attr(root, 'data-cfx-graph-accelerated-markup') === 'true' && !options?.force) {
      if (typeof drawAcceleratedSvgRuntime === 'function' && drawAcceleratedSvgRuntime(root, state)) return;
    }
    if ((root.dataset.cfxGraphRendererActive || attr(root, 'data-cfx-graph-renderer')) === 'webgl' && !options?.force) {
      if (typeof drawWebGl === 'function' && drawWebGl(root, state)) return;
    }
    if (!root.classList.contains('cfx-graph-render-canvas') && !options?.force) return;
    const surface = canvasContext(root);
    if (!surface) return;
    const { context, bounds } = surface;
    const size = sceneSize(root);
    const palette = graphThemePalette(root);
    context.clearRect(bounds.x, bounds.y, bounds.width, bounds.height);
    context.fillStyle = palette.paper;
    context.fillRect(bounds.x, bounds.y, bounds.width, bounds.height);
    const view = viewport(root);
    const byId = state.byId || new Map(state.nodes.map(node => [node.id, node]));
    context.save();
    context.transform(view.scale, 0, 0, view.scale, view.x, view.y);
    context.lineCap = 'round';
    const compact = root.classList.contains('cfx-graph-lod-compact') || root.classList.contains('cfx-graph-semantic-overview');
    const dense = compact || state.edges.length > 250;
    const moving = root.dataset.cfxGraphPhysicsState === 'running' && !options?.force;
    const labelObstacles = graphEdgeLabelObstacles(root, state);
    drawCanvasClusters(context, root, state, byId, palette, moving);
    state.edges.forEach(edge => {
      if (!visible(edge.el) || !edgeHasVisibleEndpoints(edge, byId)) return;
      drawCanvasEdge(context, root, edge, graphEdgePaint(root, edge, byId, palette, dense, moving, labelObstacles), palette);
    });
    drawCanvasNodes(context, root, state.nodes, compact, moving, undefined, palette);
    context.restore();
    const disclosure = options?.exportDisclosure && graphOverviewDisclosure(root);
    if (disclosure) {
      context.fillStyle = '#102334';
      context.fillRect(12, 12, Math.max(1, size.width - 24), 48);
      context.fillStyle = '#ffffff';
      context.font = `600 13px ${graphNodeFontFamily(root)}`;
      context.textAlign = 'left';
      context.textBaseline = 'middle';
      context.fillText(disclosure, 22, 29, Math.max(1, size.width - 44));
      context.font = `11px ${graphNodeFontFamily(root)}`;
      context.fillText(size.width < 480 ? 'Reduced view; expand or filter.' : 'Other relationships are hidden. Expand a site or filter to inspect all.', 22, 47, Math.max(1, size.width - 44));
    }
  };
