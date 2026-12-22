// ChartForgeX shared legend feature: one dashboard legend shows or hides its series in every chart that has them.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry['shared-legend']) return;
  const legendOf = root => root.closest('.cfx-shell')?.querySelector('.cfx-dashboard-legend');
  // Each button names its entries as "panel/entry". A drawing can be replaced, so entries are looked up when needed.
  const entries = button => (button.dataset.cfxEntries || '').split(' ').flatMap(reference => {
    const [panel, id] = reference.split('/');
    const root = button.closest('.cfx-shell')?.querySelector('[data-cfx-shared-legend="' + panel + '"]');
    const find = source => root?.querySelector('.cfx-stage svg [data-cfx-source-id="' + CSS.escape(source) + '"][data-cfx-series]');
    // A chart with one series draws no legend of its own, so its marks stand in.
    const node = find('legend-' + id) || find(id);
    return node ? [{ root, node }] : [];
  });
  // What a chart's legend would say: its series, names and key paint. Only a drawing that says the same stays under the shared legend.
  const originals = new WeakMap();
  const says = root => Array.from(root.querySelectorAll('.cfx-stage svg :is([data-cfx-source-id^="legend-"][aria-label], [data-cfx-source-id^="series-"][data-cfx-role="series"])'), node => {
    const key = node.dataset.cfxSourceId.startsWith('legend-') && node.querySelector('[fill]');
    return [node.dataset.cfxSourceId, node.getAttribute('aria-label'), key && key.getAttribute('fill'), key && key.getAttribute('stroke')].join();
  }).join('|');
  const isShown = (root, node, k) => !node.classList.contains('cfx-series-muted') && k.legendEntryShown(root, node);
  const sync = (root, k) => legendOf(root)?.querySelectorAll('button[data-cfx-entries]').forEach(button => {
    const own = entries(button);
    button.disabled = !own.length;
    // The button stays on while any chart still shows the series.
    if (own.length) button.setAttribute('aria-pressed', String(own.some(({ root, node }) => isShown(root, node, k))));
  });
  const bind = (root, k) => {
    const legend = legendOf(root);
    if (!legend) return;
    if (!originals.has(root)) originals.set(root, { panel: root.dataset.cfxSharedLegend, says: says(root) });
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
    sync(root, k);
  };
  // Runs before a new drawing is installed, so the chart shows its own legend when the shared one no longer describes it.
  const replace = (root, next, k) => {
    const original = originals.get(root);
    if (!original) return;
    if (says(next) === original.says) root.dataset.cfxSharedLegend = original.panel;
    else { delete root.dataset.cfxSharedLegend; sync(root, k); }
  };
  registry['shared-legend'] = Object.freeze({ bind, sync, replace });
})();
