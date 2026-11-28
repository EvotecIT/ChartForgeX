  const graphItemAccessible = (root, item) => {
    if (!visible(item)) return false;
    const role = attr(item, 'data-cfx-role');
    if (!hasFeature(root, 'Selection')) return hasFeature(root, 'Clustering') &&
      (role === 'graph-edge' && num(item, 'data-cfx-bundle-count', 0) > 1 ||
        role === 'graph-cluster' && attr(item, 'data-cluster-collapsed') === 'true');
    if (role === 'graph-cluster') return attr(item, 'data-cluster-collapsed') === 'true';
    // Every visible route is actionable, including leads between collapsed sites.
    return true;
  };
  const syncGraphItemTabStops = (root) => {
    const interactive = hasFeature(root, 'Selection') || hasFeature(root, 'Clustering');
    const focusableSvg = interactive && root.dataset.cfxGraphRendererActive === 'svg';
    const acceleratedSvg = focusableSvg && attr(root, 'data-cfx-graph-accelerated-markup') === 'true';
    const canvas = root.querySelector('[data-cfx-role="graph-canvas"]');
    const webgl = root.querySelector('[data-cfx-role="graph-webgl"]');
    const scene = root.querySelector('[data-cfx-role="graph-scene"]');
    if (canvas) {
      canvas.setAttribute('tabindex', interactive && root.dataset.cfxGraphRendererActive === 'canvas' ? '0' : '-1');
      canvas.setAttribute('role', 'img');
      canvas.setAttribute('aria-label', canvas.getAttribute('aria-label') || attr(root, 'data-cfx-graph-title') || attr(root, 'data-cfx-graph-id') || uiText(root, 'GraphCanvas', 'Graph canvas'));
    }
    if (webgl) {
      webgl.setAttribute('tabindex', interactive && root.dataset.cfxGraphRendererActive === 'webgl' ? '0' : '-1');
      webgl.setAttribute('role', 'img');
      webgl.setAttribute('aria-label', webgl.getAttribute('aria-label') || attr(root, 'data-cfx-graph-title') || attr(root, 'data-cfx-graph-id') || uiText(root, 'GraphWebGlCanvas', 'Graph WebGL canvas'));
    }
    if (scene) {
      scene.setAttribute('tabindex', acceleratedSvg ? '0' : '-1');
      if (acceleratedSvg) scene.setAttribute('aria-keyshortcuts', 'ArrowUp ArrowDown ArrowLeft ArrowRight Home End Enter Space');
      else scene.removeAttribute('aria-keyshortcuts');
    }
    const graphItems = items(root, '[data-cfx-role="graph-node"],[data-cfx-role="graph-edge"],[data-cfx-role="graph-cluster"]');
    const accessible = item => graphItemAccessible(root, item);
    const focusableItems = graphItems.filter(accessible);
    const itemKey = item => `${attr(item, 'data-cfx-role')}:${attr(item, 'data-node-id') || attr(item, 'data-edge-id') || attr(item, 'data-cluster-id')}`;
    const preferred = root.dataset.cfxGraphKeyboardItem || '';
    const active = focusableItems.find(item => itemKey(item) === preferred)
      || focusableItems.find(item => item.classList.contains('cfx-graph-selected'))
      || focusableItems[0];
    const focusedElement = root.ownerDocument.activeElement;
    const focusedItem = focusedElement?.closest?.('[data-cfx-role="graph-node"],[data-cfx-role="graph-edge"],[data-cfx-role="graph-cluster"]');
    if (focusedItem && root.contains(focusedItem) && (!focusableSvg || !accessible(focusedItem))) {
      const focusedClusterId = attr(focusedItem, 'data-node-cluster') || attr(focusedItem, 'data-cluster-id');
      const clusterFallback = focusedClusterId
        ? focusableItems.find(item => attr(item, 'data-cfx-role') === 'graph-cluster' && attr(item, 'data-cluster-id') === focusedClusterId)
        : null;
      const memberFallback = focusedClusterId
        ? focusableItems.find(item => attr(item, 'data-cfx-role') === 'graph-node' && attr(item, 'data-node-cluster') === focusedClusterId)
        : null;
      (clusterFallback || memberFallback || active || scene)?.focus?.({ preventScroll: true });
    }
    graphItems.forEach(item => {
      item.setAttribute('aria-hidden', focusableSvg && accessible(item) ? 'false' : 'true');
      item.setAttribute('tabindex', focusableSvg && !acceleratedSvg && item === active ? '0' : '-1');
      if (focusableSvg && !acceleratedSvg && item === active) item.setAttribute('aria-keyshortcuts', 'ArrowUp ArrowDown ArrowLeft ArrowRight Home End Enter Space');
      else item.removeAttribute('aria-keyshortcuts');
    });
    if (focusableSvg && active) root.dataset.cfxGraphKeyboardItem = itemKey(active);
  };
  const syncSelectedEdgeLabels = (root) => { const labels = new Map(items(root, '[data-cfx-role="graph-edge-label"]').map(label => [attr(label, 'data-edge-label-for'), label])); labels.forEach(label => label.classList.remove('cfx-graph-label-selected')); items(root, '[data-cfx-role="graph-edge"].cfx-graph-selected').forEach(edge => labels.get(attr(edge, 'data-edge-id'))?.classList.add('cfx-graph-label-selected')); };
  const clearHiddenSelections = (root, selectionChanged = false) => {
    let changed = selectionChanged;
    let focusedSelectionHidden = false;
    const focusNode = root.dataset.cfxGraphFocusNode || '';
    items(root, '.cfx-graph-selected').forEach(item => {
      const expandedCluster = attr(item, 'data-cfx-role') === 'graph-cluster' && item.classList.contains('cfx-graph-cluster-expanded');
      if (visible(item) && !expandedCluster) return;
      const id = attr(item, 'data-node-id') || attr(item, 'data-edge-id') || attr(item, 'data-cluster-id');
      focusedSelectionHidden = focusedSelectionHidden || (root.dataset.cfxGraphFocus === 'active' && attr(item, 'data-cfx-role') === 'graph-node' && id === focusNode);
      item.classList.remove('cfx-graph-selected');
      changed = true;
    });
    // Filters, clustering, hierarchy and host patches share this logical visibility boundary.
    if (root.__cfxGraphHighlight) syncGraphHighlightAppearance(root);
    if (!changed) return false;
    const details = updateSelectionState(root);
    syncSelectionTooltip(root, details);
    if (focusedSelectionHidden) clearNeighborhoodFocus(root);
    return true;
  };
  const syncSelectionTooltip = (root, details, fallback) => {
    const tip = root.querySelector('.cfx-graph-tooltip');
    if (!tip) return;
    const tooltipDetail = details.length === 1 ? details[0] : fallback;
    tip.textContent = details.length === 1 ? [graphSelectionName(root, tooltipDetail), tooltipDetail.secondaryLabel, tooltipDetail.kind, tooltipDetail.status, tooltipDetail.badge ? uiText(root, 'GraphBadge', 'Badge {badge}', { badge: tooltipDetail.badge }) : ''].filter(Boolean).join(' / ') + (tooltipDetail.tooltip ? '\n' + tooltipDetail.tooltip : '') : details.length ? uiText(root, 'GraphSelectedCount', '{count} selected', { count: details.length }) : '';
    tip.hidden = details.length === 0;
  };
  const syncClusterControls = (root) => {
    const pressed = root.dataset.cfxGraphClusters === 'collapsed' ? 'true' : 'false';
    items(root, "[data-cfx-graph-action='clusters']").forEach(button => {
      button.setAttribute('aria-pressed', pressed);
      button.setAttribute('aria-label', pressed === 'true' ? uiText(root, 'GraphExpandClusters', 'Expand clusters') : uiText(root, 'GraphCollapseClusters', 'Collapse clusters'));
      button.setAttribute('title', pressed === 'true' ? uiText(root, 'GraphExpandClusters', 'Expand clusters') : uiText(root, 'GraphCollapseClusters', 'Collapse clusters'));
    });
  };
  const syncFocusControls = (root) => {
    const pressed = root.dataset.cfxGraphFocus === 'active' ? 'true' : 'false';
    items(root, "[data-cfx-graph-action='focus']").forEach(button => {
      button.setAttribute('aria-pressed', pressed);
      button.setAttribute('aria-label', pressed === 'true' ? uiText(root, 'GraphClearNeighborhood', 'Clear neighborhood focus') : uiText(root, 'GraphFocusNeighborhood', 'Focus selected node neighborhood'));
      button.setAttribute('title', pressed === 'true' ? uiText(root, 'GraphClearNeighborhood', 'Clear neighborhood focus') : uiText(root, 'GraphFocusNeighborhood', 'Focus selected node neighborhood'));
    });
  };
