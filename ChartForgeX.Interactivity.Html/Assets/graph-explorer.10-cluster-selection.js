  // A selected node keeps its selection through a collapse: the cluster that hides it takes the selection and hands it
  // back when the cluster opens again, unless the reader has deselected the cluster in between.
  const carryClusterSelection = (root, state) => {
    const carried = root.__cfxGraphClusterSelection || (root.__cfxGraphClusterSelection = new Map());
    const clusterIds = new Set(state.clusters.map(cluster => cluster.id));
    [...carried.keys()].forEach(id => { if (!clusterIds.has(id)) carried.delete(id); });
    const byId = state.byId || new Map(state.nodes.map(node => [node.id, node]));
    state.clusters.forEach(cluster => {
      if (cluster.collapsed) {
        if (carried.has(cluster.id)) return;
        const members = cluster.nodeIds.filter(id => byId.get(id)?.el.classList.contains('cfx-graph-selected'));
        if (!members.length) return;
        carried.set(cluster.id, members);
        cluster.el.classList.add('cfx-graph-selected');
        return;
      }
      const members = carried.get(cluster.id);
      if (!members) return;
      carried.delete(cluster.id);
      if (!cluster.el.classList.contains('cfx-graph-selected')) return;
      cluster.el.classList.remove('cfx-graph-selected');
      // The members still carry the filter pass's hidden class from the collapse; applyFilters recomputes it right after
      // and drops the selection again for any member a search or facet still hides.
      members.forEach(id => { const el = byId.get(id)?.el; if (el) { el.classList.remove('cfx-graph-hidden'); el.classList.add('cfx-graph-selected'); } });
    });
  };
  const setGraphCluster = (root, clusterId, collapsed) => {
    const id = String(clusterId ?? '');
    const cluster = items(root, '[data-cfx-role="graph-cluster"]').find(item => attr(item, 'data-cluster-id') === id);
    if (!cluster) return false;
    const next = collapsed === undefined ? attr(cluster, 'data-cluster-collapsed') !== 'true' : !!collapsed;
    // Hosts open and close clusters in place: positions stay where they are, as they do for state restores.
    applyClusterState(root, next, id, { reheat: false });
    return { id, collapsed: attr(cluster, 'data-cluster-collapsed') === 'true' };
  };
