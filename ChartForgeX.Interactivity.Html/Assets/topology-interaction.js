window[Symbol.for('ChartForgeX.uiText')] ||= (root, key, text, values) => {
  const source = root?.dataset.cfxUi || '';
  let bundle = root?._cfxUi;
  if (!bundle || bundle.source !== source) {
    let messages;
    try { messages = source ? JSON.parse(source) : {}; } catch { messages = {}; }
    bundle = { source, messages };
    if (root) root._cfxUi = bundle;
  }
  const value = bundle.messages?.[key];
  if (typeof value === 'string') text = value;
  return values ? text.replace(/\{([^{}]+)\}/g, (token, name) => Object.prototype.hasOwnProperty.call(values, name) ? String(values[name]) : token) : text;
};
// Strict CSP: runtimes turn HtmlStrictStyles' cfx-s-* classes back into inline styles through the CSSOM when they mount.
window[Symbol.for('ChartForgeX.strictStyles')] ||= (() => {
  const pattern = /^\.(cfx-s-[0-9a-f]{12})\.\1\.\1$/, cache = new WeakMap();
  const rulesOf = sheet => {
    if (!cache.has(sheet)) {
      const rules = new Map();
      const index = list => {
        for (const rule of list) {
          // Conditional imports stay class-based.
          if (rule.styleSheet) { if (!rule.media?.length && !rule.supportsText && rule.layerName == null) try { index(rule.styleSheet.cssRules); } catch { } continue; }
          const match = pattern.exec(rule.selectorText || ''); if (match) rules.set(match[1], rule.style);
        }
      };
      try { index(sheet.cssRules); } catch { }
      cache.set(sheet, rules);
    }
    return cache.get(sheet);
  };
  return (root, css) => {
    if (!root?.querySelectorAll) return;
    // Adaptive drawings wait in templates, which querySelectorAll does not enter.
    const nodes = root.matches?.('[class*="cfx-s-"]') ? [root] : [];
    const collect = scope => {
      nodes.push(...scope.querySelectorAll('[class*="cfx-s-"]'));
      for (const template of scope.querySelectorAll('template')) collect(template.content);
    };
    collect(root);
    if (!nodes.length) return;
    const sources = [];
    if (css) try { const sheet = new CSSStyleSheet(); sheet.replaceSync(css); sources.push(rulesOf(sheet)); } catch { }
    const offset = sources.length, sheets = [];
    let reindexed = false;
    for (const owner of new Set([root.getRootNode(), root.ownerDocument, document])) sheets.push(...(owner?.styleSheets || []), ...(owner?.adoptedStyleSheets || []));
    sources.push(...sheets.map(rulesOf));
    for (const node of nodes) {
      for (const name of [...node.classList]) {
        if (!name.startsWith('cfx-s-')) continue;
        // Index again for rules inserted later.
        if (!reindexed && !sources.some(rules => rules.has(name))) {
          reindexed = true;
          sheets.forEach((sheet, index) => { cache.delete(sheet); sources[offset + index] = rulesOf(sheet); });
        }
        const declarations = sources.find(rules => rules.has(name))?.get(name);
        if (!declarations) continue;
        // Host inline values win, as over the class.
        for (const property of declarations)
          if (!node.style.getPropertyValue(property)) node.style.setProperty(property, declarations.getPropertyValue(property), declarations.getPropertyPriority(property));
        node.classList.remove(name);
      }
      if (!node.classList.length) node.removeAttribute('class');
    }
  };
})();
// Region presentation bindings share the adapter's mount/dispose lifetime and public event contract.
(() => {
  window[Symbol.for('ChartForgeX.topologyRegions')] = (wrapper, lifetime) => {
    const listen = (target, type, handler) => lifetime.listen(target, type, handler);
    const roots = [...wrapper.querySelectorAll('.cfx-topo')];
    const nodes = [...wrapper.querySelectorAll('[data-cfx-role="topology-node"]')];
    const tip = document.createElement('div');
    tip.className = 'cfx-region-tip'; tip.hidden = true; tip.setAttribute('role', 'tooltip');
    wrapper.append(tip); lifetime.own(() => tip.remove());
    const visible = element => element.getBoundingClientRect().width > 0;
    let current = null;
    const prefixed = (element, prefix) => Object.fromEntries([...element.attributes].filter(attribute => attribute.name.startsWith(prefix))
      .map(attribute => [attribute.name.slice(prefix.length).replace(/-([a-z0-9])/g, (_, letter) => letter.toUpperCase()), attribute.value]));
    const data = element => {
      const kind = element.hasAttribute('data-node-id') ? 'node' : 'edge';
      return { chartId: wrapper.dataset.chartId, kind, id: element.getAttribute(`data-${kind}-id`),
        label: element.getAttribute(`data-${kind}-label`) || '', subtitle: element.dataset.nodeSubtitle || '',
        sourceNodeId: element.dataset.sourceNodeId, targetNodeId: element.dataset.targetNodeId,
        sourceGroupId:element.dataset.sourceGroupId, targetGroupId:element.dataset.targetGroupId,
        groupId:element.dataset.groupId, groupLabel:element.dataset.groupLabel,
        nodeKind:element.dataset.nodeKind, edgeKind:element.dataset.edgeKind, direction:element.dataset.direction,
        accessibleName: element.getAttribute('aria-label') || element.getAttribute('data-cfx-description') || '', healthRing: kind === 'node',
        status: element.dataset.cfxStatus || '', metadata:prefixed(element,'data-cfx-meta-'), metrics:prefixed(element,'data-cfx-metric-') };
    };
    const emit = (name, element) => wrapper.dispatchEvent(new CustomEvent(name, { bubbles:true, composed:true, detail:data(element) }));
    const clear = () => {
      roots.forEach(root => { root.classList.remove('dimming'); root.querySelectorAll('.lit,.focus').forEach(part => part.classList.remove('lit','focus')); });
      current = null; tip.hidden = true;
    };
    lifetime.own(clear);
    const show = (element, x, y, keyboard = false) => {
      clear(); current = element;
      const root = element.closest('.cfx-topo');
      if (element.hasAttribute('data-node-id')) {
        root.classList.add('dimming'); element.classList.add('lit');
        if (keyboard) element.classList.add('focus');
        const id = element.dataset.nodeId;
        root.querySelectorAll('[data-a],[data-source-node-id]').forEach(edge => {
          if ((edge.dataset.a || edge.dataset.sourceNodeId) === id || (edge.dataset.b || edge.dataset.targetNodeId) === id) {
            edge.classList.add('lit');
            const other = (edge.dataset.a || edge.dataset.sourceNodeId) === id ? (edge.dataset.b || edge.dataset.targetNodeId) : (edge.dataset.a || edge.dataset.sourceNodeId);
            root.querySelectorAll('[data-node-id]').forEach(node => { if (node.dataset.nodeId === other) node.classList.add('lit'); });
          }
        });
      }
      const title = document.createElement('b'); title.textContent = data(element).label;
      const details = document.createElement('small'); details.textContent = element.dataset.regionTip || title.textContent;
      tip.replaceChildren(title, details); tip.hidden = false;
      const bounds = tip.getBoundingClientRect();
      tip.style.left = Math.max(8, Math.min(innerWidth - bounds.width - 8, x + 14)) + 'px';
      tip.style.top = Math.max(8, Math.min(innerHeight - bounds.height - 8, y + 14)) + 'px';
      emit('cfx-topology-hover', element);
    };
    const select = element => {
      wrapper.querySelectorAll('[aria-selected]').forEach(part => part.removeAttribute('aria-selected'));
      const selected = data(element);
      wrapper.querySelectorAll('[data-cfx-role="topology-node"],[data-cfx-role="topology-edge"]').forEach(part => {
        const candidate = data(part);
        if (candidate.kind === selected.kind && candidate.id === selected.id) part.setAttribute('aria-selected','true');
      });
      emit('cfx-topology-select', element);
      emit(element.hasAttribute('data-node-id') ? 'node:select' : 'edge:select', element);
    };
    wrapper.querySelectorAll('[data-cfx-role="topology-node"],[data-cfx-role="topology-edge"]').forEach(element => {
      element.setAttribute('tabindex','-1');
      // Keyboard focus reaches nodes and edges, so promote the static description to their accessible name.
      if (!element.hasAttribute('aria-label') && element.hasAttribute('data-cfx-description')) element.setAttribute('aria-label',element.getAttribute('data-cfx-description'));
      listen(element,'pointerenter', event => show(element,event.clientX,event.clientY));
      listen(element,'pointerleave',clear);
      listen(element,'click', () => select(element));
      const path = element.querySelector('path');
      if (path && element.hasAttribute('data-edge-id')) {
        const width = Number(path.getAttribute('stroke-width') || 3);
        listen(element,'pointerenter', () => path.setAttribute('stroke-width', String(width + 1)));
        listen(element,'pointerleave', () => path.setAttribute('stroke-width', String(width)));
      }
    });
    const refresh = () => {
      const bands = [...wrapper.querySelectorAll('[data-cfx-region-band]')];
      if (bands.length) {
        const width = wrapper.getBoundingClientRect().width;
        const active = bands.filter(band => Number(band.dataset.cfxRegionBand) <= width + 1).sort((a,b) => Number(b.dataset.cfxRegionBand) - Number(a.dataset.cfxRegionBand))[0] || bands[0];
        bands.forEach(band => band.style.display = width >= 640 && band === active ? 'block' : 'none');
        const mobile = wrapper.querySelector('.cfx-region-mobile');
        if (mobile) mobile.style.display = width < 640 ? 'block' : 'none';
      }
      roots.forEach(root => root.closest('svg').setAttribute('tabindex', visible(root) ? '0' : '-1'));
    };
    const observer = new ResizeObserver(() => { clear(); refresh(); });
    observer.observe(wrapper); lifetime.own(() => observer.disconnect()); refresh();
    roots.forEach(root => {
      const svg = root.closest('svg');
      listen(svg,'focus', event => {
        if (event.target !== svg) return;
        const node = nodes.find(node => root.contains(node));
        if (node) { const bounds = node.getBoundingClientRect(); show(node,bounds.right,bounds.top,true); }
      });
      listen(svg,'keydown', event => {
        if (event.key === 'Escape') { clear(); event.preventDefault(); return; }
        if (event.key === 'Enter' || event.key === ' ') { if (current) { select(current); event.preventDefault(); } return; }
        const vector = {ArrowRight:[1,0],ArrowLeft:[-1,0],ArrowDown:[0,1],ArrowUp:[0,-1]}[event.key];
        if (!vector) return;
        event.preventDefault();
        const candidates = nodes.filter(node => root.contains(node));
        const origin = current && current.hasAttribute('data-node-id') ? current : candidates[0];
        if (!origin) return;
        const x = Number(origin.dataset.nodeX); const y = Number(origin.dataset.nodeY);
        const next = candidates.filter(node => node !== origin).map(node => {
          const dx = Number(node.dataset.nodeX) - x; const dy = Number(node.dataset.nodeY) - y;
          const along = dx * vector[0] + dy * vector[1]; const cross = Math.abs(dx * vector[1] - dy * vector[0]);
          return {node,along,score:Math.hypot(dx,dy) + cross * 2};
        }).filter(candidate => candidate.along > 1).sort((a,b) => a.score - b.score)[0]?.node;
        if (next) { next.focus(); const bounds = next.getBoundingClientRect(); show(next,bounds.right,bounds.top,true); }
      });
      listen(svg,'focusout', event => { if (!svg.contains(event.relatedTarget)) clear(); });
    });
    listen(wrapper,'cfx-topology-clear-selection',clear);
    listen(wrapper,'cfx-topology-set-selection',event => {
      const request = event.detail || {};
      const element = nodes.find(node => visible(node) && node.dataset.nodeId === (request.nodeId || request.id));
      if (element) select(element);
    });
    listen(wrapper,'cfx-topology-update-tones',event => {
      const updates = event.detail?.nodes || [];
      // Updating a tone preserves all prepared coordinates. Membership changes require a host rerender.
      for (const update of updates) nodes.filter(node => node.dataset.nodeId === update.id).forEach(node => {
        const tone = {Healthy:'tone-good',Warning:'tone-warn',Critical:'tone-bad',Unknown:'tone-neutral',Disabled:'tone-neutral'}[update.status];
        if (!tone) return;
        node.classList.remove('tone-good','tone-warn','tone-bad','tone-info','tone-neutral','tone-muted','tone-named'); node.classList.add(tone);
        node.dataset.cfxStatus = update.status;
        node.dataset.regionTip = [node.dataset.nodeLabel,node.dataset.nodeSubtitle,node.dataset.nodeBadgeMeanings,update.statusText || update.status].filter(Boolean).join(' · ');
        if (node.dataset.regionGeneratedName === 'true') node.setAttribute('aria-label',node.dataset.regionTip);
      });
    });
  };
})();
(() => {
  const selector = '.cfx-topology-wrapper[data-cfx-interactive="true"]';
  const mountForPrefix = root => {
    const wrappers = root?.matches?.(selector) ? [root] : Array.from((root || document).querySelectorAll(selector));
    for (const wrapper of wrappers) {
    if (wrapper.getAttribute('data-cfx-runtime-bound') === 'true') continue;
    window[Symbol.for('ChartForgeX.strictStyles')]?.(wrapper);
    const lifetime = window[Symbol.for('ChartForgeX.adapterLifetimes')].create(wrapper, 'topology:' + selector);
    window[Symbol.for('ChartForgeX.nativeTextExport')].mount(wrapper, release => lifetime.own(release));
    const listen = (target, name, listener, options) => lifetime.listen(target, name, listener, options);
    lifetime.own(() => wrapper.removeAttribute('data-cfx-runtime-bound'));
    wrapper.setAttribute('data-cfx-runtime-bound', 'true');
    if (wrapper.hasAttribute('data-cfx-region-chart')) {
      window[Symbol.for('ChartForgeX.topologyRegions')](wrapper, lifetime);
      continue;
    }
    const uiText = (message, fallback, values) => window[Symbol.for('ChartForgeX.uiText')](wrapper, message, fallback, values);
    const selectables = '[data-cfx-role="topology-node"],[data-cfx-role="topology-edge"],[data-cfx-role="topology-group"]';
    // Edge labels and value chips are painted apart from their route but follow its visibility and emphasis.
    const edgeAnnotationSelector = '[data-cfx-role="topology-edge-label"],[data-cfx-role="topology-edge-chip"]';
    const viewportControls = wrapper.getAttribute('data-cfx-viewport-controls') === 'true';
    const exportControls = wrapper.getAttribute('data-cfx-export-controls') === 'true';
    const fullscreenControl = wrapper.getAttribute('data-cfx-fullscreen-control') === 'true';
    const scenarioControls = wrapper.getAttribute('data-cfx-scenario-controls') === 'true';
    const scenarioControlMode = wrapper.getAttribute('data-cfx-scenario-control-mode') || 'buttons';
    const forceGraphControls = wrapper.getAttribute('data-cfx-force-graph-controls') === 'true';
    const scenarioUrlState = wrapper.getAttribute('data-cfx-scenario-url-state') === 'true';
    const scenarioPanel = wrapper.querySelector('[data-cfx-topology-scenario-panel]');
    const selectionPanel = wrapper.querySelector('[data-cfx-topology-selection-panel]');
    const forceGraphPanel = wrapper.querySelector('[data-cfx-force-graph-panel]');
    const syncEnabled = wrapper.getAttribute('data-cfx-sync-enabled') === 'true';
    const syncGroup = wrapper.getAttribute('data-cfx-sync-group') || '';
    const viewport = wrapper.querySelector('.cfx-topology-viewport') || wrapper;
    const topologyRoot = wrapper.querySelector('[data-cfx-role="topology"]');
    const topologySvg = () => {
      const root = wrapper.querySelector('[data-cfx-role="topology"]');
      return root ? root.closest('svg') : (viewport.querySelector(':scope > svg') || wrapper.querySelector('svg'));
    };
    const narrowSvg = topologySvg();
    if (narrowSvg?.viewBox?.baseVal?.height > 0) wrapper.style.setProperty('--cfx-topology-aspect', String(narrowSvg.viewBox.baseVal.width / narrowSvg.viewBox.baseVal.height));
    let applyingSync = false;
    let scenarioPlayback = null;
    let forceGraphMotionTimer = null;
    // A fragment rendered before placements had keys of their own keeps the chart id's key as its placement key.
    const placementFamily = wrapper.hasAttribute('data-cfx-key') ? 'data-cfx-key' : 'data-chart-id';
    // Both drawings of an adaptive chart keep their own placement key but share one name in the address, so a link copied
    // from either restores the scenario and step on the other.
    const scenarioUrlPlacement = from => from === 'data-cfx-key' && wrapper.hasAttribute('data-cfx-scenario-url-key') ? attr(wrapper, 'data-cfx-scenario-url-key') : attr(wrapper, from);
    const scenarioUrlKey = (name, from = placementFamily) => {
      const chartId = scenarioUrlPlacement(from).replace(/[^a-z0-9_.-]+/gi, '-').replace(/^-+|-+$/g, '') || 'topology';
      return (from === 'data-cfx-key' ? 'cfxk-' : 'cfx-') + chartId + '-' + name;
    };
    // Scenario and step come from one set of keys: the placement's, else an older link's keyed by the chart id, else plain.
    // An older link, keyed by the chart id or plain, stays in the address for every placement that reads it; a placement
    // that clears its scenario keeps an empty key of its own, so the older link no longer speaks for it.
    const scenarioUrlName = (params, name) => { const from = ['data-cfx-key', 'data-chart-id'].filter(f => wrapper.hasAttribute(f)).find(f => params.has(scenarioUrlKey('scenario', f)) || params.has(scenarioUrlKey('scenarioStep', f))); return from ? scenarioUrlKey(name, from) : name; };
    // null when the address says nothing; an empty value is a selection the reader cleared.
    const scenarioUrlParam = name => scenarioUrlState ? (() => { try { const params = new URL(window.location.href).searchParams; const key = scenarioUrlName(params, name); return params.has(key) ? params.get(key) : null; } catch { return null; } })() : null;
    const syncScenarioUrl = (scenarioId, stepIndex) => {
      if (!scenarioUrlState || !window.history || !window.history.replaceState) return;
      try { const url = new URL(window.location.href); const scenarioKey = scenarioUrlKey('scenario'); const stepKey = scenarioUrlKey('scenarioStep'); const older = (placementFamily !== 'data-chart-id' && (url.searchParams.has(scenarioUrlKey('scenario', 'data-chart-id')) || url.searchParams.has(scenarioUrlKey('scenarioStep', 'data-chart-id')))) || url.searchParams.has('scenario') || url.searchParams.has('scenarioStep'); scenarioId || older ? url.searchParams.set(scenarioKey, scenarioId || '') : url.searchParams.delete(scenarioKey); stepIndex === undefined || stepIndex === null || stepIndex === '' ? url.searchParams.delete(stepKey) : url.searchParams.set(stepKey, stepIndex); window.history.replaceState(window.history.state, '', url); } catch { }
    };
    const attr = (element, name) => element.getAttribute(name) || '';
    // A linked node, edge or group sits inside its own link, which keeps its link semantics; focus, clicks and keys on the
    // link act for the element inside it.
    const elementLinks = 'a[data-cfx-role="topology-node-host"],a[data-cfx-role="topology-edge-host"],a[data-cfx-role="topology-group-host"]';
    const nodeLink = element => {
      const host = element?.closest?.(elementLinks);
      return host && wrapper.contains(host) && host.querySelector(selectables) === element ? host : null;
    };
    const ownerOf = target => !(target instanceof Element) ? null
      : target.closest(selectables) || (target.matches(elementLinks) ? target.querySelector(selectables) : null);
    // Gives back a tab stop the live page took away, for a downloaded diagram and when the runtime lets go.
    const restoreTabOrder = element => {
      const original = element.getAttribute('data-cfx-live-tabindex');
      if (original) element.setAttribute('tabindex', original); else element.removeAttribute('tabindex');
      element.removeAttribute('data-cfx-live-tabindex');
    };
    // A node a filter hides can't take focus, as on a hidden element; its link, still in the document, mustn't either.
    const focusNode = element => {
      const link = nodeLink(element);
      if (link && nodeHidden(element)) return;
      const target = link || element;
      if (target?.focus) target.focus({ preventScroll: true });
    };
    const toCamel = value => value.replace(/-([a-z0-9])/g, (_, ch) => ch.toUpperCase());
    const collectPrefixed = (element, prefix) => {
      const values = {};
      for (const attribute of element.attributes) {
        if (attribute.name.startsWith(prefix)) values[toCamel(attribute.name.slice(prefix.length))] = attribute.value;
      }
      return values;
    };
    const unique = values => Array.from(new Set(values.filter(value => value)));
    const scenarioIdTokens = value => unique(String(value || '').split(/[,\s]+/).map(item => item.trim()));
    const scenarioIds = element => (attr(element, 'data-scenario-ids') || '').split(/\s+/).filter(value => value);
    const scenarioStepIndices = (element, scenarioId) => (attr(element, 'data-scenario-step-indices') || '').split(/\s+/).filter(value => value.startsWith(scenarioId + ':')).flatMap(value => value.slice(scenarioId.length + 1).split(',').filter(index => index));
    const findScenarioButton = scenarioId => Array.from(wrapper.querySelectorAll('[data-cfx-topology-scenario],[data-cfx-topology-scenario-toggle]')).find(button => (attr(button, 'data-cfx-topology-scenario') || attr(button, 'data-cfx-topology-scenario-toggle')) === scenarioId) || null;
    const scenarioSummaries = () => {
      try {
        const summaries = JSON.parse(attr(topologyRoot || wrapper, 'data-cfx-scenarios') || '[]');
        return Array.isArray(summaries) ? summaries : [];
      } catch {
        return [];
      }
    };
    const findScenarioSummary = scenarioId => scenarioSummaries().find(scenario => scenario && scenario.id === scenarioId) || null;
    const scenarioSteps = button => {
      try {
        const steps = JSON.parse(attr(button, 'data-cfx-scenario-steps') || '[]');
        return Array.isArray(steps) ? steps : [];
      } catch {
        return [];
      }
    };
    const scenarioMetadata = button => {
      try {
        const metadata = JSON.parse(attr(button, 'data-cfx-scenario-metadata') || '{}');
        return metadata && typeof metadata === 'object' && !Array.isArray(metadata) ? metadata : {};
      } catch {
        return {};
      }
    };
    const scenarioRoute = scenarioId => {
      if (!scenarioId) return null;
      const scenarioButton = findScenarioButton(scenarioId);
      const scenarioSummary = scenarioButton ? null : findScenarioSummary(scenarioId);
      if (!scenarioButton && !scenarioSummary) return null;
      const steps = scenarioButton ? scenarioSteps(scenarioButton) : (Array.isArray(scenarioSummary.steps) ? scenarioSummary.steps : []);
      const metadata = scenarioButton ? scenarioMetadata(scenarioButton) : (scenarioSummary.metadata && typeof scenarioSummary.metadata === 'object' && !Array.isArray(scenarioSummary.metadata) ? scenarioSummary.metadata : {});
      const nodeIds = new Set();
      const edgeIds = new Set();
      const groupIds = new Set();
      wrapper.querySelectorAll('[data-cfx-role="topology-node"][data-scenario-ids]').forEach(node => {
        if (!scenarioIds(node).includes(scenarioId)) return;
        nodeIds.add(attr(node, 'data-node-id'));
        groupIds.add(attr(node, 'data-group-id'));
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-edge"][data-scenario-ids]').forEach(edge => {
        if (!scenarioIds(edge).includes(scenarioId)) return;
        edgeIds.add(attr(edge, 'data-edge-id'));
        nodeIds.add(attr(edge, 'data-source-node-id'));
        nodeIds.add(attr(edge, 'data-target-node-id'));
        groupIds.add(attr(edge, 'data-source-group-id'));
        groupIds.add(attr(edge, 'data-target-group-id'));
      });
      return {
        scenarioId,
        button: scenarioButton,
        label: scenarioButton ? attr(scenarioButton, 'data-cfx-scenario-label') || scenarioButton.textContent.trim() : scenarioSummary.label || scenarioId,
        description: scenarioButton ? attr(scenarioButton, 'data-cfx-scenario-description') : scenarioSummary.description || '',
        color: scenarioButton ? attr(scenarioButton, 'data-cfx-scenario-color') : scenarioSummary.color || '',
        colorInk: scenarioButton ? (scenarioButton.style.getPropertyValue('--cfx-topology-scenario-ink') || scenarioButton.parentElement.style.getPropertyValue('--cfx-topology-scenario-ink')) : scenarioSummary.colorInk || '',
        stepCount: scenarioButton ? Number(attr(scenarioButton, 'data-cfx-scenario-step-count') || '0') : Number(scenarioSummary.stepCount || steps.length || 0),
        playbackDelayMilliseconds: scenarioButton ? Number(attr(scenarioButton, 'data-cfx-scenario-playback-delay') || '900') : Number(scenarioSummary.playbackDelayMilliseconds || 900),
        loopPlayback: scenarioButton ? attr(scenarioButton, 'data-cfx-scenario-loop') === 'true' : scenarioSummary.loopPlayback === true,
        autoPlay: scenarioButton ? attr(scenarioButton, 'data-cfx-scenario-autoplay') === 'true' : scenarioSummary.autoPlay === true,
        focusMode: scenarioButton ? attr(scenarioButton, 'data-cfx-scenario-focus-mode') || 'highlight' : scenarioSummary.focusMode || 'highlight',
        metadata,
        steps,
        nodeIds,
        edgeIds,
        groupIds
      };
    };
    const renderScenarioPanel = (route, enableStepNavigation = true) => {
      if (!scenarioPanel) return;
      const title = scenarioPanel.querySelector('[data-cfx-scenario-panel-title]');
      const meta = scenarioPanel.querySelector('[data-cfx-scenario-panel-meta]');
      const stepsList = scenarioPanel.querySelector('[data-cfx-scenario-panel-steps]');
      const scrubber = scenarioPanel.querySelector('[data-cfx-scenario-scrubber]');
      if (!route) {
        scenarioPanel.removeAttribute('data-cfx-panel-active-scenario');
        scenarioPanel.style.removeProperty('--cfx-topology-scenario-color');
        scenarioPanel.style.removeProperty('--cfx-topology-scenario-ink');
        if (title) title.textContent = uiText('All', 'All');
        if (meta) meta.textContent = uiText('TopologyAllRoutesVisible', 'All topology routes visible');
        if (stepsList) stepsList.replaceChildren();
        if (scrubber) { scrubber.disabled = true; scrubber.max = '1'; scrubber.value = '1'; }
        return;
      }

      scenarioPanel.setAttribute('data-cfx-panel-active-scenario', route.scenarioId);
      if (route.color) scenarioPanel.style.setProperty('--cfx-topology-scenario-color', route.color);
      else scenarioPanel.style.removeProperty('--cfx-topology-scenario-color');
      if (route.colorInk) scenarioPanel.style.setProperty('--cfx-topology-scenario-ink', route.colorInk);
      else scenarioPanel.style.removeProperty('--cfx-topology-scenario-ink');
      if (title) title.textContent = route.label || route.scenarioId;
      if (meta) {
        const metadata = Object.entries(route.metadata).slice(0, 2).map(([key, value]) => key + ': ' + value);
        const summary = [route.description, route.stepCount ? uiText('Steps', '{count} steps', { count: route.stepCount }) : '', ...metadata].filter(value => value);
        meta.textContent = summary.join(' / ');
      }
      if (stepsList) {
        stepsList.replaceChildren();
        route.steps.forEach(step => {
          const item = document.createElement('li');
          item.setAttribute('data-cfx-scenario-step-kind', step.kind || '');
          item.setAttribute('data-cfx-scenario-step-id', step.id || '');
          item.setAttribute('data-cfx-scenario-step-index', String((Number(step.index) || 0) + 1));
          if (enableStepNavigation) {
            item.setAttribute('role', 'button');
            item.setAttribute('tabindex', '0');
          }
          item.textContent = step.label || step.id || '';
          if (step.source) item.title = stepSummary(step);
          if (step.interaction) item.setAttribute('data-cfx-scenario-step-interaction', step.interaction);
          stepsList.appendChild(item);
        });
      }
      if (scrubber) { scrubber.disabled = !enableStepNavigation || !route.steps.length; scrubber.max = String(Math.max(1, route.steps.length)); scrubber.value = '1'; }
    };
    const scenarioPayload = scenarioPanel ? scenarioPanel.querySelector('[data-cfx-scenario-payload]') : null;
    const interactionText = value => ({ request: uiText('ScenarioRequest', 'request'), message: uiText('ScenarioMessage', 'message'), response: uiText('ScenarioResponse', 'response'), failure: uiText('ScenarioFailure', 'failed call') }[value] || '');
    const stepSummary = step => [step.target ? (step.source || '') + ' \u2192 ' + step.target : step.source || '', interactionText(step.interaction), step.label || step.id || ''].filter(value => value).join(' \u00b7 ');
    const renderScenarioPayload = step => {
      if (!scenarioPayload) return;
      const routeText = scenarioPayload.querySelector('[data-cfx-scenario-payload-route]');
      const body = scenarioPayload.querySelector('[data-cfx-scenario-payload-body]');
      if (!step || (!step.payload && !step.interaction)) {
        scenarioPayload.hidden = true;
        scenarioPayload.removeAttribute('data-cfx-scenario-interaction');
        if (routeText) routeText.textContent = '';
        if (body) body.textContent = '';
        return;
      }
      scenarioPayload.hidden = false;
      scenarioPayload.setAttribute('data-cfx-scenario-interaction', step.interaction || 'none');
      if (routeText) routeText.textContent = stepSummary(step);
      if (body) {
        body.textContent = step.payload || '';
        body.hidden = !step.payload;
        body.setAttribute('data-cfx-payload-format', step.payloadFormat || 'text');
      }
    };
    const syncScenarioSequence = (scenarioId, index) => {
      wrapper.querySelectorAll('[data-cfx-scenario-sequence]').forEach(figure => {
        const active = !!scenarioId && attr(figure, 'data-cfx-scenario-sequence') === scenarioId;
        figure.hidden = !active;
        figure.querySelectorAll('[data-cfx-scenario-step]').forEach(message => {
          const stepping = active && index !== null && index !== undefined;
          const current = stepping && attr(message, 'data-cfx-scenario-step') === String(index);
          message.classList.toggle('cfx-topology-html-sequence-step-active', current);
          message.classList.toggle('cfx-topology-html-sequence-step-muted', stepping && !current);
        });
      });
    };
    const clearScenarioPreview = () => {
      wrapper.style.removeProperty('--cfx-topology-preview-scenario-color');
      wrapper.querySelectorAll('.cfx-topology-html-scenario-preview,.cfx-topology-html-scenario-preview-muted').forEach(item => {
        item.classList.remove('cfx-topology-html-scenario-preview', 'cfx-topology-html-scenario-preview-muted');
      });
    };
    const previewScenario = scenarioId => {
      clearScenarioPreview();
      if (!scenarioId) return;
      const route = scenarioRoute(scenarioId);
      if (!route) return;
      if (route.color) wrapper.style.setProperty('--cfx-topology-preview-scenario-color', route.color);
      wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => {
        const active = route.edgeIds.has(attr(edge, 'data-edge-id'));
        edge.classList.toggle('cfx-topology-html-scenario-preview', active);
        edge.classList.toggle('cfx-topology-html-scenario-preview-muted', !active);
      });
      wrapper.querySelectorAll(edgeAnnotationSelector).forEach(label => {
        const active = route.edgeIds.has(attr(label, 'data-edge-id'));
        label.classList.toggle('cfx-topology-html-scenario-preview', active);
        label.classList.toggle('cfx-topology-html-scenario-preview-muted', !active);
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-node"]').forEach(node => {
        const active = route.nodeIds.has(attr(node, 'data-node-id'));
        node.classList.toggle('cfx-topology-html-scenario-preview', active);
        node.classList.toggle('cfx-topology-html-scenario-preview-muted', !active);
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-node-status"]').forEach(status => {
        const active = route.nodeIds.has(attr(status, 'data-node-id'));
        status.classList.toggle('cfx-topology-html-scenario-preview', active);
        status.classList.toggle('cfx-topology-html-scenario-preview-muted', !active);
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-group"]').forEach(group => {
        const active = route.groupIds.has(attr(group, 'data-group-id'));
        group.classList.toggle('cfx-topology-html-scenario-preview', active);
        group.classList.toggle('cfx-topology-html-scenario-preview-muted', !active);
      });
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-scenario-preview', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), scenarioId, label: route.label, description: route.description, color: route.color, stepCount: route.stepCount, metadata: route.metadata, steps: route.steps, nodeIds: Array.from(route.nodeIds), edgeIds: Array.from(route.edgeIds), groupIds: Array.from(route.groupIds) } }));
    };
    const updateScenarioStepControls = playing => {
      const hasRoute = !!scenarioRoute(attr(wrapper, 'data-cfx-active-scenario'));
      wrapper.querySelectorAll('[data-cfx-scenario-step-control]').forEach(button => {
        button.disabled = !hasRoute;
        if (attr(button, 'data-cfx-scenario-step-control') === 'play') button.setAttribute('aria-pressed', playing ? 'true' : 'false');
      });
    };
    // The active edge's arrow points the way its step travels. A step sent from the edge's target (a response, or a
    // request flowing back) mirrors the drawn arrowhead onto the route's source end; edges drawn with arrows at both
    // ends, or none, already read either way.
    const routeEnd = (edge, last) => {
      const tokens = edge.querySelector('[data-cfx-role="topology-edge-line"],[data-cfx-role="topology-edge-stripe"]')?.getAttribute('d')?.match(/[a-zA-Z]|[-+]?(?:\d*\.\d+|\d+\.?\d*)(?:[eE][-+]?\d+)?/g) || [];
      const arity = { M: 2, L: 2, Q: 4, C: 6, A: 7, H: 1, V: 1, Z: 0 }, points = [];
      for (let index = 0, command = ''; index < tokens.length;) {
        if (/^[a-zA-Z]$/.test(tokens[index])) { command = tokens[index++].toUpperCase(); if (command === 'Z') continue; }
        const size = arity[command], values = tokens.slice(index, index + size).map(Number), at = points[points.length - 1] || [0, 0];
        if (!size || values.length < size) break;
        index += size;
        if (command === 'H') points.push([values[0], at[1]]); else if (command === 'V') points.push([at[0], values[0]]);
        else for (let offset = command === 'A' ? 5 : 0; offset < size; offset += 2) points.push([values[offset], values[offset + 1]]);
      }
      const ordered = last ? points.reverse() : points, tip = ordered[0], toward = ordered.find(point => point[0] !== tip?.[0] || point[1] !== tip?.[1]);
      return tip && toward ? { tip, angle: Math.atan2(tip[1] - toward[1], tip[0] - toward[0]) * 180 / Math.PI } : null;
    };
    const pointScenarioArrow = (edge, backward) => {
      edge.querySelectorAll('[data-cfx-scenario-arrow]').forEach(node => node.remove());
      edge.querySelectorAll('[data-cfx-scenario-arrow-source]').forEach(node => { node.removeAttribute('data-cfx-scenario-arrow-source'); node.style.removeProperty('visibility'); });
      edge.removeAttribute('data-cfx-scenario-arrow-reversed');
      const toTarget = attr(edge, 'data-target-marker') !== 'None', toSource = attr(edge, 'data-source-marker') !== 'None';
      if (!backward || toTarget === toSource) return;
      const from = routeEnd(edge, toTarget), to = routeEnd(edge, !toTarget);
      if (!from || !to) return;
      edge.querySelectorAll('[data-cfx-role="topology-marker"]').forEach(marker => {
        const arrow = marker.cloneNode(true);
        arrow.removeAttribute('data-cfx-role'); arrow.setAttribute('data-cfx-scenario-arrow', 'true');
        arrow.setAttribute('transform', 'translate(' + to.tip.join(' ') + ') rotate(' + (to.angle - from.angle) + ') translate(' + -from.tip[0] + ' ' + -from.tip[1] + ')');
        marker.after(arrow);
        marker.setAttribute('data-cfx-scenario-arrow-source', 'true'); marker.style.visibility = 'hidden';
      });
      edge.setAttribute('data-cfx-scenario-arrow-reversed', 'true');
    };
    const clearScenarioStep = () => {
      wrapper.querySelectorAll('[data-cfx-scenario-arrow-reversed]').forEach(edge => pointScenarioArrow(edge, false));
      wrapper.removeAttribute('data-cfx-active-scenario-step');
      wrapper.querySelectorAll('.cfx-topology-html-scenario-step-active,.cfx-topology-html-scenario-step-muted').forEach(item => item.classList.remove('cfx-topology-html-scenario-step-active', 'cfx-topology-html-scenario-step-muted'));
      if (scenarioPanel) scenarioPanel.querySelectorAll('[data-cfx-scenario-step-id]').forEach(item => item.removeAttribute('aria-current'));
      const scrubber = scenarioPanel ? scenarioPanel.querySelector('[data-cfx-scenario-scrubber]') : null;
      if (scrubber) scrubber.value = '1';
      renderScenarioPayload(null);
      syncScenarioSequence(attr(wrapper, 'data-cfx-active-scenario'), null);
      updateScenarioStepControls(false);
    };
    lifetime.own(() => {
      if (scenarioPlayback) lifetime.clearTimeout(scenarioPlayback);
      if (forceGraphMotionTimer) lifetime.clearTimeout(forceGraphMotionTimer);
      scenarioPlayback = null; forceGraphMotionTimer = null;
      wrapper.removeAttribute('data-cfx-topology-dragging');
      wrapper.removeAttribute('data-cfx-force-moving-edges');
      wrapper.querySelectorAll('.cfx-topology-html-force-moving').forEach(edge => edge.classList.remove('cfx-topology-html-force-moving'));
      updateScenarioStepControls(false);
    });
    const stopScenarioPlayback = () => {
      if (scenarioPlayback) lifetime.clearTimeout(scenarioPlayback);
      scenarioPlayback = null;
      updateScenarioStepControls(false);
    };
    const setScenarioStep = (stepIndex, keepPlaying, emit = true, sync = true) => {
      const route = scenarioRoute(attr(wrapper, 'data-cfx-active-scenario'));
      if (!route || !route.steps.length) return;
      const requested = Number(stepIndex);
      const index = clamp(Number.isFinite(requested) ? requested : 0, 0, route.steps.length - 1);
      wrapper.setAttribute('data-cfx-active-scenario-step', String(index));
      wrapper.querySelectorAll('[data-cfx-role="topology-edge"],[data-cfx-role="topology-node"]').forEach(item => {
        const routeMember = item.classList.contains('cfx-topology-html-scenario-active');
        const current = routeMember && scenarioStepIndices(item, route.scenarioId).includes(String(index));
        item.classList.toggle('cfx-topology-html-scenario-step-active', current);
        item.classList.toggle('cfx-topology-html-scenario-step-muted', routeMember && !current && route.focusMode === 'spotlight');
        const step = route.steps[index];
        if (attr(item, 'data-cfx-role') === 'topology-edge') pointScenarioArrow(item, current && !!step && (step.backward === true || step.reverse === true));
      });
      if (scenarioPanel) scenarioPanel.querySelectorAll('[data-cfx-scenario-step-id]').forEach(item => {
        if (attr(item, 'data-cfx-scenario-step-index') === String(index + 1)) item.setAttribute('aria-current', 'step');
        else item.removeAttribute('aria-current');
      });
      const scrubber = scenarioPanel ? scenarioPanel.querySelector('[data-cfx-scenario-scrubber]') : null;
      if (scrubber) scrubber.value = String(index + 1);
      renderScenarioPayload(route.steps[index]);
      syncScenarioSequence(route.scenarioId, index);
      if (!keepPlaying) stopScenarioPlayback();
      if (emit) wrapper.dispatchEvent(new CustomEvent('cfx-topology-scenario-step', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), scenarioId: route.scenarioId, index, step: route.steps[index] } }));
      syncScenarioUrl(route.scenarioId, index);
      if (sync) emitSync('scenario-step', { scenarioId: route.scenarioId, index });
    };
    const stepScenario = delta => {
      const route = scenarioRoute(attr(wrapper, 'data-cfx-active-scenario'));
      if (!route) return;
      const current = Number(wrapper.getAttribute('data-cfx-active-scenario-step') || (delta > 0 ? '-1' : route.steps.length));
      setScenarioStep(current + delta, false);
    };
    const playScenario = () => {
      const route = scenarioRoute(attr(wrapper, 'data-cfx-active-scenario'));
      if (!route || !route.steps.length) return;
      if (scenarioPlayback) {
        stopScenarioPlayback();
        return;
      }
      updateScenarioStepControls(true);
      let index = Number(wrapper.getAttribute('data-cfx-active-scenario-step') || '-1') + 1;
      if (!Number.isFinite(index) || index >= route.steps.length) index = 0;
      const stepDelay = step => {
        const delay = Number((step && step.durationMilliseconds) || route.playbackDelayMilliseconds || 900);
        return Number.isFinite(delay) && delay >= 200 ? delay : 900;
      };
      const advance = () => {
        if (index >= route.steps.length) {
          if (route.loopPlayback) index = 0;
          else { stopScenarioPlayback(); return; }
        }
        const current = index++;
        setScenarioStep(current, true);
        scenarioPlayback = lifetime.timeout(advance, stepDelay(route.steps[current]));
      };
      advance();
    };
    const copyScenarioLink = () => { syncScenarioUrl(attr(wrapper, 'data-cfx-active-scenario') || attr(wrapper, 'data-cfx-active-scenarios'), wrapper.getAttribute('data-cfx-active-scenario-step') || ''); const url = window.location.href; if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(url).catch(() => {}); wrapper.dispatchEvent(new CustomEvent('cfx-topology-scenario-link', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), url } })); };
    const emitFullscreenState = () => wrapper.dispatchEvent(new CustomEvent('cfx-topology-fullscreen', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), fullscreen: document.fullscreenElement === wrapper } }));
    const setFullscreenState = () => { wrapper.setAttribute('data-cfx-topology-fullscreen', document.fullscreenElement === wrapper ? 'true' : 'false'); emitFullscreenState(); };
    const toggleFullscreen = () => {
      if (!document.fullscreenElement && wrapper.requestFullscreen) wrapper.requestFullscreen().catch(() => {});
      else if (document.fullscreenElement === wrapper && document.exitFullscreen) document.exitFullscreen().catch(() => {});
    };
    const clamp = (value, min, max) => Math.max(min, Math.min(max, value));
    const numberAttr = (name, fallback) => {
      const value = Number(wrapper.getAttribute(name) || '');
      return Number.isFinite(value) ? value : fallback;
    };
    const viewportState = () => ({
      zoom: numberAttr('data-cfx-topology-zoom', 1),
      panX: numberAttr('data-cfx-topology-pan-x', 0),
      panY: numberAttr('data-cfx-topology-pan-y', 0)
    });
    const emitSync = (action, payload) => {
      if (!syncEnabled || !syncGroup || applyingSync) return;
      const detail = Object.assign({ chartId: attr(wrapper, 'data-chart-id'), group: syncGroup, action }, payload || {});
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-sync', { bubbles: true, composed: true, detail }));
      document.querySelectorAll('.cfx-topology-wrapper[data-cfx-interactive="true"][data-cfx-sync-enabled="true"]').forEach(peer => {
        if (peer === wrapper || peer.getAttribute('data-cfx-sync-group') !== syncGroup) return;
        peer.dispatchEvent(new CustomEvent('cfx-topology-apply-sync', { detail }));
      });
    };
    // A dense drawing opens magnified for readable text, so its zoom ceiling and pan range scale with that start.
    const maximumZoom = () => Math.max(4, readableStart ? readableStart.zoom * 3 : 0);
    const panLimit = zoom => {
      const svg = topologySvg();
      const size = svg ? Math.max(svg.clientWidth || 0, svg.clientHeight || 0) : 0;
      return Math.max(4000, size * zoom * 1.5);
    };
    const applyViewport = state => {
      if (!viewportControls) return;
      const zoom = clamp(Number(state.zoom) || 1, 0.001, maximumZoom());
      const limit = panLimit(zoom);
      const next = {
        zoom,
        panX: clamp(Number(state.panX) || 0, -limit, limit),
        panY: clamp(Number(state.panY) || 0, -limit, limit)
      };
      wrapper.setAttribute('data-cfx-topology-zoom', next.zoom.toFixed(3));
      wrapper.setAttribute('data-cfx-topology-pan-x', next.panX.toFixed(1));
      wrapper.setAttribute('data-cfx-topology-pan-y', next.panY.toFixed(1));
      wrapper.style.setProperty('--cfx-topology-zoom', next.zoom.toFixed(3));
      wrapper.style.setProperty('--cfx-topology-pan-x', next.panX.toFixed(1) + 'px');
      wrapper.style.setProperty('--cfx-topology-pan-y', next.panY.toFixed(1) + 'px');
    };
    const viewportMetrics = () => {
      const svg = topologySvg();
      const viewBox = svg && svg.viewBox && svg.viewBox.baseVal ? svg.viewBox.baseVal : null;
      const rect = viewport.getBoundingClientRect ? viewport.getBoundingClientRect() : { width: 0, height: 0 };
      const styles = window.getComputedStyle ? window.getComputedStyle(viewport) : null;
      const paddingTop = styles ? Number.parseFloat(styles.paddingTop || '0') || 0 : 0;
      const paddingLeft = styles ? Number.parseFloat(styles.paddingLeft || '0') || 0 : 0;
      const paddingRight = styles ? Number.parseFloat(styles.paddingRight || '0') || 0 : 0;
      const paddingBottom = styles ? Number.parseFloat(styles.paddingBottom || '0') || 0 : 0;
      const width = Math.max(1, rect.width - paddingLeft - paddingRight);
      const availableHeight = Math.max(1, rect.height - paddingTop - paddingBottom);
      const svgStyles = svg && window.getComputedStyle ? window.getComputedStyle(svg) : null;
      const svgWidth = Math.max(1, svgStyles ? Number.parseFloat(svgStyles.width) || svg.clientWidth : width);
      const svgHeight = Math.max(1, svgStyles ? Number.parseFloat(svgStyles.height) || svg.clientHeight : availableHeight);
      return { rect, paddingTop, paddingLeft, width, availableHeight, svgWidth, svgHeight };
    };
    const emitViewport = () => {
      viewportTouched = true;
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-viewport', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), state: viewportState() } }));
      emitSync('viewport', { state: viewportState() });
    };
    const zoomBy = (factor, origin) => {
      const state = viewportState();
      const nextZoom = clamp(state.zoom * factor, Math.min(0.5, state.zoom), maximumZoom());
      const ratio = nextZoom / state.zoom;
      const metrics = viewportMetrics();
      const localX = origin && Number.isFinite(origin.clientX) ? origin.clientX - metrics.rect.left : metrics.rect.width / 2;
      const localY = origin && Number.isFinite(origin.clientY) ? origin.clientY - metrics.rect.top : metrics.rect.height / 2;
      const centerX = metrics.rect.width / 2;
      const centerY = metrics.rect.height / 2;
      const panX = localX - centerX - ratio * (localX - centerX - state.panX);
      const panY = localY - centerY - ratio * (localY - centerY - state.panY);
      markForceGraphMoving();
      applyViewport({ zoom: nextZoom, panX, panY });
      emitViewport();
    };
    const fitViewport = () => {
      const metrics = viewportMetrics();
      const scale = clamp(Math.min(1, metrics.width / metrics.svgWidth, metrics.availableHeight / metrics.svgHeight), 0.001, 1);
      applyViewport({ zoom: scale, panX: (metrics.width - metrics.svgWidth) / 2, panY: (metrics.availableHeight - metrics.svgHeight) / 2 });
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-fit', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), state: viewportState() } }));
      emitViewport();
    };
    const isViewportVisible = element => {
      if (!element || !(element instanceof Element)) return false;
      if (element.classList.contains('cfx-topology-html-filter-hidden') || element.classList.contains('cfx-topology-html-force-hidden')) return false;
      if (element.closest('.cfx-topology-html-filter-hidden,.cfx-topology-html-force-hidden')) return false;
      return true;
    };
    const elementBounds = element => {
      try {
        if (element && element.getBBox) {
          const box = element.getBBox();
          if (box && Number.isFinite(box.x) && Number.isFinite(box.y) && box.width > 0 && box.height > 0) return box;
        }
      } catch { }
      return null;
    };
    const fitViewportToElements = (elements, emit = true) => {
      if (!viewportControls) return false;
      const svg = topologySvg();
      const viewBox = svg && svg.viewBox && svg.viewBox.baseVal ? svg.viewBox.baseVal : null;
      if (!svg || !viewBox || viewBox.width <= 0 || viewBox.height <= 0) return false;
      const boxes = Array.from(elements || []).filter(isViewportVisible).map(elementBounds).filter(box => box);
      if (!boxes.length) return false;
      const bounds = boxes.reduce((current, box) => ({
        x: Math.min(current.x, box.x),
        y: Math.min(current.y, box.y),
        right: Math.max(current.right, box.x + box.width),
        bottom: Math.max(current.bottom, box.y + box.height)
      }), { x: boxes[0].x, y: boxes[0].y, right: boxes[0].x + boxes[0].width, bottom: boxes[0].y + boxes[0].height });
      const metrics = viewportMetrics();
      const aspect = svg.getAttribute('preserveAspectRatio') || 'xMidYMid meet';
      const uniform = aspect.includes('slice')
        ? Math.max(metrics.svgWidth / viewBox.width, metrics.svgHeight / viewBox.height)
        : Math.min(metrics.svgWidth / viewBox.width, metrics.svgHeight / viewBox.height);
      const unitX = aspect.trim() === 'none' ? metrics.svgWidth / viewBox.width : uniform;
      const unitY = aspect.trim() === 'none' ? metrics.svgHeight / viewBox.height : uniform;
      const offsetX = (metrics.svgWidth - viewBox.width * unitX) * (aspect.includes('xMin') ? 0 : aspect.includes('xMax') ? 1 : 0.5);
      const offsetY = (metrics.svgHeight - viewBox.height * unitY) * (aspect.includes('YMin') ? 0 : aspect.includes('YMax') ? 1 : 0.5);
      const boundsWidth = Math.max(1, (bounds.right - bounds.x) * unitX);
      const boundsHeight = Math.max(1, (bounds.bottom - bounds.y) * unitY);
      const padding = 44;
      const zoom = clamp(Math.min(metrics.width / (boundsWidth + padding * 2), metrics.availableHeight / (boundsHeight + padding * 2)), 0.001, 3.2);
      const centerX = (bounds.x + (bounds.right - bounds.x) / 2 - viewBox.x) * unitX + offsetX;
      const centerY = (bounds.y + (bounds.bottom - bounds.y) / 2 - viewBox.y) * unitY + offsetY;
      const originX = metrics.svgWidth / 2;
      const originY = metrics.svgHeight / 2;
      const targetX = metrics.width / 2;
      const targetY = metrics.availableHeight / 2;
      const panX = targetX - originX - zoom * (centerX - originX);
      const panY = targetY - originY - zoom * (centerY - originY);
      applyViewport({ zoom, panX, panY });
      if (emit) {
        wrapper.dispatchEvent(new CustomEvent('cfx-topology-fit', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), state: viewportState(), mode: 'visible', count: boxes.length } }));
        emitViewport();
      }
      return true;
    };
    const fitVisibleTopology = (emit = true) => fitViewportToElements(wrapper.querySelectorAll('[data-cfx-role="topology-node"]:not(.cfx-topology-html-filter-hidden):not(.cfx-topology-html-force-hidden)'), emit);
    const markForceGraphMoving = () => {
      if (!forceGraphControls || wrapper.getAttribute('data-cfx-force-hide-moving-edges') !== 'true') return;
      wrapper.setAttribute('data-cfx-force-moving-edges', 'true');
      wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => edge.classList.add('cfx-topology-html-force-moving'));
      if (forceGraphMotionTimer) lifetime.clearTimeout(forceGraphMotionTimer);
      forceGraphMotionTimer = lifetime.timeout(() => {
        wrapper.removeAttribute('data-cfx-force-moving-edges');
        wrapper.querySelectorAll('.cfx-topology-html-force-moving').forEach(edge => edge.classList.remove('cfx-topology-html-force-moving'));
      }, 280);
    };
    const resetViewport = () => {
      // Reset returns to the opening view: the readable start of a dense drawing, otherwise the whole drawing.
      applyViewport(readableStart || { zoom: 1, panX: 0, panY: 0 });
      wrapper.removeAttribute('data-cfx-topology-dragging');
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-reset', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id') } }));
      emitViewport();
    };
    const setViewportMode = mode => {
      const next = wrapper.getAttribute('data-cfx-topology-mode') === mode ? '' : mode;
      if (next) wrapper.setAttribute('data-cfx-topology-mode', next);
      else wrapper.removeAttribute('data-cfx-topology-mode');
      wrapper.querySelectorAll('[data-cfx-topology-mode]').forEach(button => button.setAttribute('aria-pressed', attr(button, 'data-cfx-topology-mode') === next ? 'true' : 'false'));
    };
    const clearScenario = () => {
      stopScenarioPlayback();
      clearScenarioStep();
      clearScenarioPreview();
      wrapper.removeAttribute('data-cfx-active-scenario');
      wrapper.removeAttribute('data-cfx-active-scenarios');
      wrapper.style.removeProperty('--cfx-topology-active-scenario-color');
      wrapper.querySelectorAll('.cfx-topology-html-scenario-active,.cfx-topology-html-scenario-muted').forEach(item => {
        item.classList.remove('cfx-topology-html-scenario-active', 'cfx-topology-html-scenario-muted');
        item.removeAttribute('data-cfx-active-scenario-step-indices');
      });
      wrapper.querySelectorAll('[data-cfx-topology-scenario]').forEach(button => button.setAttribute('aria-pressed', attr(button, 'data-cfx-topology-scenario') ? 'false' : 'true'));
      wrapper.querySelectorAll('[data-cfx-topology-scenario-toggle]').forEach(input => input.checked = false);
      updateScenarioStepControls(false);
      renderScenarioPanel(null);
      syncScenarioSequence(null, null);
      syncScenarioUrl('', '');
    };
    const setScenarioFilters = (scenarioIds, emit = true, sync = true) => {
      clearScenario();
      const ids = unique((scenarioIds || []).map(value => String(value || '').trim()));
      if (!ids.length) {
        if (emit) wrapper.dispatchEvent(new CustomEvent('cfx-topology-scenario-clear', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id') } }));
        if (sync) emitSync('scenario-filters', { scenarioIds: [] });
        return;
      }

      const routes = ids.map(scenarioRoute).filter(route => route);
      if (!routes.length) {
        if (emit) wrapper.dispatchEvent(new CustomEvent('cfx-topology-scenario-clear', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id') } }));
        if (sync) emitSync('scenario-filters', { scenarioIds: [] });
        return;
      }

      const nodeIds = new Set();
      const edgeIds = new Set();
      const groupIds = new Set();
      routes.forEach(route => {
        route.nodeIds.forEach(id => nodeIds.add(id));
        route.edgeIds.forEach(id => edgeIds.add(id));
        route.groupIds.forEach(id => groupIds.add(id));
      });
      wrapper.setAttribute('data-cfx-active-scenarios', routes.map(route => route.scenarioId).join(' '));
      if (routes.length === 1) {
        wrapper.setAttribute('data-cfx-active-scenario', routes[0].scenarioId);
        if (routes[0].color) wrapper.style.setProperty('--cfx-topology-active-scenario-color', routes[0].color);
        else wrapper.style.removeProperty('--cfx-topology-active-scenario-color');
      } else {
        wrapper.removeAttribute('data-cfx-active-scenario');
        wrapper.style.removeProperty('--cfx-topology-active-scenario-color');
      }
      wrapper.querySelectorAll('[data-cfx-topology-scenario-toggle]').forEach(input => input.checked = routes.some(route => route.scenarioId === attr(input, 'data-cfx-topology-scenario-toggle')));
      wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => {
        const active = edgeIds.has(attr(edge, 'data-edge-id'));
        edge.classList.toggle('cfx-topology-html-scenario-active', active);
        edge.classList.toggle('cfx-topology-html-scenario-muted', !active && routes.some(route => route.focusMode === 'spotlight'));
        if (active && routes.length === 1) edge.setAttribute('data-cfx-active-scenario-step-indices', scenarioStepIndices(edge, routes[0].scenarioId).join(' '));
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-node"]').forEach(node => {
        const active = nodeIds.has(attr(node, 'data-node-id'));
        node.classList.toggle('cfx-topology-html-scenario-active', active);
        node.classList.toggle('cfx-topology-html-scenario-muted', !active && routes.some(route => route.focusMode === 'spotlight'));
        if (active && routes.length === 1) node.setAttribute('data-cfx-active-scenario-step-indices', scenarioStepIndices(node, routes[0].scenarioId).join(' '));
      });
      wrapper.querySelectorAll(edgeAnnotationSelector).forEach(label => {
        const active = edgeIds.has(attr(label, 'data-edge-id'));
        label.classList.toggle('cfx-topology-html-scenario-active', active);
        label.classList.toggle('cfx-topology-html-scenario-muted', !active && routes.some(route => route.focusMode === 'spotlight'));
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-node-status"]').forEach(status => {
        const active = nodeIds.has(attr(status, 'data-node-id'));
        status.classList.toggle('cfx-topology-html-scenario-active', active);
        status.classList.toggle('cfx-topology-html-scenario-muted', !active && routes.some(route => route.focusMode === 'spotlight'));
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-group"]').forEach(group => {
        const active = groupIds.has(attr(group, 'data-group-id'));
        group.classList.toggle('cfx-topology-html-scenario-active', active);
        group.classList.toggle('cfx-topology-html-scenario-muted', !active && routes.some(route => route.focusMode === 'spotlight'));
      });
      renderScenarioPanel(routes.length === 1 ? routes[0] : { ...routes[0], label: routes.length + ' routes enabled', description: routes.map(route => route.label).join(' / '), stepCount: routes.reduce((sum, route) => sum + route.stepCount, 0), steps: routes.flatMap(route => route.steps), metadata: {} }, routes.length === 1);
      updateScenarioStepControls(false);
      syncScenarioSequence(routes.length === 1 ? routes[0].scenarioId : null, null);
      syncScenarioUrl(routes.map(route => route.scenarioId).join(','), '');
      if (emit) wrapper.dispatchEvent(new CustomEvent('cfx-topology-scenario-filter', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), scenarioIds: routes.map(route => route.scenarioId), routes: routes.map(route => ({ scenarioId: route.scenarioId, label: route.label, description: route.description, color: route.color, stepCount: route.stepCount })), nodeIds: Array.from(nodeIds), edgeIds: Array.from(edgeIds), groupIds: Array.from(groupIds) } }));
      if (sync) emitSync('scenario-filters', { scenarioIds: routes.map(route => route.scenarioId) });
    };
    const setScenario = (scenarioId, emit = true, sync = true) => {
      clearScenario();
      if (!scenarioId) {
        if (emit) wrapper.dispatchEvent(new CustomEvent('cfx-topology-scenario-clear', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id') } }));
        if (sync) emitSync('scenario', { scenarioId: '' });
        return;
      }
      const route = scenarioRoute(scenarioId);
      if (!route) {
        if (emit) wrapper.dispatchEvent(new CustomEvent('cfx-topology-scenario-clear', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id') } }));
        if (sync) emitSync('scenario', { scenarioId: '' });
        return;
      }

      wrapper.setAttribute('data-cfx-active-scenario', scenarioId);
      if (scenarioControlMode === 'checkboxes') {
        wrapper.setAttribute('data-cfx-active-scenarios', scenarioId);
        wrapper.querySelectorAll('[data-cfx-topology-scenario-toggle]').forEach(input => input.checked = attr(input, 'data-cfx-topology-scenario-toggle') === scenarioId);
      }
      if (route.color) wrapper.style.setProperty('--cfx-topology-active-scenario-color', route.color);
      else wrapper.style.removeProperty('--cfx-topology-active-scenario-color');
      wrapper.querySelectorAll('[data-cfx-topology-scenario]').forEach(button => button.setAttribute('aria-pressed', attr(button, 'data-cfx-topology-scenario') === scenarioId ? 'true' : 'false'));
      wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => {
        const active = route.edgeIds.has(attr(edge, 'data-edge-id'));
        edge.classList.toggle('cfx-topology-html-scenario-active', active);
        edge.classList.toggle('cfx-topology-html-scenario-muted', !active && route.focusMode === 'spotlight');
        if (active) edge.setAttribute('data-cfx-active-scenario-step-indices', scenarioStepIndices(edge, scenarioId).join(' '));
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-node"]').forEach(node => {
        const active = route.nodeIds.has(attr(node, 'data-node-id'));
        node.classList.toggle('cfx-topology-html-scenario-active', active);
        node.classList.toggle('cfx-topology-html-scenario-muted', !active && route.focusMode === 'spotlight');
        if (active) node.setAttribute('data-cfx-active-scenario-step-indices', scenarioStepIndices(node, scenarioId).join(' '));
      });
      wrapper.querySelectorAll(edgeAnnotationSelector).forEach(label => {
        const active = route.edgeIds.has(attr(label, 'data-edge-id'));
        label.classList.toggle('cfx-topology-html-scenario-active', active);
        label.classList.toggle('cfx-topology-html-scenario-muted', !active && route.focusMode === 'spotlight');
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-node-status"]').forEach(status => {
        const active = route.nodeIds.has(attr(status, 'data-node-id'));
        status.classList.toggle('cfx-topology-html-scenario-active', active);
        status.classList.toggle('cfx-topology-html-scenario-muted', !active && route.focusMode === 'spotlight');
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-group"]').forEach(group => {
        const active = route.groupIds.has(attr(group, 'data-group-id'));
        group.classList.toggle('cfx-topology-html-scenario-active', active);
        group.classList.toggle('cfx-topology-html-scenario-muted', !active && route.focusMode === 'spotlight');
      });
      renderScenarioPanel(route);
      clearScenarioStep();
      updateScenarioStepControls(false);
      syncScenarioUrl(scenarioId, '');
      if (emit) wrapper.dispatchEvent(new CustomEvent('cfx-topology-scenario', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), scenarioId, label: route.label, description: route.description, color: route.color, stepCount: route.stepCount, metadata: route.metadata, steps: route.steps, nodeIds: Array.from(route.nodeIds), edgeIds: Array.from(route.edgeIds), groupIds: Array.from(route.groupIds) } }));
      if (sync) emitSync('scenario', { scenarioId });
    };
    // The narrow drawing of an adaptive chart exports the authored drawing, like print does.
    const svgElement = () => {
      const authored = wrapper.closest('[data-cfx-layout-variant="narrow"]')?.parentElement?.querySelector(':scope > [data-cfx-layout-variant="wide"]');
      const root = authored?.querySelector('[data-cfx-role="topology"]');
      return (root ? root.closest('svg') : authored?.querySelector('svg')) || topologySvg();
    };
    // Elements of one drawing by what they stand for, so the same node, edge or group pairs up across both drawings.
    const presentationElements = svg => {
      const keyed = new Map(), counts = new Map();
      svg.querySelectorAll('[data-cfx-role]').forEach(element => {
        const base = [attr(element, 'data-cfx-role'), attr(element, 'data-node-id'), attr(element, 'data-edge-id'), attr(element, 'data-group-id')].join('|');
        const ordinal = counts.get(base) || 0;
        counts.set(base, ordinal + 1);
        keyed.set(base + '|' + ordinal, element);
      });
      return keyed;
    };
    const presentationClass = /^cfx-topology-html-/;
    const presentationColor = '--cfx-topology-active-scenario-color';
    // The authored drawing takes this drawing's scenario, step and filters while it is copied for export and gets its own back
    // before the browser paints again, so the download shows what the reader sees and the authored drawing never changes on screen.
    const lendPresentation = svg => {
      const host = svg.closest('.cfx-topology-wrapper');
      const own = topologySvg();
      if (!host || host === wrapper || !own) return () => {};
      const restores = [];
      const assign = (element, name, value) => {
        const before = element.getAttribute(name);
        restores.push(() => before === null ? element.removeAttribute(name) : element.setAttribute(name, before));
        if (value === null) element.removeAttribute(name); else element.setAttribute(name, value);
      };
      ['data-cfx-active-scenario', 'data-cfx-active-scenarios', 'data-cfx-active-scenario-step'].forEach(name => assign(host, name, wrapper.getAttribute(name)));
      const color = wrapper.style.getPropertyValue(presentationColor), hostColor = host.style.getPropertyValue(presentationColor);
      restores.push(() => hostColor ? host.style.setProperty(presentationColor, hostColor) : host.style.removeProperty(presentationColor));
      if (color) host.style.setProperty(presentationColor, color); else host.style.removeProperty(presentationColor);
      const mine = presentationElements(own);
      presentationElements(svg).forEach((element, key) => {
        const source = mine.get(key);
        if (!source) return;
        const kept = Array.from(element.classList).filter(name => !presentationClass.test(name));
        const lent = Array.from(source.classList).filter(name => presentationClass.test(name));
        assign(element, 'class', kept.concat(lent).join(' ') || null);
        assign(element, 'data-cfx-active-scenario-step-indices', source.getAttribute('data-cfx-active-scenario-step-indices'));
        const reversed = source.hasAttribute('data-cfx-scenario-arrow-reversed'), wasReversed = element.hasAttribute('data-cfx-scenario-arrow-reversed');
        if (attr(element, 'data-cfx-role') === 'topology-edge' && reversed !== wasReversed) {
          pointScenarioArrow(element, reversed);
          restores.push(() => pointScenarioArrow(element, wasReversed));
        }
      });
      // Shared tails follow their visible members, so they move with the lent state and back with the drawing's own.
      const placeTails = () => host.dispatchEvent(new CustomEvent('cfx-topology-shared-trunks'));
      placeTails();
      return () => { restores.reverse().forEach(restore => restore()); placeTails(); };
    };
    const exportName = () => (attr(wrapper, 'data-chart-id') || 'topology').replace(/[^a-z0-9_.-]+/gi, '-').replace(/^-+|-+$/g, '') || 'topology';
    const serializeSvg = (png = false) => {
      const svg = svgElement();
      if (!svg) return null;
      const giveBack = lendPresentation(svg);
      let clone;
      try {
        clone = svg.cloneNode(true);
        window[Symbol.for('ChartForgeX.nativeTextExport')].prepare(svg, clone, png);
      } finally {
        giveBack();
      }
      // Pointer-only hit areas serve the live page; a downloaded diagram keeps one link per node.
      clone.querySelectorAll('a[data-cfx-role="topology-node-hit-host"]').forEach(hit => hit.remove());
      // Without the runtime's arrow keys, edges and groups need the tab stops the live page took away.
      clone.querySelectorAll('[data-cfx-live-tabindex]').forEach(restoreTabOrder);
      // Payloads belong to the live player, not to a downloaded static diagram.
      [clone, ...clone.querySelectorAll('[data-cfx-scenarios]')].forEach(node => {
        if (!node.hasAttribute('data-cfx-scenarios')) return;
        try {
          const scenarios = JSON.parse(node.getAttribute('data-cfx-scenarios'));
          scenarios.forEach(scenario => (scenario.steps || []).forEach(step => {
            delete step.payload;
            delete step.payloadFormat;
          }));
          node.setAttribute('data-cfx-scenarios', JSON.stringify(scenarios));
        } catch {
          node.removeAttribute('data-cfx-scenarios');
        }
      });
      const defs = clone.querySelector('defs') || clone.insertBefore(document.createElementNS('http://www.w3.org/2000/svg', 'defs'), clone.firstChild);
      const style = document.createElementNS('http://www.w3.org/2000/svg', 'style');
      style.setAttribute('data-cfx-export-style', 'force-filters');
      style.textContent = '.cfx-topology-html-force-hidden{display:none!important}';
      defs.appendChild(style);
      return { svg, data: new XMLSerializer().serializeToString(clone) };
    };
    const emitExport = format => {
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-export', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), format } }));
    };
    const downloadBlob = (blob, extension, format) => {
      if (!lifetime.active || !wrapper.isConnected) return;
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = exportName() + '.' + extension;
      document.body.appendChild(link);
      link.click();
      link.remove();
      URL.revokeObjectURL(url);
      emitExport(format);
    };
    const svgSize = svg => {
      const viewBox = svg.viewBox && svg.viewBox.baseVal ? svg.viewBox.baseVal : null;
      const rect = svg.getBoundingClientRect ? svg.getBoundingClientRect() : { width: 0, height: 0 };
      const width = Math.max(1, Math.round((viewBox && viewBox.width) || (svg.width && svg.width.baseVal ? svg.width.baseVal.value : 0) || rect.width || 800));
      const height = Math.max(1, Math.round((viewBox && viewBox.height) || (svg.height && svg.height.baseVal ? svg.height.baseVal.value : 0) || rect.height || 450));
      return { width, height };
    };
    const exportSvg = () => {
      const serialized = serializeSvg();
      if (!serialized) return;
      downloadBlob(new Blob([serialized.data], { type: 'image/svg+xml;charset=utf-8' }), 'svg', 'svg');
    };
    const exportPng = () => {
      const serialized = serializeSvg(true);
      if (!serialized) return;
      const sourceUrl = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(serialized.data);
      const image = new Image();
      const releaseImage = lifetime.own(() => { image.onload = null; image.onerror = null; image.src = ''; });
      image.onload = () => {
        if (!lifetime.active || !wrapper.isConnected) { releaseImage(); return; }
        const size = svgSize(serialized.svg);
        const scale = Math.max(1, Math.ceil(window.devicePixelRatio || 1));
        const canvas = document.createElement('canvas');
        canvas.width = size.width * scale;
        canvas.height = size.height * scale;
        const context = canvas.getContext('2d');
        if (!context) {
          releaseImage();
          return;
        }
        context.setTransform(scale, 0, 0, scale, 0, 0);
        context.clearRect(0, 0, size.width, size.height);
        context.drawImage(image, 0, 0, size.width, size.height);
        canvas.toBlob(blob => {
          releaseImage();
          if (blob && lifetime.active) downloadBlob(blob, 'png', 'png');
        }, 'image/png');
      };
      image.onerror = releaseImage;
      image.src = sourceUrl;
    };
    const edgeIdentity = edge => ({
      id: attr(edge, 'data-edge-id'),
      kind: attr(edge, 'data-edge-kind'),
      status: attr(edge, 'data-cfx-status'),
      sourceNodeId: attr(edge, 'data-source-node-id'),
      targetNodeId: attr(edge, 'data-target-node-id'),
      sourceGroupId: attr(edge, 'data-source-group-id'),
      targetGroupId: attr(edge, 'data-target-group-id')
    });
    const related = detail => {
      if (detail.kind === 'node') {
        const edges = Array.from(wrapper.querySelectorAll('[data-cfx-role="topology-edge"]'))
          .filter(edge => attr(edge, 'data-source-node-id') === detail.id || attr(edge, 'data-target-node-id') === detail.id);
        return {
          nodeIds: unique(edges.flatMap(edge => [attr(edge, 'data-source-node-id'), attr(edge, 'data-target-node-id')]).filter(id => id !== detail.id)),
          edgeIds: edges.map(edge => attr(edge, 'data-edge-id')),
          groupIds: unique([detail.groupId].concat(edges.flatMap(edge => [attr(edge, 'data-source-group-id'), attr(edge, 'data-target-group-id')]))),
          edges: edges.map(edgeIdentity)
        };
      }
      if (detail.kind === 'edge') {
        return {
          nodeIds: unique([detail.sourceNodeId, detail.targetNodeId]),
          edgeIds: [detail.id],
          groupIds: unique([detail.sourceGroupId, detail.targetGroupId]),
          edges: [edgeIdentity(detail.element)]
        };
      }
      if (detail.kind === 'group') {
        const nodes = Array.from(wrapper.querySelectorAll('[data-cfx-role="topology-node"]'))
          .filter(node => attr(node, 'data-group-id') === detail.id);
        const edges = Array.from(wrapper.querySelectorAll('[data-cfx-role="topology-edge"]'))
          .filter(edge => attr(edge, 'data-source-group-id') === detail.id || attr(edge, 'data-target-group-id') === detail.id);
        return {
          nodeIds: nodes.map(node => attr(node, 'data-node-id')),
          edgeIds: edges.map(edge => attr(edge, 'data-edge-id')),
          groupIds: unique(edges.flatMap(edge => [attr(edge, 'data-source-group-id'), attr(edge, 'data-target-group-id')]).filter(id => id !== detail.id)),
          edges: edges.map(edgeIdentity)
        };
      }
      return { nodeIds: [], edgeIds: [], groupIds: [], edges: [] };
    };
    const statusColor = status => {
      const key = String(status || '').toLowerCase();
      if (key === 'healthy') return 'var(--cfx-topology-healthy,#16a34a)';
      if (key === 'warning') return 'var(--cfx-topology-warning,#f97316)';
      if (key === 'critical') return 'var(--cfx-topology-critical,#ef4444)';
      if (key === 'disabled') return 'var(--cfx-topology-disabled,#94a3b8)';
      return 'var(--cfx-topology-unknown,#64748b)';
    };
    const panelRowClass = () => {
      if (!selectionPanel) return 'cfx-topology-selection-panel__row';
      const base = (selectionPanel.getAttribute('class') || 'cfx-topology-selection-panel').split(/\s+/)[0] || 'cfx-topology-selection-panel';
      return base + '__row';
    };
    const addSelectionRow = (container, label, value) => {
      if (!container || value === undefined || value === null || value === '') return;
      const row = document.createElement('div');
      row.className = panelRowClass();
      const left = document.createElement('span');
      const right = document.createElement('span');
      left.textContent = label;
      right.textContent = String(value);
      row.append(left, right);
      container.appendChild(row);
    };
    const setSelectionFacts = (container, rows) => {
      if (!container) return;
      container.replaceChildren();
      rows.forEach(row => {
        if (!row || row[1] === undefined || row[1] === null || row[1] === '') return;
        const dt = document.createElement('dt');
        const dd = document.createElement('dd');
        dt.textContent = row[0];
        dd.textContent = String(row[1]);
        container.append(dt, dd);
      });
    };
    const renderSelectionPanel = detail => {
      if (!selectionPanel) return;
      const title = selectionPanel.querySelector('[data-cfx-selection-title]');
      const kind = selectionPanel.querySelector('[data-cfx-selection-kind]');
      const status = selectionPanel.querySelector('[data-cfx-selection-status]');
      const facts = selectionPanel.querySelector('[data-cfx-selection-facts]');
      const meta = selectionPanel.querySelector('[data-cfx-selection-meta]');
      const relatedPanel = selectionPanel.querySelector('[data-cfx-selection-related]');
      if (!detail) {
        selectionPanel.hidden = true;
        selectionPanel.style.removeProperty('--cfx-topology-selection-status-color');
        if (title) title.textContent = uiText('ExplorerNoItemSelected', 'No item selected');
        if (kind) kind.textContent = uiText('ExplorerSelection', 'Selection');
        if (status) status.textContent = '';
        if (facts) facts.replaceChildren();
        if (meta) meta.replaceChildren();
        if (relatedPanel) relatedPanel.replaceChildren();
        return;
      }

      selectionPanel.hidden = false;
      selectionPanel.style.setProperty('--cfx-topology-selection-status-color', statusColor(detail.status));
      const displayTitle = detail.kind === 'node'
        ? (detail.metadata && detail.metadata.name) || (detail.element ? attr(detail.element, 'data-node-label') : '') || detail.id
        : detail.kind === 'edge'
          ? (detail.element ? attr(detail.element, 'data-edge-label') : '') || detail.id
          : (detail.element ? attr(detail.element, 'data-group-label') : '') || detail.id;
      if (title) title.textContent = displayTitle || detail.id || uiText('ExplorerSelection', 'Selection');
      if (kind) kind.textContent = detail.kind === 'node' ? (detail.nodeKind || uiText('ExplorerNode', 'Node')) : detail.kind === 'edge' ? (detail.edgeKind || uiText('ExplorerEdge', 'Edge')) : uiText('ExplorerGroup', 'Group');
      if (status) status.textContent = detail.status || '';
      setSelectionFacts(facts, [
        [uiText('ExplorerId', 'ID'), detail.id],
        [uiText('ExplorerStatus', 'Status'), detail.status],
        [uiText('ExplorerGroup', 'Group'), detail.groupId || detail.sourceGroupId || detail.targetGroupId],
        [uiText('ExplorerEvidence', 'Evidence'), [detail.evidence, detail.evidenceText].filter(Boolean).join(': ')],
        [uiText('ExplorerValues', 'Values'), detail.chips],
        [uiText('ExplorerRelatedNodes', 'Related nodes'), (detail.related && detail.related.nodeIds || []).length],
        [uiText('ExplorerRelatedEdges', 'Related edges'), (detail.related && detail.related.edgeIds || []).length]
      ]);
      if (meta) {
        meta.replaceChildren();
        Object.entries(detail.metadata || {}).slice(0, 6).forEach(([key, value]) => addSelectionRow(meta, key, value));
        Object.entries(detail.metrics || {}).slice(0, 4).forEach(([key, value]) => addSelectionRow(meta, key, value));
      }
      if (relatedPanel) {
        relatedPanel.replaceChildren();
        (detail.related && detail.related.edges || []).slice(0, 5).forEach(edge => {
          const label = edge.kind || uiText('ExplorerEdge', 'Edge');
          const value = [edge.sourceNodeId, edge.targetNodeId].filter(Boolean).join(' -> ');
          addSelectionRow(relatedPanel, label, value || edge.id);
        });
      }
    };
    const setTopologyMuted = (element, owner, muted) => {
      const name = 'data-cfx-' + owner + '-muted';
      if (muted) element.setAttribute(name, 'true'); else element.removeAttribute(name);
      element.classList.toggle('cfx-topology-html-muted', element.hasAttribute('data-cfx-selection-muted') || element.hasAttribute('data-cfx-highlight-muted'));
    };
    const clear = () => {
      wrapper.removeAttribute('data-cfx-selection-kind');
      wrapper.removeAttribute('data-cfx-selection-id');
      wrapper.removeAttribute('data-cfx-selection-status');
      wrapper.querySelectorAll('.cfx-topology-html-selected,.cfx-topology-html-muted,.cfx-topology-html-related').forEach(item => {
        item.classList.remove('cfx-topology-html-selected', 'cfx-topology-html-related');
        setTopologyMuted(item, 'selection', false);
        item.removeAttribute('aria-selected');
      });
      clearForceFocusLabels();
      renderSelectionPanel(null);
    };
    const clearHover = () => {
      wrapper.removeAttribute('data-cfx-hover-kind');
      wrapper.removeAttribute('data-cfx-hover-id');
      wrapper.querySelectorAll('.cfx-topology-html-hovered,.cfx-topology-html-hover-muted,.cfx-topology-html-hover-related').forEach(item => {
        item.classList.remove('cfx-topology-html-hovered', 'cfx-topology-html-hover-muted', 'cfx-topology-html-hover-related');
      });
      restoreForceFocusLabels();
    };
    lifetime.own(() => {
      const hovered = wrapper.hasAttribute('data-cfx-hover-id');
      clearHover(); clearScenarioPreview();
      if (hovered) wrapper.dispatchEvent(new CustomEvent('cfx-topology-hover-clear', { bubbles: true, composed: true }));
    });
    const identity = element => {
      const role = element.getAttribute('data-cfx-role') || '';
      const base = {
        role,
        elementId: attr(element, 'id'),
        status: attr(element, 'data-cfx-status'),
        selected: element.classList.contains('cfx-topology-html-selected') || element.getAttribute('aria-selected') === 'true',
        authoredSelected: attr(element, 'data-cfx-selected') === 'true',
        metadata: collectPrefixed(element, 'data-cfx-meta-'),
        metrics: collectPrefixed(element, 'data-cfx-metric-'),
        element
      };
      if (role === 'topology-node') {
        return {
          ...base,
          kind: 'node',
          id: attr(element, 'data-node-id'),
          label: attr(element, 'data-node-label'),
          subtitle: attr(element, 'data-node-subtitle'),
          accessibleName: attr(element, 'aria-label') || attr(element, 'data-cfx-description'),
          healthRing: attr(element, 'data-node-health-ring') === 'true',
          nodeKind: attr(element, 'data-node-kind'),
          siblingCount: attr(element, 'data-sibling-count'),
          siblingMemberIds: attr(element, 'data-sibling-member-ids').split(' ').filter(Boolean),
          siblingExpanded: attr(element, 'data-sibling-expanded'),
          groupId: attr(element, 'data-group-id'),
          displayMode: attr(element, 'data-node-display-mode'),
          badge: attr(element, 'data-node-badge'),
          color: attr(element, 'data-node-color'),
          iconId: attr(element, 'data-node-icon-id'),
          iconPack: attr(element, 'data-node-icon-pack'),
          iconLabel: attr(element, 'data-node-icon-label'),
          iconShape: attr(element, 'data-node-icon-shape'),
          iconArtwork: attr(element, 'data-node-icon-artwork'),
          artworkSource: attr(element, 'data-node-artwork-source'),
          longitude: attr(element, 'data-node-longitude'),
          latitude: attr(element, 'data-node-latitude'),
          geoVisible: attr(element, 'data-node-geo-visible')
        };
      }
      if (role === 'topology-edge') {
        return {
          ...base,
          kind: 'edge',
          id: attr(element, 'data-edge-id'),
          label: attr(element, 'data-edge-label'),
          edgeKind: attr(element, 'data-edge-kind'),
          sourceNodeId: attr(element, 'data-source-node-id'),
          targetNodeId: attr(element, 'data-target-node-id'),
          sourceGroupId: attr(element, 'data-source-group-id'),
          targetGroupId: attr(element, 'data-target-group-id'),
          sourcePort: attr(element, 'data-source-port'),
          targetPort: attr(element, 'data-target-port'),
          routeLane: attr(element, 'data-route-lane'),
          layoutInference: attr(element, 'data-edge-layout-inference'),
          muted: attr(element, 'data-edge-muted') === 'true',
          lineStyle: attr(element, 'data-edge-line-style'),
          evidence: attr(element, 'data-edge-evidence'),
          evidenceText: attr(element, 'data-edge-evidence-text'),
          stripes: attr(element, 'data-edge-stripes').split(';').filter(Boolean),
          chips: attr(element, 'data-edge-chips'),
          uplink: attr(element, 'data-edge-uplink'),
          route: {
            strategy: attr(element, 'data-route-strategy'),
            curve: attr(element, 'data-route-curve'),
            controlX: attr(element, 'data-route-control-x'),
            controlY: attr(element, 'data-route-control-y'),
            corridor: attr(element, 'data-route-corridor'),
            candidateCount: attr(element, 'data-route-candidate-count'),
            fallbackReason: attr(element, 'data-route-fallback-reason'),
            segmentCount: attr(element, 'data-route-segment-count'),
            obstacleCount: attr(element, 'data-route-obstacle-count'),
            obstacleHits: attr(element, 'data-route-obstacle-hits'),
            labelObstacleHits: attr(element, 'data-route-label-obstacle-hits'),
            overlapScore: attr(element, 'data-route-overlap-score'),
            offset: attr(element, 'data-route-offset'),
            waypointCount: attr(element, 'data-waypoint-count')
          }
        };
      }
      if (role === 'topology-group') {
        return {
          ...base,
          kind: 'group',
          id: attr(element, 'data-group-id'),
          label: attr(element, 'data-group-label'),
          symbol: attr(element, 'data-group-symbol'),
          color: attr(element, 'data-group-color'),
          iconId: attr(element, 'data-group-icon-id'),
          iconPack: attr(element, 'data-group-icon-pack'),
          iconLabel: attr(element, 'data-group-icon-label'),
          iconShape: attr(element, 'data-group-icon-shape'),
          iconArtwork: attr(element, 'data-group-icon-artwork'),
          longitude: attr(element, 'data-group-longitude'),
          latitude: attr(element, 'data-group-latitude'),
          geoVisible: attr(element, 'data-group-geo-visible'),
          layoutPolicy: attr(element, 'data-group-layout-policy'),
          appliedLayoutPolicy: attr(element, 'data-group-applied-layout-policy'),
          callout: {
            visualRole: attr(element, 'data-cfx-visual-role'),
            placement: attr(element, 'data-callout-placement'),
            anchorX: attr(element, 'data-callout-anchor-x'),
            anchorY: attr(element, 'data-callout-anchor-y'),
            nodeCount: attr(element, 'data-callout-node-count'),
            healthyCount: attr(element, 'data-callout-healthy-count'),
            warningCount: attr(element, 'data-callout-warning-count'),
            criticalCount: attr(element, 'data-callout-critical-count'),
            unknownCount: attr(element, 'data-callout-unknown-count'),
            disabledCount: attr(element, 'data-callout-disabled-count')
          }
        };
      }
      return { ...base, kind: 'unknown', id: '' };
    };
    const findSelection = request => {
      if (!request || !request.kind || !request.id) return null;
      return Array.from(wrapper.querySelectorAll(selectables)).find(element => {
        const detail = identity(element);
        return detail.kind === request.kind && detail.id === request.id;
      }) || null;
    };
    const elementKey = element => {
      const detail = identity(element);
      return detail.kind + ':' + detail.id;
    };
    const publicDetail = element => {
      const detail = identity(element);
      detail.related = related(detail);
      delete detail.element;
      return detail;
    };
    const relatedElements = detail => {
      const items = [];
      const seen = new Set();
      const add = (kind, id) => {
        if (!id) return;
        const key = kind + ':' + id;
        if (seen.has(key) || (detail.kind === kind && detail.id === id)) return;
        const element = findSelection({ kind, id });
        if (!element) return;
        seen.add(key);
        items.push(element);
      };
      (detail.related.nodeIds || []).forEach(id => add('node', id));
      (detail.related.edgeIds || []).forEach(id => add('edge', id));
      (detail.related.groupIds || []).forEach(id => add('group', id));
      return items;
    };
    const focusRelated = (element, offset) => {
      // While focus is on an item the arrows reached, they keep cycling the same node's related items, so every edge and
      // group around a node is in reach; Tab moves on to the next node.
      const sourceAttribute = wrapper.getAttribute('data-cfx-navigation-source') || '';
      if (sourceAttribute && wrapper.getAttribute('data-cfx-navigation-target') === elementKey(element)) {
        const split = sourceAttribute.indexOf(':');
        const source = findSelection({ kind: sourceAttribute.slice(0, split), id: sourceAttribute.slice(split + 1) });
        if (source && source !== element) element = source;
      }
      const detail = identity(element);
      detail.related = related(detail);
      const candidates = relatedElements(detail);
      if (!candidates.length) return false;
      const sourceKey = detail.kind + ':' + detail.id;
      const previousTarget = wrapper.getAttribute('data-cfx-navigation-source') === sourceKey ? wrapper.getAttribute('data-cfx-navigation-target') || '' : '';
      const previousIndex = candidates.findIndex(candidate => elementKey(candidate) === previousTarget);
      const nextIndex = previousIndex >= 0 ? (previousIndex + offset + candidates.length) % candidates.length : (offset > 0 ? 0 : candidates.length - 1);
      const target = candidates[nextIndex];
      const targetKey = elementKey(target);
      wrapper.setAttribute('data-cfx-navigation-source', sourceKey);
      wrapper.setAttribute('data-cfx-navigation-target', targetKey);
      focusNode(target);
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-navigate', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), from: publicDetail(element), to: publicDetail(target) } }));
      return true;
    };
    const applyRelatedClasses = (detail, classPrefix, selfClass) => {
      const relatedEdges = new Set(detail.related.edgeIds || []);
      const relatedNodes = new Set(detail.related.nodeIds || []);
      const relatedGroups = new Set(detail.related.groupIds || []);
      const relatedClass = classPrefix + 'related';
      const mutedClass = classPrefix + 'muted';
      wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => {
        const isSelf = detail.kind === 'edge' && attr(edge, 'data-edge-id') === detail.id;
        const isRelated = isSelf || relatedEdges.has(attr(edge, 'data-edge-id'));
        edge.classList.toggle(relatedClass, isRelated);
        if (classPrefix === 'cfx-topology-html-') setTopologyMuted(edge, 'selection', !isRelated);
        else edge.classList.toggle(mutedClass, !isRelated);
      });
      wrapper.querySelectorAll(edgeAnnotationSelector).forEach(label => {
        const isSelf = detail.kind === 'edge' && attr(label, 'data-edge-id') === detail.id;
        const isRelated = isSelf || relatedEdges.has(attr(label, 'data-edge-id'));
        label.classList.toggle(relatedClass, isRelated);
        if (classPrefix === 'cfx-topology-html-') setTopologyMuted(label, 'selection', !isRelated);
        else label.classList.toggle(mutedClass, !isRelated);
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-node"]').forEach(node => {
        const isSelf = detail.kind === 'node' && attr(node, 'data-node-id') === detail.id;
        const isRelated = isSelf || relatedNodes.has(attr(node, 'data-node-id'));
        node.classList.toggle(relatedClass, isRelated);
        if (classPrefix === 'cfx-topology-html-') setTopologyMuted(node, 'selection', !isRelated && detail.kind !== 'group');
        else node.classList.toggle(mutedClass, !isRelated && detail.kind !== 'group');
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-group"]').forEach(group => {
        const isSelf = detail.kind === 'group' && attr(group, 'data-group-id') === detail.id;
        const isRelated = isSelf || relatedGroups.has(attr(group, 'data-group-id'));
        group.classList.toggle(relatedClass, isRelated);
      });
      if (detail.element && selfClass) detail.element.classList.add(selfClass);
    };
    const hover = element => {
      const detail = identity(element);
      detail.related = related(detail);
      clearHover();
      wrapper.setAttribute('data-cfx-hover-kind', detail.kind);
      wrapper.setAttribute('data-cfx-hover-id', detail.id);
      applyRelatedClasses(detail, 'cfx-topology-html-hover-', 'cfx-topology-html-hovered');
      applyForceFocusLabels(detail);
      delete detail.element;
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-hover', { bubbles: true, composed: true, detail }));
    };
    const select = (element, emit = true, sync = true) => {
      const detail = identity(element);
      detail.related = related(detail);
      clear();
      wrapper.setAttribute('data-cfx-selection-kind', detail.kind);
      wrapper.setAttribute('data-cfx-selection-id', detail.id);
      wrapper.setAttribute('data-cfx-selection-status', detail.status);
      element.classList.add('cfx-topology-html-selected');
      element.setAttribute('aria-selected', 'true');
      applyRelatedClasses({ ...detail, element }, 'cfx-topology-html-', '');
      applyForceFocusLabels(detail);
      renderSelectionPanel({ ...detail, element });
      detail.selected = true;
      delete detail.element;
      if (emit) wrapper.dispatchEvent(new CustomEvent('cfx-topology-select', { bubbles: true, composed: true, detail }));
      if (sync) emitSync('selection', { selection: { kind: detail.kind, id: detail.id, status: detail.status } });
    };
    const setSelection = request => {
      const detail = request || {};
      const ids = Array.isArray(detail.ids) ? new Set(detail.ids.map(String)) : new Set(detail.id ? [String(detail.id)] : []);
      const matches = Array.from(wrapper.querySelectorAll(selectables)).filter(element => {
        const item = identity(element);
        return item.kind === detail.kind && ids.has(item.id);
      });
      clear();
      if (!matches.length) return [];
      select(matches[0], false, false);
      const relatedSets = { nodeIds: new Set(), edgeIds: new Set(), groupIds: new Set() };
      matches.forEach(element => {
        const item = identity(element); item.related = related(item);
        relatedSets[item.kind + 'Ids'].add(item.id);
        Object.keys(relatedSets).forEach(key => (item.related[key] || []).forEach(id => relatedSets[key].add(id)));
      });
      wrapper.querySelectorAll('[data-cfx-role="topology-node"],[data-cfx-role="topology-edge"],' + edgeAnnotationSelector).forEach(element => {
        const role = attr(element, 'data-cfx-role'); const key = role === 'topology-node' ? 'nodeIds' : 'edgeIds';
        const id = attr(element, role === 'topology-node' ? 'data-node-id' : 'data-edge-id');
        setTopologyMuted(element, 'selection', !relatedSets[key].has(id));
      });
      matches.forEach(element => { element.classList.add('cfx-topology-html-selected'); element.setAttribute('aria-selected', 'true'); });
      const selections = matches.map(publicDetail);
      if (detail.emit === true) wrapper.dispatchEvent(new CustomEvent('cfx-topology-select', { bubbles: true, composed: true, detail: { ...selections[0], ids: selections.map(item => item.id), selections } }));
      if (detail.sync === true) emitSync('selection', { selection: { kind: detail.kind, ids: selections.map(item => item.id) } });
      return selections;
    };
    let topologyHighlightState = { nodeIds: [], edgeIds: [], dim: false };
    const syncTopologyHighlightAppearance = () => {
      const detail = topologyHighlightState;
      const nodeIds = new Set((detail.nodeIds || []).map(String)), edgeIds = new Set((detail.edgeIds || []).map(String));
      const elements = Array.from(wrapper.querySelectorAll('[data-cfx-role="topology-node"],[data-cfx-role="topology-edge"],' + edgeAnnotationSelector));
      const matches = new Set(elements.filter(element => {
        const node = attr(element, 'data-cfx-role') === 'topology-node';
        return (node ? nodeIds : edgeIds).has(attr(element, node ? 'data-node-id' : 'data-edge-id'));
      }));
      const active = Array.from(matches).some(isViewportVisible);
      elements.forEach(element => {
        const matching = matches.has(element);
        element.classList.toggle('cfx-topology-html-highlighted', matching);
        if (matching) element.setAttribute('data-cfx-highlighted', 'true'); else element.removeAttribute('data-cfx-highlighted');
        setTopologyMuted(element, 'highlight', active && detail.dim === true && !matching);
      });
    };
    const highlight = request => {
      const detail = request || {};
      topologyHighlightState = { nodeIds: (detail.nodeIds || []).map(String), edgeIds: (detail.edgeIds || []).map(String), dim: detail.dim === true };
      syncTopologyHighlightAppearance();
    };
    const hydrateSelected = element => {
      const detail = identity(element);
      detail.related = related(detail);
      wrapper.setAttribute('data-cfx-selection-kind', detail.kind);
      wrapper.setAttribute('data-cfx-selection-id', detail.id);
      wrapper.setAttribute('data-cfx-selection-status', detail.status);
      element.setAttribute('aria-selected', 'true');
      renderSelectionPanel({ ...detail, element });
      delete detail.element;
    };
    // One SVG tail belongs to several semantic relationships. Move that existing tail under the visible active
    // member so selection, hover, scenarios and filtering affect the complete relationship without duplicate ink.
    const sharedTrunkTails = Array.from(wrapper.querySelectorAll('[data-cfx-role="topology-shared-trunk-tail"]'));
    if (sharedTrunkTails.length) {
      const sharedTrunkMembers = new Map();
      wrapper.querySelectorAll('[data-cfx-role="topology-edge"][data-trunk-owner-id]').forEach(edge => {
        const owner = attr(edge, 'data-trunk-owner-id');
        if (!sharedTrunkMembers.has(owner)) sharedTrunkMembers.set(owner, []);
        sharedTrunkMembers.get(owner).push(edge);
      });
      const activeTrunkScore = edge => {
        const classes = edge.classList;
        return (classes.contains('cfx-topology-html-selected') ? 16 : 0) +
          (classes.contains('cfx-topology-html-scenario-step-active') ? 64 : 0) +
          (classes.contains('cfx-topology-html-scenario-preview') ? 32 : 0) +
          (classes.contains('cfx-topology-html-scenario-active') ? 4 : 0) +
          (classes.contains('cfx-topology-html-related') ? 2 : 0) +
          (classes.contains('cfx-topology-html-hover-related') || classes.contains('cfx-topology-html-hovered') ? 1 : 0);
      };
      const updateSharedTrunks = () => {
        sharedTrunkTails.forEach(tail => {
          const owner = attr(tail, 'data-trunk-owner-id');
          const members = sharedTrunkMembers.get(owner) || [];
          let target = null;
          let targetOpacity = -1;
          let targetScore = -1;
          for (const member of members) {
            const style = getComputedStyle(member);
            if (style.display === 'none' || style.visibility === 'hidden') continue;
            // Scenario and host focus can mute a selected member. Keep the tail on the brightest visible route.
            const value = parseFloat(style.opacity);
            const opacity = Number.isFinite(value) ? value : 1;
            const score = activeTrunkScore(member);
            if (!target || opacity > targetOpacity || opacity === targetOpacity &&
              (score > targetScore || score === targetScore && attr(member, 'data-edge-id') === owner)) {
              target = member;
              targetOpacity = opacity;
              targetScore = score;
            }
          }
          if (target && tail.parentElement !== target) target.appendChild(tail);
          const display = target ? '' : 'none';
          if (tail.style.display !== display) tail.style.display = display;
        });
      };
      let sharedTrunkFrame = 0;
      const sharedTrunkObserver = new MutationObserver(() => {
        if (sharedTrunkFrame) return;
        sharedTrunkFrame = lifetime.frame(() => {
          sharedTrunkFrame = 0;
          if (!wrapper.isConnected) { sharedTrunkObserver.disconnect(); return; }
          updateSharedTrunks();
        });
      });
      sharedTrunkObserver.observe(wrapper, { attributes: true, attributeFilter: ['class', 'style', 'hidden'], subtree: true });
      lifetime.own(() => { sharedTrunkObserver.disconnect(); if (sharedTrunkFrame) lifetime.cancelFrame(sharedTrunkFrame); });
      // The narrow drawing's export lends its state to this drawing and needs the tails placed for it at once.
      lifetime.listen(wrapper, 'cfx-topology-shared-trunks', updateSharedTrunks);
      updateSharedTrunks();
    }
    // Sibling group cards collapse to their header and expand back to the member rows. A card shrinks only as far as
    // the links attached to it allow, so a link entering its side never ends in empty space.
    const siblingCardLayout = card => {
      const surface = card.querySelector(':scope > [data-cfx-role="topology-node-surface"]');
      if (!surface || surface.tagName.toLowerCase() !== 'rect') return null;
      // The expanded top is captured once: a bottom-anchored collapse moves the surface, and expanding must return it.
      if (!surface.hasAttribute('data-sibling-top')) surface.setAttribute('data-sibling-top', surface.getAttribute('y') || '0');
      const top = parseFloat(surface.getAttribute('data-sibling-top')) || 0;
      const full = parseFloat(attr(card, 'data-sibling-expanded-height')) || parseFloat(surface.getAttribute('height')) || 0;
      const header = parseFloat(attr(card, 'data-sibling-collapsed-height')) || full;
      const id = attr(card, 'data-node-id');
      const ends = [];
      wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => {
        if (attr(edge, 'data-source-node-id') === id) ends.push(parseFloat(attr(edge, 'data-route-start-y')) - top);
        if (attr(edge, 'data-target-node-id') === id) ends.push(parseFloat(attr(edge, 'data-route-end-y')) - top);
      });
      const finite = ends.filter(Number.isFinite);
      const lowest = finite.length ? Math.max(...finite) : 0;
      const highest = finite.length ? Math.min(...finite) : 0;
      if (finite.length && highest >= full - 6) return { surface, top, full, height: header, shift: full - header };
      return { surface, top, full, height: Math.min(full, Math.max(header, lowest + 6)), shift: 0 };
    };
    const siblingClip = card => {
      for (let element = card.parentElement; element; element = element.parentElement) {
        const reference = element.getAttribute && element.getAttribute('clip-path');
        const id = reference && (reference.match(/url\(#?["']?#?([^"')]+)["']?\)/) || [])[1];
        const rect = id && element.ownerDocument.getElementById(id)?.querySelector('rect');
        if (rect) return { top: parseFloat(rect.getAttribute('y')) || 0, bottom: (parseFloat(rect.getAttribute('y')) || 0) + (parseFloat(rect.getAttribute('height')) || 0) };
        if (element.tagName && element.tagName.toLowerCase() === 'svg') {
          const box = element.viewBox && element.viewBox.baseVal;
          if (box && box.height > 0) return { top: box.y, bottom: box.y + box.height };
        }
      }
      return { top: -Infinity, bottom: Infinity };
    };
    const siblingClipTop = card => siblingClip(card).top;
    const siblingClipBottom = card => siblingClip(card).bottom;
    // Rows of a card that started collapsed carry their member's safe link and tooltip as data until the card first opens.
    const attachSiblingRowLinks = rows => rows.querySelectorAll('[data-cfx-role="topology-sibling-row"][data-sibling-href],[data-cfx-role="topology-sibling-row"][data-sibling-tooltip]').forEach(row => {
      const namespace = 'http://www.w3.org/2000/svg';
      const href = attr(row, 'data-sibling-href'), tip = attr(row, 'data-sibling-tooltip');
      const host = href ? row.ownerDocument.createElementNS(namespace, 'a') : row.ownerDocument.createElementNS(namespace, 'g');
      if (href) host.setAttribute('href', href);
      if (href && attr(row, 'data-sibling-new-tab') === 'true') { host.setAttribute('target', '_blank'); host.setAttribute('rel', 'noopener noreferrer'); }
      if (tip) { const title = row.ownerDocument.createElementNS(namespace, 'title'); title.textContent = tip; host.appendChild(title); }
      host.setAttribute('data-cfx-role', 'topology-sibling-row-host');
      row.parentNode.insertBefore(host, row); host.appendChild(row);
      row.removeAttribute('data-sibling-href'); row.removeAttribute('data-sibling-tooltip');
    });
    const setSiblingCardExpanded = (card, expanded, emit) => {
      const layout = siblingCardLayout(card);
      const rows = card.querySelector('[data-cfx-role="topology-sibling-rows"]');
      const header = card.querySelector('[data-cfx-role="topology-sibling-header"]');
      if (rows) { rows.style.display = expanded ? '' : 'none'; if (expanded) { rows.removeAttribute('opacity'); attachSiblingRowLinks(rows); } }
      // A card that started collapsed opens over its neighbours, so it is drawn last while open.
      // An open card must stay inside the clipped diagram: lift it by however far its rows would reach past the clip.
      const clipBottom = siblingClipBottom(card);
      const overflow = expanded && layout && Number.isFinite(clipBottom) ? Math.max(0, Math.min(layout.top + layout.full - clipBottom, layout.top - siblingClipTop(card))) : 0;
      overflow > 0 ? card.setAttribute('transform', 'translate(0 ' + (-overflow) + ')') : card.removeAttribute('transform');
      const front = card.closest('[data-cfx-role="topology-node-host"]') || card;
      if (expanded && emit && front.parentNode && front.parentNode.lastElementChild !== front) front.parentNode.appendChild(front);
      if (layout) {
        layout.surface.setAttribute('height', String(expanded ? layout.full : layout.height));
        layout.surface.setAttribute('y', String(expanded ? layout.top : layout.top + layout.shift));
        if (header) expanded || !layout.shift ? header.removeAttribute('transform') : header.setAttribute('transform', 'translate(0 ' + layout.shift + ')');
      }
      const chevron = card.querySelector('[data-cfx-role="topology-sibling-toggle"]');
      if (chevron && typeof chevron.getBBox === 'function') {
        const box = chevron.getBBox();
        expanded ? chevron.removeAttribute('transform') : chevron.setAttribute('transform', 'rotate(-90 ' + (box.x + box.width / 2) + ' ' + (box.y + box.height / 2) + ')');
      }
      card.setAttribute('data-sibling-expanded', expanded ? 'true' : 'false');
      if (header) {
        header.setAttribute('aria-expanded', expanded ? 'true' : 'false');
        const label = attr(card, 'data-node-label');
        header.setAttribute('aria-label', expanded ? uiText('TopologyCollapseGroup', 'Collapse {label}', { label }) : uiText('TopologyExpandGroup', 'Expand {label}', { label }));
      }
      if (emit) wrapper.dispatchEvent(new CustomEvent('cfx-topology-sibling-toggle', { bubbles: true, composed: true, detail: { id: attr(card, 'data-node-id'), expanded } }));
    };
    wrapper.querySelectorAll('[data-cfx-role="topology-node"][data-sibling-count]').forEach(card => {
      const header = card.querySelector('[data-cfx-role="topology-sibling-header"]');
      if (!header) return;
      header.setAttribute('role', 'button');
      header.setAttribute('tabindex', '0');
      header.style.cursor = 'pointer';
      setSiblingCardExpanded(card, attr(card, 'data-sibling-expanded') !== 'false', false);
      const toggle = event => {
        event.stopPropagation();
        setSiblingCardExpanded(card, attr(card, 'data-sibling-expanded') === 'false', true);
      };
      listen(header, 'click', toggle);
      listen(header, 'keydown', event => {
        if (event.key !== 'Enter' && event.key !== ' ') return;
        event.preventDefault();
        toggle(event);
      });
    });
    const topologyFilterSearchText = element => [
      attr(element, 'data-node-id'), attr(element, 'data-node-label'), attr(element, 'data-node-kind'), attr(element, 'data-group-id'),
      attr(element, 'data-edge-id'), attr(element, 'data-edge-label'), attr(element, 'data-edge-secondary-label'), attr(element, 'data-edge-tertiary-label'), attr(element, 'data-edge-kind'), attr(element, 'data-source-node-id'), attr(element, 'data-target-node-id'),
      attr(element, 'data-group-label'), attr(element, 'data-group-symbol'), attr(element, 'data-cfx-status'), element.textContent || ''
    ].join(' ').toLowerCase();
    const topologyFilterEscape = value => window.CSS && CSS.escape ? CSS.escape(value) : String(value).replace(/["\\]/g, '\\$&');
    let topologyFilterState = { query: '', status: '', group: '', kind: '', edges: true, labels: true, groups: true };
    const setTopologyFilterHidden = (selector, predicate) => {
      wrapper.querySelectorAll(selector).forEach(element => element.classList.toggle('cfx-topology-html-filter-hidden', predicate(element)));
    };
    const setTopologyFilterAttributes = detail => {
      wrapper.setAttribute('data-cfx-filter-query', detail.query || '');
      wrapper.setAttribute('data-cfx-filter-status', detail.status || '');
      wrapper.setAttribute('data-cfx-filter-group', detail.group || '');
      wrapper.setAttribute('data-cfx-filter-kind', detail.kind || '');
      wrapper.setAttribute('data-cfx-filter-active', detail.active ? 'true' : 'false');
      wrapper.setAttribute('data-cfx-visible-nodes', String(detail.nodes));
      wrapper.setAttribute('data-cfx-visible-edges', String(detail.edges));
    };
    const applyTopologyFilter = state => {
      topologyFilterState = Object.assign({}, topologyFilterState, state || {});
      const query = String(topologyFilterState.query || '').trim().toLowerCase();
      const status = String(topologyFilterState.status || '').trim();
      const group = String(topologyFilterState.group || '').trim();
      const kind = String(topologyFilterState.kind || '').trim();
      const showEdges = topologyFilterState.edges !== false;
      const showLabels = topologyFilterState.labels !== false;
      const showGroups = topologyFilterState.groups !== false;
      const active = !!(query || status || group || kind || !showEdges || !showLabels || !showGroups);
      const visibleNodes = new Set();
      const queryNodes = new Set();
      const statusNodes = new Set();
      if (query) {
        wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => {
          if (!topologyFilterSearchText(edge).includes(query)) return;
          queryNodes.add(attr(edge, 'data-source-node-id'));
          queryNodes.add(attr(edge, 'data-target-node-id'));
        });
        wrapper.querySelectorAll('[data-cfx-role="topology-group"]').forEach(groupElement => {
          if (!topologyFilterSearchText(groupElement).includes(query)) return;
          const groupId = attr(groupElement, 'data-group-id');
          wrapper.querySelectorAll('[data-cfx-role="topology-node"][data-group-id="' + topologyFilterEscape(groupId) + '"]').forEach(node => queryNodes.add(attr(node, 'data-node-id')));
        });
      }
      if (status) {
        wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => {
          if (attr(edge, 'data-cfx-status') !== status) return;
          statusNodes.add(attr(edge, 'data-source-node-id'));
          statusNodes.add(attr(edge, 'data-target-node-id'));
        });
      }
      wrapper.querySelectorAll('[data-cfx-role="topology-node"]').forEach(node => {
        const nodeId = attr(node, 'data-node-id');
        const groupOk = !group || attr(node, 'data-group-id') === group;
        const statusOk = !status || attr(node, 'data-cfx-status') === status || statusNodes.has(nodeId);
        const kindOk = !kind || attr(node, 'data-node-kind') === kind;
        const queryOk = !query || topologyFilterSearchText(node).includes(query) || queryNodes.has(nodeId);
        const visible = groupOk && statusOk && kindOk && queryOk;
        node.classList.toggle('cfx-topology-html-filter-hidden', !visible);
        wrapper.querySelectorAll('[data-cfx-role="topology-node-status"][data-node-id="' + topologyFilterEscape(nodeId) + '"]').forEach(statusBadge => statusBadge.classList.toggle('cfx-topology-html-filter-hidden', !visible));
        if (visible) visibleNodes.add(nodeId);
      });
      const nodeById = id => wrapper.querySelector('[data-cfx-role="topology-node"][data-node-id="' + topologyFilterEscape(id) + '"]');
      setTopologyFilterHidden('[data-cfx-role="topology-edge"]', edge => {
        const sourceId = attr(edge, 'data-source-node-id');
        const targetId = attr(edge, 'data-target-node-id');
        const source = nodeById(sourceId);
        const target = nodeById(targetId);
        const endpointsVisible = visibleNodes.has(sourceId) && visibleNodes.has(targetId);
        const edgeQueryOk = !query || topologyFilterSearchText(edge).includes(query) || (source && topologyFilterSearchText(source).includes(query)) || (target && topologyFilterSearchText(target).includes(query));
        const edgeStatusOk = !status || attr(edge, 'data-cfx-status') === status || (source && attr(source, 'data-cfx-status') === status) || (target && attr(target, 'data-cfx-status') === status);
        return !showEdges || !endpointsVisible || !edgeQueryOk || !edgeStatusOk;
      });
      setTopologyFilterHidden(edgeAnnotationSelector, label => !showLabels || !showEdges || !wrapper.querySelector('[data-cfx-role="topology-edge"][data-edge-id="' + topologyFilterEscape(attr(label, 'data-edge-id')) + '"]:not(.cfx-topology-html-filter-hidden)'));
      syncTopologyGroupVisibility();
      syncTopologyHighlightAppearance();
      const detail = publishTopologyFilterSummary();
      if (active && detail.nodes) fitVisibleTopology(false);
      restoreForceFocusLabels();
    };
    const clearTopologyFilter = () => applyTopologyFilter({ query: '', status: '', group: '', kind: '', edges: true, labels: true, groups: true });
    // Each filter owns its hidden class. Report their intersection without
    // copying one filter's transient visibility into the other's state.
    const syncTopologyGroupVisibility = () => {
      const force = forceGraphControls && forceGraphPanel ? forceGraphState() : null;
      wrapper.querySelectorAll('[data-cfx-role="topology-group"]').forEach(groupElement => {
        const groupId = attr(groupElement, 'data-group-id');
        const hostAllowsGroup = topologyFilterState.groups !== false && (!topologyFilterState.group || topologyFilterState.group === groupId);
        const forceAllowsGroup = !force || (force.groups && (!force.group || force.group === groupId));
        const hasVisibleNodes = !!wrapper.querySelector('[data-cfx-role="topology-node"][data-group-id="' + topologyFilterEscape(groupId) + '"]:not(.cfx-topology-html-filter-hidden):not(.cfx-topology-html-force-hidden)');
        groupElement.classList.toggle('cfx-topology-html-filter-hidden', !hostAllowsGroup || !forceAllowsGroup || !hasVisibleNodes);
        groupElement.classList.remove('cfx-topology-html-force-hidden');
      });
    };
    const publishTopologyFilterSummary = () => {
      const force = forceGraphControls && forceGraphPanel ? forceGraphState() : null;
      const active = state => !!(state && (String(state.query || '').trim() || state.status || state.group || state.kind || state.edges === false || state.labels === false || state.groups === false));
      const count = role => Array.from(wrapper.querySelectorAll('[data-cfx-role="' + role + '"]')).filter(isViewportVisible).length;
      const detail = {
        chartId: attr(wrapper, 'data-chart-id'), nodes: count('topology-node'), edges: count('topology-edge'),
        query: topologyFilterState.query || force?.query || '',
        status: topologyFilterState.status || force?.status || '',
        group: topologyFilterState.group || force?.group || '',
        kind: topologyFilterState.kind || '',
        active: active(topologyFilterState) || active(force),
        filters: { topology: { ...topologyFilterState }, force: force ? { ...force } : null }
      };
      setTopologyFilterAttributes(detail);
      const summary = forceGraphPanel?.querySelector('[data-cfx-force-summary]');
      if (summary) summary.textContent = uiText('TopologyVisibleSummary', '{nodes} nodes / {edges} edges visible', { nodes: detail.nodes, edges: detail.edges });
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-filter', { bubbles: true, composed: true, detail }));
      return detail;
    };
    // Large-topology navigation. A dense drawing that would shrink its node captions below a readable
    // size opens magnified inside a bounded viewport; Fit still shows the whole drawing as an overview.
    const readableTextPixels = 10;
    let readableStart = null;
    let viewportTouched = false;
    // A host that rendered its own zoom state, or asked to open fitted, keeps that view; the readable start only
    // replaces the default view.
    const hostViewport = wrapper.hasAttribute('data-cfx-topology-zoom') || wrapper.getAttribute('data-cfx-opening-view') === 'fit';
    const nodeCaptionSize = () => {
      const svg = topologySvg();
      if (!svg) return 0;
      let smallest = 0;
      svg.querySelectorAll('[data-cfx-role="topology-node-label"]').forEach(label => {
        // Captions can paint as glyph ink beside a hidden text twin; the label's own box says whether it shows.
        const text = label.matches('text') ? label : label.querySelector('text,[font-size]');
        if (!text || !isViewportVisible(label) || !(label.getBoundingClientRect().width > 0)) return;
        const size = Number.parseFloat(text.getAttribute('font-size') || window.getComputedStyle(text).fontSize);
        if (Number.isFinite(size) && size > 0 && (!smallest || size < smallest)) smallest = size;
      });
      return smallest;
    };
    const drawingUnit = metrics => {
      const viewBox = topologySvg()?.viewBox?.baseVal;
      return viewBox && viewBox.width > 0 && viewBox.height > 0 ? Math.min(metrics.svgWidth / viewBox.width, metrics.svgHeight / viewBox.height) : 0;
    };
    // The zoom at which the smallest visible node caption reaches the readable size (1 when it already does).
    const readableZoom = () => {
      const unit = drawingUnit(viewportMetrics());
      const caption = nodeCaptionSize() * unit;
      // Rounded up to the zoom attribute's precision so the stored zoom never lands a hair below the readable size.
      return caption > 0 && caption < readableTextPixels - 0.01 ? Math.ceil(readableTextPixels / caption * 1000) / 1000 : 1;
    };
    const findPanel = wrapper.querySelector('[data-cfx-topology-find-panel]');
    const cssPrefix = ((viewport.className || '').match(/(?:^|\s)(\S+)-viewport(?:\s|$)/) || [])[1] || 'cfx-topology';
    // The find row, any lifted heading and the plot share one card, so the controls read as part of the diagram.
    const ensureCard = () => {
      if (viewport === wrapper) return null;
      if (viewport.parentElement?.hasAttribute('data-cfx-topology-card')) return viewport.parentElement;
      const card = document.createElement('div');
      card.className = cssPrefix + '-card';
      card.setAttribute('data-cfx-topology-card', 'true');
      (findPanel && findPanel.parentElement === viewport.parentElement ? findPanel : viewport).before(card);
      if (findPanel) card.append(findPanel);
      card.append(viewport);
      return card;
    };
    const inkText = element => {
      if (!element) return '';
      const lines = Array.from(element.querySelectorAll('[data-cfx-ink-line]')).map(line => line.getAttribute('data-cfx-ink-line') || '');
      return (lines.length ? lines : Array.from(element.querySelectorAll('text')).map(text => text.textContent || '')).join(' ').replace(/\s+/g, ' ').trim();
    };
    const unionBounds = elements => elements.map(elementBounds).filter(box => box).reduce((all, box) => all
      ? { x: Math.min(all.x, box.x), y: Math.min(all.y, box.y), right: Math.max(all.right, box.x + box.width), bottom: Math.max(all.bottom, box.y + box.height) }
      : { x: box.x, y: box.y, right: box.x + box.width, bottom: box.y + box.height }, null);
    // A magnified plot would carry the heading and legend out of view, so they are lifted into HTML at their normal size.
    const liftHeading = () => {
      const svg = topologySvg();
      if (!svg || wrapper.querySelector('[data-cfx-topology-heading]')) return;
      const headings = Array.from(svg.querySelectorAll('[data-cfx-role="frame-heading"]'));
      const entries = Array.from(svg.querySelectorAll('[data-cfx-role="legend-entry"]'));
      if (!headings.length && !entries.length) return;
      const heading = document.createElement('div');
      heading.className = cssPrefix + '-heading';
      heading.setAttribute('data-cfx-topology-heading', 'true');
      heading.setAttribute('aria-hidden', 'true');
      const line = (name, text) => {
        if (!text) return;
        const element = document.createElement('div');
        element.className = cssPrefix + '-heading__' + name;
        element.textContent = text;
        heading.append(element);
      };
      line('title', inkText(headings[0]));
      line('subtitle', inkText(headings[1]));
      if (entries.length) {
        const legend = document.createElement('div');
        legend.className = cssPrefix + '-heading__legend';
        const title = inkText(svg.querySelector('[data-cfx-role="legend-title"]'));
        if (title) {
          const caption = document.createElement('span');
          caption.className = cssPrefix + '-heading__legend-title';
          caption.textContent = title;
          legend.append(caption);
        }
        entries.forEach(entry => {
          const label = entry.querySelector('[data-cfx-role="legend-label"]');
          const marks = Array.from(entry.children).filter(child => child !== label && !child.contains(label));
          const item = document.createElement('span');
          item.className = cssPrefix + '-heading__item';
          const bounds = unionBounds(marks);
          if (bounds) {
            // The swatch is the legend's own artwork, so any status, node or edge mark carries over unchanged.
            const swatch = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            swatch.setAttribute('viewBox', [bounds.x - 1, bounds.y - 1, bounds.right - bounds.x + 2, bounds.bottom - bounds.y + 2].map(value => value.toFixed(2)).join(' '));
            swatch.setAttribute('aria-hidden', 'true');
            marks.forEach(mark => swatch.append(mark.cloneNode(true)));
            item.append(swatch);
          }
          item.append(document.createTextNode(inkText(label)));
          legend.append(item);
        });
        heading.append(legend);
      }
      (ensureCard() || wrapper).prepend(heading);
      wrapper.setAttribute('data-cfx-html-heading', 'true');
    };
    const dropHeading = () => {
      wrapper.querySelector('[data-cfx-topology-heading]')?.remove();
      wrapper.removeAttribute('data-cfx-html-heading');
    };
    const applyReadableStart = () => {
      const zoom = readableZoom();
      if (zoom <= 1.001) {
        // A widened page can make an earlier magnified start unnecessary; return to the whole drawing.
        if (readableStart) applyViewport({ zoom: 1, panX: 0, panY: 0 });
        readableStart = null;
        wrapper.removeAttribute('data-cfx-readable-zoom');
        wrapper.style.removeProperty('--cfx-topology-readable-height');
        dropHeading();
        return false;
      }
      ensureCard();
      liftHeading();
      const before = viewportMetrics();
      const height = Math.round(Math.min(before.svgHeight * zoom, Math.max(320, Math.min((window.innerHeight || 800) * 0.72, 760))));
      wrapper.setAttribute('data-cfx-readable-zoom', zoom.toFixed(3));
      wrapper.style.setProperty('--cfx-topology-readable-height', height + 'px');
      // Taking the frame height can add or remove a page scrollbar and narrow the drawing, so measure again inside it.
      const framed = Math.max(zoom, readableZoom());
      wrapper.setAttribute('data-cfx-readable-zoom', framed.toFixed(3));
      // Start where reading starts: the top of the diagram below its lifted heading, at the inline-start edge.
      const metrics = viewportMetrics();
      const unit = drawingUnit(metrics);
      const originX = metrics.svgWidth / 2;
      const originY = metrics.svgHeight / 2;
      const rtl = window.getComputedStyle(wrapper).direction === 'rtl';
      const viewBox = topologySvg()?.viewBox?.baseVal;
      const content = wrapper.hasAttribute('data-cfx-html-heading') ? elementBounds(wrapper.querySelector('[data-cfx-role="topology"]')) : null;
      const margin = 12;
      const top = content ? Math.max(0, content.y - margin) : 0;
      const left = content ? Math.max(0, content.x - margin) : 0;
      const right = content && viewBox ? Math.min(viewBox.width, content.x + content.width + margin) : (viewBox ? viewBox.width : metrics.svgWidth / (unit || 1));
      readableStart = {
        zoom: framed,
        panX: rtl ? metrics.width - originX - framed * (right * unit - originX) : framed * (originX - left * unit) - originX,
        panY: framed * (originY - top * unit) - originY
      };
      // The opening view is placed, not animated: settle the transform before transitions resume.
      wrapper.setAttribute('data-cfx-topology-settling', 'true');
      applyViewport(readableStart);
      const settled = topologySvg();
      if (settled) window.getComputedStyle(settled).transform;
      wrapper.removeAttribute('data-cfx-topology-settling');
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-readable-start', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), state: viewportState() } }));
      return true;
    };    // Moves the viewport to elements without dropping below the readable zoom: everything when it fits, otherwise the first one.
    const revealElements = elements => {
      const items = Array.from(elements || []).filter(isViewportVisible);
      if (!items.length || !viewportControls) return false;
      const svg = topologySvg();
      const viewBox = svg?.viewBox?.baseVal;
      const boxes = items.map(elementBounds).filter(box => box);
      if (!viewBox || !boxes.length) return false;
      const metrics = viewportMetrics();
      const unit = drawingUnit(metrics);
      const frame = list => list.reduce((current, box) => ({
        x: Math.min(current.x, box.x), y: Math.min(current.y, box.y),
        right: Math.max(current.right, box.x + box.width), bottom: Math.max(current.bottom, box.y + box.height)
      }), { x: list[0].x, y: list[0].y, right: list[0].x + list[0].width, bottom: list[0].y + list[0].height });
      const padding = 44;
      const all = frame(boxes);
      const fitZoom = Math.min(metrics.width / ((all.right - all.x) * unit + padding * 2), metrics.availableHeight / ((all.bottom - all.y) * unit + padding * 2));
      const minimum = readableZoom();
      const target = fitZoom >= minimum ? all : frame([boxes[0]]);
      const zoom = clamp(fitZoom >= minimum ? Math.min(fitZoom, Math.max(minimum, 2)) : minimum, 0.001, maximumZoom());
      const offsetX = (metrics.svgWidth - viewBox.width * unit) / 2;
      const offsetY = (metrics.svgHeight - viewBox.height * unit) / 2;
      const centerX = ((target.x + target.right) / 2 - viewBox.x) * unit + offsetX;
      const centerY = ((target.y + target.bottom) / 2 - viewBox.y) * unit + offsetY;
      const originX = metrics.svgWidth / 2;
      const originY = metrics.svgHeight / 2;
      applyViewport({ zoom, panX: metrics.width / 2 - originX - zoom * (centerX - originX), panY: metrics.availableHeight / 2 - originY - zoom * (centerY - originY) });
      emitViewport();
      return true;
    };
    const findState = () => ({
      query: String(findPanel?.querySelector('[data-cfx-topology-find]')?.value || '').trim(),
      group: findPanel?.querySelector('[data-cfx-topology-find-group]')?.value || '',
      kind: findPanel?.querySelector('[data-cfx-topology-find-kind]')?.value || ''
    });
    const findMatches = state => {
      const query = state.query.toLowerCase();
      return Array.from(wrapper.querySelectorAll('[data-cfx-role="topology-node"]')).filter(node => isViewportVisible(node)
        && (!state.group || attr(node, 'data-group-id') === state.group)
        && (!state.kind || attr(node, 'data-node-kind') === state.kind)
        && (!query || topologyFilterSearchText(node).includes(query)));
    };
    // Matches stay in context: everything else dims, edges between two matches stay lit, and the viewport moves to them.
    const applyFind = reveal => {
      const state = findState();
      const summary = findPanel?.querySelector('[data-cfx-topology-find-summary]');
      const active = !!(state.query || state.group || state.kind);
      if (!active) {
        highlight({});
        wrapper.removeAttribute('data-cfx-find-count');
        if (summary) summary.textContent = '';
        wrapper.dispatchEvent(new CustomEvent('cfx-topology-find', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), ...state, nodeIds: [] } }));
        return [];
      }
      const matches = findMatches(state);
      const nodeIds = matches.map(node => attr(node, 'data-node-id'));
      const matched = new Set(nodeIds);
      const edgeIds = Array.from(wrapper.querySelectorAll('[data-cfx-role="topology-edge"]'))
        .filter(edge => matched.has(attr(edge, 'data-source-node-id')) && matched.has(attr(edge, 'data-target-node-id')))
        .map(edge => attr(edge, 'data-edge-id'));
      highlight({ nodeIds, edgeIds, dim: true });
      wrapper.setAttribute('data-cfx-find-count', String(matches.length));
      const total = Array.from(wrapper.querySelectorAll('[data-cfx-role="topology-node"]')).filter(isViewportVisible).length;
      if (summary) summary.textContent = matches.length
        ? uiText('TopologyFindSummary', '{count} of {total} nodes match', { count: matches.length, total })
        : uiText('TopologyFindNone', 'No matching nodes');
      if (reveal && matches.length) revealElements(matches);
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-find', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), ...state, nodeIds, edgeIds } }));
      return matches;
    };
    const clearFind = () => {
      findPanel?.querySelectorAll('input,select').forEach(control => { control.value = ''; });
      applyFind(false);
    };
    const bindViewportNavigation = () => {
      if (!hostViewport) applyReadableStart();
      if (typeof ResizeObserver === 'function') {
        let width = viewport.clientWidth;
        const observer = new ResizeObserver(() => {
          if (viewport.clientWidth === width) return;
          width = viewport.clientWidth;
          if (!viewportTouched && !hostViewport) applyReadableStart();
        });
        observer.observe(viewport);
        lifetime.own(() => observer.disconnect());
      }
      const editable = target => target instanceof Element && target.matches('input,textarea,select,[contenteditable="true"]');
      listen(wrapper, 'keydown', event => {
        if (event.altKey || event.ctrlKey || event.metaKey || editable(event.target)) return;
        const key = event.key;
        if (key === '+' || key === '=') zoomBy(1.2);
        else if (key === '-' || key === '_') zoomBy(0.8333333333);
        else if (key === '0') fitViewport();
        else if (event.target === viewport && key.startsWith('Arrow')) {
          const step = event.shiftKey ? 160 : 48;
          const state = viewportState();
          applyViewport({ zoom: state.zoom, panX: state.panX + (key === 'ArrowLeft' ? step : key === 'ArrowRight' ? -step : 0), panY: state.panY + (key === 'ArrowUp' ? step : key === 'ArrowDown' ? -step : 0) });
          emitViewport();
        } else return;
        event.preventDefault();
      });
    };
    const bindFindControls = () => {
      if (!findPanel) return;
      ensureCard();
      const search = findPanel.querySelector('[data-cfx-topology-find]');
      findPanel.querySelectorAll('select').forEach(control => listen(control, 'change', () => applyFind(true)));
      if (search) {
        listen(search, 'input', () => applyFind(true));
        listen(search, 'keydown', event => {
          if (event.key === 'Escape' && search.value) {
            event.preventDefault();
            event.stopPropagation();
            clearFind();
          } else if (event.key === 'Enter') {
            event.preventDefault();
            const first = applyFind(true)[0];
            if (!first) return;
            select(first);
            focusNode(first);
          }
        });
      }
      listen(wrapper, 'cfx-topology-set-find', event => {
        const detail = event.detail || {};
        if (search && detail.query !== undefined) search.value = detail.query || '';
        const group = findPanel.querySelector('[data-cfx-topology-find-group]');
        if (group && detail.group !== undefined) group.value = detail.group || '';
        const kind = findPanel.querySelector('[data-cfx-topology-find-kind]');
        if (kind && detail.kind !== undefined) kind.value = detail.kind || '';
        applyFind(detail.reveal !== false);
      });
    };
    const forceSearchText = element => [
      attr(element, 'data-node-id'), attr(element, 'data-node-label'), attr(element, 'data-node-kind'), attr(element, 'data-group-id'),
      attr(element, 'data-edge-id'), attr(element, 'data-edge-label'), attr(element, 'data-edge-secondary-label'), attr(element, 'data-edge-tertiary-label'), attr(element, 'data-edge-kind'), attr(element, 'data-source-node-id'), attr(element, 'data-target-node-id'),
      attr(element, 'data-group-label'), attr(element, 'data-group-symbol'), element.textContent || ''
    ].join(' ').toLowerCase();
    const cssEscape = value => window.CSS && CSS.escape ? CSS.escape(value) : String(value).replace(/["\\]/g, '\\$&');
    const forceGraphState = () => ({
      query: ((forceGraphPanel && forceGraphPanel.querySelector('[data-cfx-force-search]')) || {}).value || '',
      status: ((forceGraphPanel && forceGraphPanel.querySelector('[data-cfx-force-status]')) || {}).value || '',
      group: ((forceGraphPanel && forceGraphPanel.querySelector('[data-cfx-force-group]')) || {}).value || '',
      edges: !!(forceGraphPanel && forceGraphPanel.querySelector('[data-cfx-force-toggle="edges"]:checked')),
      focus: !!(forceGraphPanel && forceGraphPanel.querySelector('[data-cfx-force-toggle="focus"]:checked')),
      labels: !!(forceGraphPanel && forceGraphPanel.querySelector('[data-cfx-force-toggle="edge-labels"]:checked')),
      groups: !!(forceGraphPanel && forceGraphPanel.querySelector('[data-cfx-force-toggle="groups"]:checked')),
      hideMovingEdges: !!(forceGraphPanel && forceGraphPanel.querySelector('[data-cfx-force-toggle="hide-moving-edges"]:checked'))
    });
    const setForceHidden = (selector, predicate) => {
      wrapper.querySelectorAll(selector).forEach(element => element.classList.toggle('cfx-topology-html-force-hidden', predicate(element)));
    };
    const applyForceGraphFilters = () => {
      if (!forceGraphControls || !forceGraphPanel) return;
      const state = forceGraphState();
      const query = state.query.trim().toLowerCase();
      const visibleNodes = new Set();
      const queryNodes = new Set();
      const statusNodes = new Set();
      if (query) {
        wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => {
          if (!forceSearchText(edge).includes(query)) return;
          queryNodes.add(attr(edge, 'data-source-node-id'));
          queryNodes.add(attr(edge, 'data-target-node-id'));
        });
        wrapper.querySelectorAll('[data-cfx-role="topology-group"]').forEach(group => {
          if (!forceSearchText(group).includes(query)) return;
          const groupId = attr(group, 'data-group-id');
          wrapper.querySelectorAll('[data-cfx-role="topology-node"][data-group-id="' + cssEscape(groupId) + '"]').forEach(node => queryNodes.add(attr(node, 'data-node-id')));
        });
      }
      if (state.status) {
        wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => {
          if (attr(edge, 'data-cfx-status') !== state.status) return;
          statusNodes.add(attr(edge, 'data-source-node-id'));
          statusNodes.add(attr(edge, 'data-target-node-id'));
        });
      }
      wrapper.setAttribute('data-cfx-force-edges-visible', state.edges ? 'true' : 'false');
      wrapper.setAttribute('data-cfx-force-focus', state.focus ? 'true' : 'false');
      wrapper.setAttribute('data-cfx-force-edge-labels-visible', state.labels ? 'true' : 'false');
      wrapper.setAttribute('data-cfx-force-groups-visible', state.groups ? 'true' : 'false');
      wrapper.setAttribute('data-cfx-force-hide-moving-edges', state.hideMovingEdges ? 'true' : 'false');
      wrapper.querySelectorAll('[data-cfx-role="topology-node"]').forEach(node => {
        const groupOk = !state.group || attr(node, 'data-group-id') === state.group;
        const statusOk = !state.status || attr(node, 'data-cfx-status') === state.status || statusNodes.has(attr(node, 'data-node-id'));
        const queryOk = !query || forceSearchText(node).includes(query) || queryNodes.has(attr(node, 'data-node-id'));
        const visible = groupOk && statusOk && queryOk;
        node.classList.toggle('cfx-topology-html-force-hidden', !visible);
        wrapper.querySelectorAll('[data-cfx-role="topology-node-status"][data-node-id="' + cssEscape(attr(node, 'data-node-id')) + '"]').forEach(status => status.classList.toggle('cfx-topology-html-force-hidden', !visible));
        if (visible) visibleNodes.add(attr(node, 'data-node-id'));
      });
      const nodeById = id => wrapper.querySelector('[data-cfx-role="topology-node"][data-node-id="' + cssEscape(id) + '"]');
      setForceHidden('[data-cfx-role="topology-edge"]', edge => {
        const sourceId = attr(edge, 'data-source-node-id');
        const targetId = attr(edge, 'data-target-node-id');
        const source = nodeById(sourceId);
        const target = nodeById(targetId);
        const endpointsVisible = visibleNodes.has(sourceId) && visibleNodes.has(targetId);
        const edgeQueryOk = !query || forceSearchText(edge).includes(query) || (source && forceSearchText(source).includes(query)) || (target && forceSearchText(target).includes(query));
        const edgeStatusOk = !state.status || attr(edge, 'data-cfx-status') === state.status || (source && attr(source, 'data-cfx-status') === state.status) || (target && attr(target, 'data-cfx-status') === state.status);
        return !state.edges || !endpointsVisible || !edgeQueryOk || !edgeStatusOk;
      });
      setForceHidden(edgeAnnotationSelector, label => !state.labels || !state.edges || !wrapper.querySelector('[data-cfx-role="topology-edge"][data-edge-id="' + cssEscape(attr(label, 'data-edge-id')) + '"]:not(.cfx-topology-html-force-hidden)'));
      syncTopologyGroupVisibility();
      syncTopologyHighlightAppearance();
      const detail = publishTopologyFilterSummary();
      wrapper.dispatchEvent(new CustomEvent('cfx-topology-force-filter', { bubbles: true, composed: true, detail: { ...detail, query: state.query, status: state.status, group: state.group, kind: '' } }));
      restoreForceFocusLabels();
    };
    const clearForceFocusLabels = () => {
      if (!forceGraphControls) return;
      const state = forceGraphPanel ? forceGraphState() : { labels: false };
      wrapper.querySelectorAll('.cfx-topology-html-force-focus-label').forEach(label => {
        label.classList.remove('cfx-topology-html-force-focus-label');
        if (!state.labels) label.classList.add('cfx-topology-html-force-hidden');
      });
    };
    const selectedFocusElement = () => {
      const kind = wrapper.getAttribute('data-cfx-selection-kind') || '';
      const id = wrapper.getAttribute('data-cfx-selection-id') || '';
      return kind && id ? findSelection({ kind, id }) : null;
    };
    const restoreForceFocusLabels = () => {
      if (!forceGraphControls || !forceGraphPanel) return;
      const selected = selectedFocusElement();
      if (selected && isViewportVisible(selected)) applyForceFocusLabels(identity(selected));
      else clearForceFocusLabels();
    };
    const applyForceFocusLabels = detail => {
      if (!forceGraphControls || !forceGraphPanel) return;
      const state = forceGraphState();
      if (!state.focus || !state.edges) {
        clearForceFocusLabels();
        return;
      }
      detail.related = detail.related || related(detail);
      const edgeIds = new Set(detail.related.edgeIds || []);
      if (detail.kind === 'edge') edgeIds.add(detail.id);
      wrapper.querySelectorAll(edgeAnnotationSelector).forEach(label => {
        const edgeId = attr(label, 'data-edge-id');
        const edge = wrapper.querySelector('[data-cfx-role="topology-edge"][data-edge-id="' + cssEscape(edgeId) + '"]:not(.cfx-topology-html-force-hidden)');
        const active = edgeIds.has(edgeId) && !!edge;
        label.classList.toggle('cfx-topology-html-force-focus-label', active);
        if (active) label.classList.remove('cfx-topology-html-force-hidden');
        else if (!state.labels) label.classList.add('cfx-topology-html-force-hidden');
      });
    };
    // Nodes are the chart's tab stops, a linked node through its own link. Groups and edges, and their links, are reached
    // with the arrow keys from a node, so Tab doesn't cross every edge before the first node. A downloaded diagram has no
    // runtime to move with arrows, so it gets those tab stops back (see serializeSvg).
    const leaveTabOrder = element => {
      if (!element.hasAttribute('data-cfx-live-tabindex')) element.setAttribute('data-cfx-live-tabindex', element.getAttribute('tabindex') ?? '');
      element.setAttribute('tabindex', '-1');
    };
    // Only what a node's arrows can reach leaves the tab order; anything else, such as an edge between two groups or a
    // parent group, keeps its tab stop.
    // Worked out in one pass over nodes, edges and groups, the same relations the arrows follow: a node's edges, its group
    // and the groups at those edges' ends.
    const reachable = new Set();
    const nodeIds = new Set();
    const reachableGroups = new Set();
    wrapper.querySelectorAll('[data-cfx-role="topology-node"]').forEach(node => {
      nodeIds.add(attr(node, 'data-node-id'));
      if (attr(node, 'data-group-id')) reachableGroups.add(attr(node, 'data-group-id'));
    });
    wrapper.querySelectorAll('[data-cfx-role="topology-edge"]').forEach(edge => {
      if (!nodeIds.has(attr(edge, 'data-source-node-id')) && !nodeIds.has(attr(edge, 'data-target-node-id'))) return;
      reachable.add(edge);
      ['data-source-group-id', 'data-target-group-id'].forEach(name => { if (attr(edge, name)) reachableGroups.add(attr(edge, name)); });
    });
    // The arrows reach the first element of a group id, as the selection does; another one with the same id, such as a
    // geographic callout, keeps its own tab stop.
    const claimedGroups = new Set();
    wrapper.querySelectorAll('[data-cfx-role="topology-group"]').forEach(group => {
      const id = attr(group, 'data-group-id');
      if (!reachableGroups.has(id) || claimedGroups.has(id)) return;
      claimedGroups.add(id);
      reachable.add(group);
    });
    lifetime.own(() => wrapper.querySelectorAll('[data-cfx-live-tabindex]').forEach(restoreTabOrder));
    wrapper.querySelectorAll(selectables).forEach(element => {
      const link = nodeLink(element);
      const node = element.matches('[data-cfx-role="topology-node"]');
      if (!node && reachable.has(element)) { leaveTabOrder(element); if (link) leaveTabOrder(link); }
      else if (!element.hasAttribute('tabindex')) element.setAttribute('tabindex', link ? '-1' : '0');
      if (!link && !element.hasAttribute('role')) element.setAttribute('role', 'button');
      // Static SVG keeps the derived name in data-cfx-description; a focusable control needs it as its accessible name.
      if (!element.hasAttribute('aria-label') && element.hasAttribute('data-cfx-description')) element.setAttribute('aria-label', element.getAttribute('data-cfx-description'));
      listen(element, 'pointerenter', () => hover(element));
      listen(element, 'pointerleave', () => {
        clearHover();
        wrapper.dispatchEvent(new CustomEvent('cfx-topology-hover-clear', { bubbles: true, composed: true }));
      });
      // A linked node is focused through its own link, so the link's focus previews the node.
      const focusTarget = nodeLink(element) || element;
      listen(focusTarget, 'focus', () => hover(element));
      listen(focusTarget, 'blur', () => {
        clearHover();
        wrapper.dispatchEvent(new CustomEvent('cfx-topology-hover-clear', { bubbles: true, composed: true }));
      });
    });
    const initiallySelected = Array.from(wrapper.querySelectorAll(selectables)).find(element => wrapper.__cfxTopologySelectionHydrated
      ? element.getAttribute('aria-selected') === 'true' : attr(element, 'data-cfx-selected') === 'true');
    wrapper.__cfxTopologySelectionHydrated = true;
    if (initiallySelected) hydrateSelected(initiallySelected);
    else renderSelectionPanel(null);
    if (viewportControls) {
      applyViewport(viewportState());
      wrapper.querySelectorAll('[data-cfx-topology-zoom]').forEach(button => {
        listen(button, 'click', () => zoomBy(attr(button, 'data-cfx-topology-zoom') === 'in' ? 1.2 : 0.8333333333));
      });
      wrapper.querySelectorAll('[data-cfx-topology-mode]').forEach(button => {
        listen(button, 'click', () => setViewportMode(attr(button, 'data-cfx-topology-mode')));
      });
      wrapper.querySelectorAll('[data-cfx-topology-fit]').forEach(button => {
        listen(button, 'click', () => fitViewport());
      });
      wrapper.querySelectorAll('[data-cfx-topology-reset]').forEach(button => {
        listen(button, 'click', () => resetViewport());
      });
      let drag = null;
      let suppressClick = false;
      const endViewportDrag = (event, canceled = false, emit = true) => {
        if (!drag || (event && drag.id !== event.pointerId)) return;
        const ended = drag;
        drag = null;
        suppressClick = ended.moved && !canceled;
        try { if (viewport.releasePointerCapture) viewport.releasePointerCapture(ended.id); } catch { }
        if (forceGraphMotionTimer) lifetime.clearTimeout(forceGraphMotionTimer);
        forceGraphMotionTimer = null;
        wrapper.removeAttribute('data-cfx-force-moving-edges');
        wrapper.removeAttribute('data-cfx-topology-dragging');
        wrapper.querySelectorAll('.cfx-topology-html-force-moving').forEach(edge => edge.classList.remove('cfx-topology-html-force-moving'));
        if (ended.moved && emit) emitViewport();
      };
      lifetime.own(() => endViewportDrag(null, true, false));
      const isViewportChrome = target => target instanceof Element && target.closest('.cfx-topology-controls,.cfx-topology-scenarios,.cfx-topology-scenario-panel,.cfx-topology-selection-panel,.cfx-topology-force-controls');
      const wheelMod = wrapper.getAttribute('data-cfx-wheel-zoom') === 'modifier';
      listen(viewport, 'wheel', event => {
        if (isViewportChrome(event.target)) return;
        if (wheelMod && !event.ctrlKey && !event.metaKey && document.fullscreenElement !== wrapper) return;
        event.preventDefault();
        zoomBy(event.deltaY < 0 ? 1.08 : 0.92, event);
      }, { passive: false });
      listen(viewport, 'pointerdown', event => {
        if (event.button !== 0) return;
        if (isViewportChrome(event.target)) return;
        if (!(event.target instanceof Element && event.target.closest(selectables))) event.preventDefault();
        const state = viewportState();
        suppressClick = false;
        drag = { id: event.pointerId, x: event.clientX, y: event.clientY, panX: state.panX, panY: state.panY, moved: false };
        wrapper.setAttribute('data-cfx-topology-dragging', 'true');
      });
      listen(viewport, 'pointermove', event => {
        if (!drag || drag.id !== event.pointerId) return;
        const dx = event.clientX - drag.x;
        const dy = event.clientY - drag.y;
        if (Math.abs(dx) > 2 || Math.abs(dy) > 2) {
          // Capturing a simple press retargets its click away from the semantic node or link.
          if (!drag.moved) {
            try { if (viewport.setPointerCapture) viewport.setPointerCapture(event.pointerId); } catch { }
          }
          drag.moved = true;
          suppressClick = true;
          markForceGraphMoving();
        }
        applyViewport({ zoom: viewportState().zoom, panX: drag.panX + dx, panY: drag.panY + dy });
      });
      // Before movement starts there is no capture, so release can occur outside this viewport.
      listen(window, 'pointerup', event => endViewportDrag(event), true);
      listen(window, 'pointercancel', event => endViewportDrag(event, true), true);
      listen(window, 'blur', () => endViewportDrag(null, true));
      listen(viewport, 'lostpointercapture', event => {
        // A touch node's implicit capture can end when the viewport acquires the moving gesture.
        if (event.target === viewport) endViewportDrag(event, true);
      });
      listen(wrapper, 'cfx-topology-set-viewport', event => {
        applyViewport(event.detail || {});
        emitViewport();
      });
      listen(wrapper, 'cfx-topology-reset-viewport', () => resetViewport());
      listen(wrapper, 'cfx-topology-fit-visible', event => {
        const detail = event.detail || {};
        if (detail.kind && detail.id) {
          const element = findSelection(detail);
          if (element) {
            fitViewportToElements([element]);
            return;
          }
        }

        fitVisibleTopology();
      });
      listen(wrapper, 'click', event => {
        if (isViewportChrome(event.target)) return;
        if (!suppressClick) return;
        suppressClick = false;
        event.preventDefault();
        event.stopPropagation();
      }, true);
      bindViewportNavigation();
    }
    bindFindControls();
    if (exportControls) {
      wrapper.querySelectorAll('[data-cfx-topology-export]').forEach(button => {
        listen(button, 'click', () => {
          if (attr(button, 'data-cfx-topology-export') === 'png') exportPng();
          else exportSvg();
        });
      });
    }
    if (fullscreenControl) {
      wrapper.querySelectorAll('[data-cfx-topology-fullscreen]').forEach(button => {
        listen(button, 'click', () => toggleFullscreen());
      });
      listen(document, 'fullscreenchange', setFullscreenState);
      setFullscreenState();
    }
    if (forceGraphControls && forceGraphPanel) {
      forceGraphPanel.querySelectorAll('input,select').forEach(control => {
        const filterAndReveal = () => {
          applyForceGraphFilters();
          // Query changes reveal results; appearance toggles preserve the reader's viewport.
          if (control.matches('[data-cfx-force-search],[data-cfx-force-status],[data-cfx-force-group]')) fitVisibleTopology();
        };
        listen(control, control.tagName === 'SELECT' ? 'change' : 'input', filterAndReveal);
      });
      listen(wrapper, 'cfx-topology-force-filter-set', event => {
        const detail = event.detail || {};
        if (forceGraphPanel.querySelector('[data-cfx-force-search]') && detail.query !== undefined) forceGraphPanel.querySelector('[data-cfx-force-search]').value = detail.query || '';
        if (forceGraphPanel.querySelector('[data-cfx-force-status]') && detail.status !== undefined) forceGraphPanel.querySelector('[data-cfx-force-status]').value = detail.status || '';
        if (forceGraphPanel.querySelector('[data-cfx-force-group]') && detail.group !== undefined) forceGraphPanel.querySelector('[data-cfx-force-group]').value = detail.group || '';
        applyForceGraphFilters();
      });
      applyForceGraphFilters();
    }
    listen(wrapper, 'cfx-topology-set-filter', event => applyTopologyFilter(event.detail || {}));
    listen(wrapper, 'cfx-topology-clear-filter', () => clearTopologyFilter());
    if (scenarioControls) {
      if (scenarioControlMode === 'checkboxes') {
        wrapper.querySelectorAll('[data-cfx-topology-scenario-toggle]').forEach(input => {
          const scenarioId = attr(input, 'data-cfx-topology-scenario-toggle');
          listen(input, 'change', () => setScenarioFilters(Array.from(wrapper.querySelectorAll('[data-cfx-topology-scenario-toggle]:checked')).map(item => attr(item, 'data-cfx-topology-scenario-toggle'))));
          listen(input, 'pointerenter', () => previewScenario(scenarioId));
          listen(input, 'pointerleave', clearScenarioPreview);
          listen(input, 'focus', () => previewScenario(scenarioId));
          listen(input, 'blur', clearScenarioPreview);
        });
      } else {
        wrapper.querySelectorAll('[data-cfx-topology-scenario]').forEach(button => {
          const scenarioId = attr(button, 'data-cfx-topology-scenario');
          listen(button, 'click', () => setScenario(scenarioId));
          listen(button, 'pointerenter', () => previewScenario(scenarioId));
          listen(button, 'pointerleave', clearScenarioPreview);
          listen(button, 'focus', () => previewScenario(scenarioId));
          listen(button, 'blur', clearScenarioPreview);
        });
      }
      listen(wrapper, 'cfx-topology-set-scenario', event => setScenario((event.detail || {}).scenarioId || ''));
      listen(wrapper, 'cfx-topology-set-scenario-filters', event => setScenarioFilters((event.detail || {}).scenarioIds || []));
      listen(wrapper, 'cfx-topology-clear-scenario', () => setScenario(''));
      listen(wrapper, 'cfx-topology-set-scenario-step', event => setScenarioStep((event.detail || {}).index, false));
      wrapper.querySelectorAll('[data-cfx-scenario-step-control]').forEach(button => {
        listen(button, 'click', () => {
          const action = attr(button, 'data-cfx-scenario-step-control');
          if (action === 'previous') stepScenario(-1);
          else if (action === 'next') stepScenario(1);
          else if (action === 'play') playScenario();
          else if (action === 'reset') { stopScenarioPlayback(); clearScenarioStep(); }
          else if (action === 'link') copyScenarioLink();
        });
      });
      const scrubber = scenarioPanel ? scenarioPanel.querySelector('[data-cfx-scenario-scrubber]') : null;
      if (scrubber) listen(scrubber, 'input', () => { stopScenarioPlayback(); setScenarioStep(Number(scrubber.value) - 1, false); });
      if (scenarioPanel) listen(scenarioPanel, 'keydown', event => {
        if (event.altKey || event.ctrlKey || event.metaKey) return;
        if (event.target instanceof Element && event.target.matches('input,textarea,select')) return;
        const route = scenarioRoute(attr(wrapper, 'data-cfx-active-scenario'));
        if (!route || !route.steps.length) return;
        const key = String(event.key || '').toLowerCase();
        if (key === 'n' || key === 'arrowright') stepScenario(1);
        else if (key === 'b' || key === 'arrowleft') stepScenario(-1);
        else if (key === 'p') playScenario();
        else if (key === 'r' || key === 'home') { stopScenarioPlayback(); setScenarioStep(0, false); }
        else if (key === 'e' || key === 'end') { stopScenarioPlayback(); setScenarioStep(route.steps.length - 1, false); }
        else return;
        event.preventDefault();
      });
      const stepsList = scenarioPanel ? scenarioPanel.querySelector('[data-cfx-scenario-panel-steps]') : null;
      if (stepsList) {
        const focusStep = target => { const item = target instanceof Element ? target.closest('[data-cfx-scenario-step-index]') : null; if (item && stepsList.contains(item)) setScenarioStep(Number(attr(item, 'data-cfx-scenario-step-index')) - 1, false); };
        listen(stepsList, 'click', event => focusStep(event.target));
        listen(stepsList, 'keydown', event => { if (event.key !== 'Enter' && event.key !== ' ') return; event.preventDefault(); focusStep(event.target); });
      }
      // A scenario the reader cleared stays cleared; only an address that names none falls back to the authored one.
      const urlScenario = scenarioUrlParam('scenario');
      const initialScenario = urlScenario ?? attr(wrapper, 'data-cfx-active-scenario');
      const initialScenarioStep = scenarioUrlParam('scenarioStep');
      if (scenarioControlMode === 'checkboxes') setScenarioFilters(initialScenario ? scenarioIdTokens(initialScenario) : urlScenario === '' ? [] : Array.from(wrapper.querySelectorAll('[data-cfx-topology-scenario-toggle]:checked')).map(item => attr(item, 'data-cfx-topology-scenario-toggle')), false, false);
      else setScenario(initialScenario, false, false);
      if (initialScenarioStep && (scenarioControlMode !== 'checkboxes' || attr(wrapper, 'data-cfx-active-scenario'))) setScenarioStep(initialScenarioStep, false, false, false);
      const initialRoute = scenarioRoute(attr(wrapper, 'data-cfx-active-scenario'));
      const reducedMotion = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
      if (initialRoute && initialRoute.autoPlay && !initialScenarioStep && !reducedMotion) playScenario();
    }
    // A member link inside a sibling card opens its own target rather than selecting the card around it.
    const siblingRowLink = target => target instanceof Element && !!target.closest('a[data-cfx-role="topology-sibling-row-host"]');
    // A node, edge or group the author linked sits inside an SVG link of its own; activating it selects it and follows the link.
    const hostLink = element => { const host = element.closest('a[data-cfx-role$="-host"]'); return host && wrapper.contains(host) ? host : null; };
    // A linked node's pointer-only hit area, painted below every node, stands for that node: a click there selects it, and
    // the area takes no pointer while the node is filtered out.
    let forwarding = false;
    const hitAreas = Array.from(wrapper.querySelectorAll('a[data-cfx-role="topology-node-hit-host"][data-cfx-pointer-for]'));
    const hitNodes = new Map(hitAreas.length ? Array.from(wrapper.querySelectorAll('[data-cfx-role="topology-node"][data-node-id]')).map(node => [attr(node, 'data-node-id'), node]) : []);
    const hitNode = hit => hitNodes.get(attr(hit, 'data-cfx-pointer-for')) || null;
    // Exact class tokens, so a page's own class prefix or a longer class name never reads as hidden.
    const hiddenClasses = ['cfx-topology-html-filter-hidden', 'cfx-topology-html-force-hidden'];
    const filterHidden = { test: value => String(value).split(/\s+/).some(token => hiddenClasses.includes(token)) };
    const nodeHidden = node => !node || hiddenClasses.some(name => node.closest('.' + name));
    // A hidden node's own link leaves the tab order with it and comes back when the node does.
    const syncHitAreas = () => {
      hitAreas.forEach(hit => { if (nodeHidden(hitNode(hit))) hit.setAttribute('pointer-events', 'none'); else hit.removeAttribute('pointer-events'); });
      wrapper.querySelectorAll('a[data-cfx-role="topology-node-host"]').forEach(host => {
        const hidden = nodeHidden(host.querySelector('[data-cfx-role="topology-node"]'));
        if (hidden && !host.hasAttribute('data-cfx-filtered-tabindex')) { host.setAttribute('data-cfx-filtered-tabindex', host.getAttribute('tabindex') ?? ''); host.setAttribute('tabindex', '-1'); }
        else if (!hidden && host.hasAttribute('data-cfx-filtered-tabindex')) {
          const original = host.getAttribute('data-cfx-filtered-tabindex');
          if (original) host.setAttribute('tabindex', original); else host.removeAttribute('tabindex');
          host.removeAttribute('data-cfx-filtered-tabindex');
        }
      });
    };
    if (hitAreas.length || wrapper.querySelector('a[data-cfx-role="topology-node-host"]')) {
      // Only a change in what filters hide matters; hover and selection classes leave the hit areas alone.
      const hitObserver = new MutationObserver(records => {
        if (records.some(record => filterHidden.test(record.oldValue || '') !== filterHidden.test(record.target.getAttribute('class') || ''))) syncHitAreas();
      });
      hitObserver.observe(wrapper, { subtree: true, attributes: true, attributeFilter: ['class'], attributeOldValue: true });
      lifetime.own(() => hitObserver.disconnect());
      syncHitAreas();
      // The hit area stands for its node, so focus stays with the node rather than moving to the hidden link.
      hitAreas.forEach(hit => listen(hit, 'mousedown', event => event.preventDefault()));
    }
    listen(wrapper, 'click', event => {
      if (siblingRowLink(event.target)) return;
      const hit = event.target instanceof Element ? event.target.closest('a[data-cfx-role="topology-node-hit-host"]') : null;
      const element = hit ? hitNode(hit) : ownerOf(event.target);
      // A node a filter hides takes no activation, through its link or otherwise.
      if (element && nodeLink(element) && nodeHidden(element)) { event.preventDefault(); return; }
      if (forwarding) { forwarding = false; return; }
      if (hit && element) focusNode(element);
      if (!element || !wrapper.contains(element)) return;
      if (!hostLink(element)) event.preventDefault();
      select(element);
    });
    // Focus that arrives any other way than the arrows starts a fresh cycle. Tab from an item the arrows reached carries on
    // from the node they started at, so it moves to the next node rather than back to the first.
    const endNavigation = () => { wrapper.removeAttribute('data-cfx-navigation-source'); wrapper.removeAttribute('data-cfx-navigation-target'); };
    listen(wrapper, 'pointerdown', endNavigation);
    listen(wrapper, 'keydown', event => {
      if (event.key !== 'Tab') return;
      const owner = ownerOf(event.target);
      const source = attr(wrapper, 'data-cfx-navigation-source');
      if (owner && source && attr(wrapper, 'data-cfx-navigation-target') === elementKey(owner) && !owner.matches('[data-cfx-role="topology-node"]')) {
        const split = source.indexOf(':');
        const start = findSelection({ kind: source.slice(0, split), id: source.slice(split + 1) });
        if (start) focusNode(start);
      }
      endNavigation();
    }, true);
    listen(wrapper, 'keydown', event => {
      if (event.key === 'Escape') {
        clear();
        wrapper.dispatchEvent(new CustomEvent('cfx-topology-clear', { bubbles: true, composed: true }));
        emitSync('clear-selection', {});
        return;
      }
      if (event.key === 'ArrowRight' || event.key === 'ArrowDown' || event.key === 'ArrowLeft' || event.key === 'ArrowUp') {
        const element = ownerOf(event.target);
        if (!element || !wrapper.contains(element)) return;
        if (focusRelated(element, event.key === 'ArrowRight' || event.key === 'ArrowDown' ? 1 : -1)) event.preventDefault();
        return;
      }
      if (event.key !== 'Enter' && event.key !== ' ') return;
      if (event.key === 'Enter' && siblingRowLink(event.target)) return;
      // Enter on a node's own link activates it natively; the click that follows selects the node.
      if (event.key === 'Enter' && event.target instanceof Element && event.target.matches(elementLinks)) return;
      const element = ownerOf(event.target);
      if (element && nodeLink(element) && nodeHidden(element)) return;
      if (!element || !wrapper.contains(element)) return;
      event.preventDefault();
      // Enter follows the link as a click does; Space only selects.
      select(element);
      const host = event.key === 'Enter' ? hostLink(element) : null;
      // The forwarded click follows the link; the node is already selected, so the click handler lets it through.
      if (host) { forwarding = true; host.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, composed: true, view: window })); forwarding = false; }
    });
    listen(wrapper, 'cfx-topology-set-selection', event => {
      setSelection(event.detail);
    });
    listen(wrapper, 'cfx-topology-clear-selection', event => {
      clear();
      if (event.detail?.emit === true) wrapper.dispatchEvent(new CustomEvent('cfx-topology-clear', { bubbles: true, composed: true }));
      if (event.detail?.sync === true) emitSync('clear-selection', {});
    });
    listen(wrapper, 'cfx-topology-highlight', event => highlight(event.detail));
    listen(wrapper, 'cfx-topology-clear-highlight', () => highlight({}));
    listen(wrapper, 'cfx-topology-apply-sync', event => {
      const detail = event.detail || {};
      if (!syncEnabled || !syncGroup || detail.group !== syncGroup) return;
      applyingSync = true;
      try {
        if (detail.action === 'selection' && detail.selection) {
          setSelection({ ...detail.selection, emit: true });
        } else if (detail.action === 'clear-selection') {
          clear();
          wrapper.dispatchEvent(new CustomEvent('cfx-topology-clear', { bubbles: true, composed: true }));
        } else if (detail.action === 'viewport' && detail.state) {
          applyViewport(detail.state);
          wrapper.dispatchEvent(new CustomEvent('cfx-topology-viewport', { bubbles: true, composed: true, detail: { chartId: attr(wrapper, 'data-chart-id'), state: viewportState(), sourceChartId: detail.chartId } }));
        } else if (detail.action === 'scenario') {
          setScenario(detail.scenarioId || '');
        } else if (detail.action === 'scenario-filters') {
          setScenarioFilters(detail.scenarioIds || []);
        } else if (detail.action === 'scenario-step') {
          if (detail.scenarioId && attr(wrapper, 'data-cfx-active-scenario') !== detail.scenarioId) setScenario(detail.scenarioId);
          setScenarioStep(detail.index, false);
        }
      } finally {
        applyingSync = false;
      }
    });
    }
    return wrappers;
  };
  // Prefix-specific assets share one dispatcher. Re-registering an asset replaces its
  // prefix entry without adding recursive wrappers or invalidating retained mount references.
  const mountsKey = Symbol.for('ChartForgeXTopology.mounts');
  const previous = window.ChartForgeXTopology?.mount;
  const prefixMounts = previous?.[mountsKey] instanceof Map ? previous[mountsKey] : new Map();
  mountForPrefix.dispose = root => {
    const wrappers = root?.matches?.(selector) ? [root] : Array.from((root || document).querySelectorAll(selector));
    return wrappers.filter(wrapper => {
      const lifetime = window[Symbol.for('ChartForgeX.adapterLifetimes')].get(wrapper, 'topology:' + selector);
      if (!lifetime) return false;
      lifetime.dispose(); return true;
    });
  };
  prefixMounts.set(selector, mountForPrefix);
  const mount = previous?.[mountsKey] === prefixMounts ? previous : root => {
    const wrappers = new Set();
    for (const bind of prefixMounts.values()) for (const wrapper of bind(root)) wrappers.add(wrapper);
    return Array.from(wrappers);
  };
  if (!mount[mountsKey]) Object.defineProperty(mount, mountsKey, { value: prefixMounts });
  const dispose = root => {
    const wrappers = new Set();
    for (const bind of prefixMounts.values()) for (const wrapper of bind.dispose?.(root) || []) wrappers.add(wrapper);
    return Array.from(wrappers);
  };
  window.ChartForgeXTopology = Object.freeze({ mount, dispose });
  mount(document);
})();
