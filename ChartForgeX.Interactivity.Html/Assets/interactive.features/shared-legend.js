// ChartForgeX shared legend feature: one dashboard legend shows or hides its series in every chart that has them.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry['shared-legend']) return;
  const legendOf = root => root.closest('.cfx-shell')?.querySelector('.cfx-dashboard-legend');
  // Each button names its entries as "panel/entry". A drawing can be replaced, so entries are looked up when needed.
  const entries = button => (button.dataset.cfxEntries || '').split(' ').flatMap(reference => {
    const [panel, id] = reference.split('/');
    const root = button.closest('.cfx-shell')?.querySelector('[data-cfx-runtime-bound][data-cfx-shared-legend][data-cfx-legend-panel^="' + panel + ':"]');
    const find = source => root?.querySelector('.cfx-stage svg [data-cfx-source-id="' + CSS.escape(source) + '"][data-cfx-series]');
    // A chart with one series draws no legend of its own, so its marks stand in.
    const node = find('legend-' + id) || find(id);
    return node ? [{ root, node }] : [];
  });
  // Isolation marks legend entries and series marks in different ways.
  const isShown = (root, node, k) => !node.classList.contains('cfx-series-muted')
    && (node.classList.contains('cfx-series-isolated-in') || k.legendEntryShown(root, node));
  const sync = (root, k, legend = legendOf(root)) => legend?.querySelectorAll('button[data-cfx-entries]').forEach(button => {
    const own = entries(button);
    button.disabled = !own.length;
    // The button stays on while any chart still shows the series.
    if (own.length) button.setAttribute('aria-pressed', String(own.some(({ root, node }) => isShown(root, node, k))));
  });
  const bind = (root, k) => {
    const legend = legendOf(root);
    if (!legend) return;
    if (!legend.dataset.cfxBound) {
      legend.dataset.cfxBound = 'true';
      legend.addEventListener('click', event => {
        const button = event.target instanceof Element && event.target.closest('button[data-cfx-entries]');
        if (!button) return;
        const shown = button.getAttribute('aria-pressed') !== 'true';
        // Synchronized charts may already have followed an earlier one.
        for (const { root, node } of entries(button)) if (isShown(root, node, k) !== shown) k.toggleSeries(root, node, shown);
      });
    }
    // A chart the host has let go of stays as it is, once its runtime has finished cleaning up.
    k.ownChartWork(root, () => queueMicrotask(() => sync(root, k, legend)));
    sync(root, k);
  };
  registry['shared-legend'] = Object.freeze({ bind, sync });
})();
