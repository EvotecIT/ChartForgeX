  const graphThemeMedia = typeof window.matchMedia === 'function' ? window.matchMedia('(prefers-color-scheme: dark)') : null;
  const graphReducedMotionMedia = typeof window.matchMedia === 'function' ? window.matchMedia('(prefers-reduced-motion: reduce)') : null;
  const graphForcedColorsMedia = typeof window.matchMedia === 'function' ? window.matchMedia('(forced-colors: active)') : null;
  const graphThemeModes = ['system', 'light', 'dark'];
  const graphThemeStorageKey = 'cfx-graph-explorer-theme';
  const graphThemeMode = (root) => graphThemeModes.includes(attr(root, 'data-cfx-graph-theme')) ? attr(root, 'data-cfx-graph-theme') : 'system';
  const graphThemeActive = (mode) => mode === 'system' ? (graphThemeMedia?.matches ? 'dark' : 'light') : mode;
  const graphThemeStored = () => {
    try {
      const value = window.localStorage?.getItem(graphThemeStorageKey) || '';
      return graphThemeModes.includes(value) ? value : '';
    } catch {
      return '';
    }
  };
  const persistGraphTheme = (mode) => {
    try { window.localStorage?.setItem(graphThemeStorageKey, mode); } catch { /* Storage can be unavailable in sandboxed or private documents. */ }
  };
  const graphCssColor = (root, name, fallback) => {
    const value = typeof getComputedStyle === 'function' ? getComputedStyle(root).getPropertyValue(name).trim() : '';
    return value || fallback;
  };
  // A physics frame reads the palette once before it writes, so later reads in that frame cannot force a style recalculation.
  const graphThemePalette = (root) => {
    if (root.__cfxGraphFramePalette) return root.__cfxGraphFramePalette;
    const dark = attr(root, 'data-cfx-graph-theme-active') === 'dark';
    return {
      dark,
      paper: graphCssColor(root, '--cfx-color-paper', dark ? '#0b1220' : '#ffffff'),
      paperSoft: graphCssColor(root, '--cfx-color-paper-soft', dark ? '#0d1728' : '#f8fbff'),
      card: graphCssColor(root, '--cfx-color-surface-solid', dark ? '#0f172a' : '#ffffff'),
      halo: graphCssColor(root, '--cfx-color-graph-halo', dark ? '#0b1220' : '#ffffff'),
      text: graphCssColor(root, '--cfx-color-graph-text', dark ? '#e5edf8' : '#334155'),
      muted: graphCssColor(root, '--cfx-color-graph-muted', dark ? '#a9b7ca' : '#64748b'),
      edge: graphCssColor(root, '--cfx-color-edge', dark ? '#63738b' : '#8796aa'),
      edgeLabel: graphCssColor(root, '--cfx-color-edge-label', dark ? '#d2dbea' : '#44546a'),
      clusterFill: graphCssColor(root, '--cfx-color-cluster-fill', dark ? 'rgba(7,89,133,.42)' : 'rgba(224,242,254,.84)'),
      clusterStroke: graphCssColor(root, '--cfx-color-cluster-stroke', dark ? '#38bdf8' : '#0284c7'),
      clusterText: graphCssColor(root, '--cfx-color-cluster-text', dark ? '#bae6fd' : '#075985'),
      selected: graphCssColor(root, '--cfx-color-selected', dark ? '#fbbf24' : '#d97706')
    };
  };
  const graphClusterColors = (root, cluster, palette) => {
    const status = attr(cluster.el, 'data-cfx-status').toLowerCase();
    if (status === 'healthy') return { stroke: '#22c55e', fill: palette.dark ? 'rgba(34,197,94,.18)' : 'rgba(34,197,94,.14)' };
    if (status === 'warning') return { stroke: '#f59e0b', fill: palette.dark ? 'rgba(245,158,11,.20)' : 'rgba(245,158,11,.16)' };
    if (status === 'critical') return { stroke: '#ef4444', fill: palette.dark ? 'rgba(239,68,68,.20)' : 'rgba(239,68,68,.16)' };
    return { stroke: palette.clusterStroke, fill: palette.clusterFill };
  };
  const graphLiteralColorRgba = (value) => {
    const source = String(value || '').trim();
    if (/^#(?:[0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})$/i.test(source)) {
      const hex = source.length <= 5 ? source.slice(1).split('').map(part => part + part).join('') : source.slice(1);
      return [parseInt(hex.slice(0, 2), 16), parseInt(hex.slice(2, 4), 16), parseInt(hex.slice(4, 6), 16), hex.length === 8 ? parseInt(hex.slice(6, 8), 16) / 255 : 1];
    }
    const match = source.match(/^rgba?\(([^)]+)\)$/i);
    if (!match) return null;
    const parts = match[1].trim().split(/\s*[,/]\s*|\s+/);
    if (parts.length < 3 || parts.length > 4 || parts.some(part => !/^[+-]?(?:\d*\.)?\d+%?$/.test(part))) return null;
    const channel = (part, maximum) => Math.max(0, Math.min(maximum, parseFloat(part) * (part.endsWith('%') ? maximum / 100 : 1)));
    return [channel(parts[0], 255), channel(parts[1], 255), channel(parts[2], 255), parts.length === 4 ? channel(parts[3], 1) : 1];
  };
  let graphColorContext = null;
  const graphColorRgba = (value) => {
    const source = String(value || '').trim();
    const literal = graphLiteralColorRgba(source);
    if (literal) return literal;
    if (!source || typeof document === 'undefined' || typeof document.createElement !== 'function') return null;
    try {
      graphColorContext ||= document.createElement('canvas').getContext('2d');
      if (!graphColorContext) return null;
      graphColorContext.fillStyle = '#010203';
      graphColorContext.fillStyle = source;
      const resolved = String(graphColorContext.fillStyle || '');
      if (resolved === '#010203') return null;
      return graphLiteralColorRgba(resolved);
    } catch {
      return null;
    }
  };
  const graphColorRgb = (value) => graphColorRgba(value)?.slice(0, 3) || null;
  const graphCompositeColor = (value, background) => {
    const rgba = graphColorRgba(value), paper = graphColorRgb(background);
    if (!rgba || !paper || rgba[3] === 1) return value;
    return `rgb(${rgba.slice(0, 3).map((channel, index) => Math.round(channel * rgba[3] + paper[index] * (1 - rgba[3]))).join(', ')})`;
  };
  const graphColorLuminance = (rgb) => {
    const linear = rgb.map(channel => {
      const value = Math.max(0, Math.min(255, channel)) / 255;
      return value <= .04045 ? value / 12.92 : Math.pow((value + .055) / 1.055, 2.4);
    });
    return linear[0] * .2126 + linear[1] * .7152 + linear[2] * .0722;
  };
  const graphColorContrast = (first, second) => {
    const a = graphColorRgb(graphCompositeColor(first, second)), b = graphColorRgb(second);
    if (!a || !b) return Number.POSITIVE_INFINITY;
    const firstLuminance = graphColorLuminance(a), secondLuminance = graphColorLuminance(b);
    return (Math.max(firstLuminance, secondLuminance) + .05) / (Math.min(firstLuminance, secondLuminance) + .05);
  };
  const graphAdaptiveTextColor = (root, requested, fallback) => {
    const value = String(requested || '').trim();
    if (!value) return fallback;
    return graphColorContrast(value, graphThemePalette(root).paper) >= 4.5 ? value : fallback;
  };
  const graphNodeBackground = (node, palette) => attr(node, 'data-node-background-color') ||
    (attr(node, 'data-node-card') === 'true' || metadataDetail(node)['topology.backgroundSource'] === 'theme' ? palette.card : '');
  const graphNodeIconColor = (root, node, palette, fill) => {
    const card = attr(node, 'data-node-card') === 'true';
    const surface = fill || graphNodeBackground(node, palette) || '#2563eb';
    const background = graphCompositeColor(surface, palette.paper);
    const preferred = card ? attr(node, 'data-node-border-color') || palette.text : '#ffffff';
    if (graphColorContrast(preferred, background) >= 4.5) return preferred;
    return graphColorContrast('#000000', background) >= graphColorContrast('#ffffff', background) ? '#000000' : '#ffffff';
  };
  const graphReadableNodeColors = (root, node, palette) => {
    const card = attr(node, 'data-node-card') === 'true';
    const requestedBackground = card ? graphNodeBackground(node, palette) : attr(node, 'data-node-label-background-color');
    const surface = graphColorRgba(requestedBackground) ? requestedBackground : card ? palette.card : palette.paper;
    const background = graphCompositeColor(surface, palette.paper);
    const preferred = attr(node, 'data-node-label-color');
    const choose = (requested, fallback) => {
      const candidates = [requested, fallback, '#f8fafc', '#0f172a']
        .map(value => String(value || '').trim())
        .filter((value, index, values) => value && graphColorRgb(value) && values.indexOf(value) === index);
      if (candidates.length === 0) return fallback;
      if (candidates[0] === String(requested || '').trim() && graphColorContrast(candidates[0], background) >= 4.5) return candidates[0];
      return candidates.sort((left, right) => graphColorContrast(right, background) - graphColorContrast(left, background))[0];
    };
    return {
      label: choose(preferred, palette.text),
      secondary: choose(palette.muted, palette.muted),
      halo: background
    };
  };
  const graphTopologyStatusAccent = (root, node) => {
    const color = metadataDetail(node)['topology.accentSource'] === 'status'
      ? metadataDetail(root)['topology.statusAccent.' + attr(node, 'data-cfx-status').toLowerCase() + '.' + (graphThemePalette(root).dark ? 'dark' : 'light')] : null;
    if (color) node.style?.setProperty('--cfx-topology-status-accent', color);
    else node.style?.removeProperty('--cfx-topology-status-accent');
    return color;
  };
  const syncSvgThemeColors = (root) => {
    const palette = graphThemePalette(root);
    const physical = (selector) => Array.from(root.querySelectorAll(selector));
    const nodeDetails = new Map(physical('[data-cfx-role="graph-node-details"]').map(details => [attr(details, 'data-node-details-for'), details]));
    physical('[data-cfx-role="graph-node"]').forEach(node => {
      graphTopologyStatusAccent(root, node);
      const fill = graphNodeBackground(node, palette);
      if (fill) {
        node.style.setProperty('--cfx-node-fill', fill);
        node.firstElementChild?.style.setProperty('--cfx-node-fill', fill);
      } else {
        node.style.removeProperty('--cfx-node-fill');
        node.firstElementChild?.style.removeProperty('--cfx-node-fill');
      }
      const colors = graphReadableNodeColors(root, node, palette);
      node.querySelector('.cfx-graph-node-icon')?.style.setProperty('--cfx-node-icon-adaptive', graphNodeIconColor(root, node, palette, fill));
      node.style.setProperty('--cfx-node-label-adaptive', colors.label);
      node.style.setProperty('--cfx-node-secondary-adaptive', colors.secondary);
      node.style.setProperty('--cfx-node-label-halo', colors.halo);
      const details = nodeDetails.get(attr(node, 'data-node-id'));
      details?.style.setProperty('--cfx-node-label-adaptive', colors.label);
      details?.style.setProperty('--cfx-node-secondary-adaptive', colors.secondary);
      details?.style.setProperty('--cfx-node-label-halo', colors.halo);
    });
    const edgeLabels = new Map(physical('[data-cfx-role="graph-edge-label"]').map(label => [attr(label, 'data-edge-label-for'), label]));
    physical('[data-cfx-role="graph-edge"]').forEach(edge => edgeLabels.get(attr(edge, 'data-edge-id'))?.style.setProperty('--cfx-edge-label-adaptive', graphAdaptiveTextColor(root, attr(edge, 'data-edge-label-color'), palette.edgeLabel)));
  };
  const graphPrefersReducedMotion = (root) => attr(root, 'data-cfx-graph-reduced-motion') === 'true' || graphReducedMotionMedia?.matches === true;
  const graphThemeText = (root, mode, lower = false) => uiText(root, 'GraphTheme' + mode[0].toUpperCase() + mode.slice(1) + (lower ? 'Lowercase' : ''), lower ? mode : mode[0].toUpperCase() + mode.slice(1));
  const syncGraphThemeControl = (root, mode, active) => {
    const button = root.querySelector("[data-cfx-graph-action='theme']");
    if (!button) return;
    const label = button.querySelector('.cfx-graph-tool-label');
    const visible = graphThemeText(root, mode);
    const next = graphThemeModes[(graphThemeModes.indexOf(mode) + 1) % graphThemeModes.length];
    if (label) label.textContent = visible;
    button.setAttribute('aria-label', uiText(root, 'GraphThemeInstruction', 'Color theme: {current}. Activate to use {next} theme.', { current: visible, next: graphThemeText(root, next, true) }));
    button.setAttribute('data-cfx-tooltip', uiText(root, 'GraphThemeTooltip', 'Color theme: {current} ({active} colors)', { current: visible, active: graphThemeText(root, active, true) }));
    button.setAttribute('data-cfx-graph-theme-mode', mode);
  };
  const syncGraphThemeState = (root, state) => {
    if (!state) return;
    const palette = graphThemePalette(root);
    state.nodes.forEach(node => {
      // Authored attributes remain canonical for patches, history and exports.
      // Theme-derived paint lives only in the render state and SVG custom property.
      const statusAccent = graphTopologyStatusAccent(root, node.el);
      if (statusAccent) node.borderColor = statusAccent;
      node.backgroundColor = graphNodeBackground(node.el, palette);
    });
    // Retain live positions and physics ownership; only the theme-derived paint changes.
    root.__cfxGraphEdgeMesh = null;
  };
  const redrawGraphTheme = (root) => {
    const state = root.__cfxGraphState;
    syncGraphThemeState(root, state);
    syncSvgThemeColors(root);
    if (!state) return;
    drawCanvas(root, state);
    if (typeof updateOverview === 'function') updateOverview(root, state);
  };
  const setGraphTheme = (root, requested, options) => {
    const mode = graphThemeModes.includes(String(requested || '').toLowerCase()) ? String(requested).toLowerCase() : 'system';
    const active = graphThemeActive(mode);
    root.setAttribute('data-cfx-graph-theme', mode);
    root.setAttribute('data-cfx-graph-theme-active', active);
    const shell = root.closest('.cfx-graph-shell');
    if (shell) shell.classList.toggle('cfx-graph-page-dark', active === 'dark');
    syncGraphThemeControl(root, mode, active);
    if (options?.persist !== false && attr(root, 'data-cfx-graph-theme-persist') !== 'false') persistGraphTheme(mode);
    redrawGraphTheme(root);
    const detail = { graphId: attr(root, 'data-cfx-graph-id'), mode, active };
    if (options?.announce !== false) {
      const announcer = root.querySelector('[data-cfx-role="graph-announcer"]');
      if (announcer) announcer.textContent = uiText(root, 'GraphThemeEnabled', '{active} color theme enabled.', { active: graphThemeText(root, active) });
    }
    emit(root, 'cfxgraphthemechange', detail);
    return detail;
  };
  const syncGraphAccessibilityPreferences = (root) => {
    root.setAttribute('data-cfx-graph-reduced-motion', graphReducedMotionMedia?.matches ? 'true' : 'false');
    root.setAttribute('data-cfx-graph-forced-colors', graphForcedColorsMedia?.matches ? 'true' : 'false');
  };
  const bindGraphTheme = (root) => {
    const configured = graphThemeMode(root);
    const stored = configured === 'system' && attr(root, 'data-cfx-graph-theme-persist') !== 'false' ? graphThemeStored() : '';
    syncGraphAccessibilityPreferences(root);
    setGraphTheme(root, stored || configured, { persist: false, announce: false });
    listenGraph(root, root.querySelector("[data-cfx-graph-action='theme']"), 'click', () => {
      const current = graphThemeMode(root);
      setGraphTheme(root, graphThemeModes[(graphThemeModes.indexOf(current) + 1) % graphThemeModes.length]);
    });
    const syncSystemTheme = () => {
      syncGraphAccessibilityPreferences(root);
      if (graphThemeMode(root) === 'system') setGraphTheme(root, 'system', { persist: false, announce: false });
      else redrawGraphTheme(root);
    };
    listenGraph(root, graphThemeMedia, 'change', syncSystemTheme);
    listenGraph(root, graphReducedMotionMedia, 'change', syncSystemTheme);
    listenGraph(root, graphForcedColorsMedia, 'change', syncSystemTheme);
  };
