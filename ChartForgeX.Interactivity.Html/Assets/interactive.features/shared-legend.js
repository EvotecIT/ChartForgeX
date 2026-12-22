// ChartForgeX shared legend feature: one dashboard legend shows or hides its series in every chart that has them.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry['shared-legend']) return;
  const legendOf = root => root.closest('.cfx-shell')?.querySelector('.cfx-dashboard-legend');
  // Each button names its entries as "panel/entry". A drawing can be replaced, so entries are looked up when needed.
  const entries = button => (button.dataset.cfxEntries || '').split(' ').flatMap(reference => {
    const [panel, id] = reference.split('/');
    const root = button.closest('.cfx-shell')?.querySelector('[data-cfx-shared-legend="' + panel + '"]');
    const node = root?.querySelector('.cfx-stage svg [data-cfx-source-id="legend-' + CSS.escape(id) + '"][data-cfx-series]');
    return node ? [{ root, node }] : [];
  });
  const sync = (root, k) => legendOf(root)?.querySelectorAll('button[data-cfx-entries]').forEach(button => {
    const own = entries(button);
    // The button stays on while any chart still shows the series.
    if (own.length) button.setAttribute('aria-pressed', String(own.some(({ root, node }) => k.legendEntryShown(root, node))));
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
        for (const { root, node } of entries(button)) if (k.legendEntryShown(root, node) !== shown) k.toggleSeries(root, node, shown);
      });
    }
    sync(root, k);
  };
  registry['shared-legend'] = Object.freeze({ bind, sync });
})();
