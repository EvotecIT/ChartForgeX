  // Physics frames update moving geometry and refresh captions that avoid moving nodes.
  const graphEdgesByNodeCache = new WeakMap();
  const graphEdgesByNode = (edges) => {
    let index = graphEdgesByNodeCache.get(edges);
    if (index) return index;
    index = new Map();
    edges.forEach(edge => [edge.source.id, edge.target.id].forEach(id => {
      const list = index.get(id);
      if (list) list.push(edge); else index.set(id, [edge]);
    }));
    graphEdgesByNodeCache.set(edges, index);
    return index;
  };
  // Nodes whose position differs from the one last written to their SVG transform.
  const graphMovedSvgNodes = (state) => state.nodes.filter(node => node.__cfxSvgX !== node.x || node.__cfxSvgY !== node.y);
  const graphEdgesTouching = (state, nodes) => {
    const index = graphEdgesByNode(state.edges), edges = new Set();
    nodes.forEach(node => index.get(node.id)?.forEach(edge => edges.add(edge)));
    return [...edges];
  };
  const syncMovingSvgLayout = (root, state) => {
    const scene = root.querySelector('[data-cfx-role="graph-scene"]');
    if (!scene) return [];
    const moved = graphMovedSvgNodes(state);
    if (!moved.length) return moved;
    const fullState = state.fullState;
    moved.forEach(setNodePosition);
    const edges = graphEdgesTouching(fullState, moved).filter(edge => visible(edge.el));
    syncPhysicalSvgEdgePaint(root, fullState, scene, edges);
    const movedIds = new Set(moved.map(node => node.id));
    const clusters = state.clusters.filter(cluster => cluster.nodeIds?.some(id => movedIds.has(id)));
    if (clusters.length) updateClusters(clusters, fullState.byId);
    return moved;
  };
  const applyPhysicsFrame = (root, state) => {
    // Theme colours and the font come from computed style; read them once, before this frame writes anything.
    root.__cfxGraphFramePalette = root.__cfxGraphFrameFont = null;
    root.__cfxGraphFramePalette = graphThemePalette(root); root.__cfxGraphFrameFont = graphNodeFontFamily(root);
    try {
      const svg = root.dataset.cfxGraphRendererActive === 'svg' && attr(root, 'data-cfx-graph-accelerated-markup') !== 'true';
      if (!svg || !state.fullState) { applyLayout(root, state); return; }
      const moved = syncMovingSvgLayout(root, state);
      if (moved.length) indexHitTesting(root, { ...state, nodes: moved });
      if (typeof updateOverview === 'function') updateOverview(root, state);
    } finally { root.__cfxGraphFramePalette = root.__cfxGraphFrameFont = null; }
  };
