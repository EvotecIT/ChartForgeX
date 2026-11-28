// ChartForgeX drill-down feature: configured bar and line categories open child charts, with breadcrumbs back.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry.drilldown) return;
  const format = (template, values) => String(template).replace(/\{(\w+)\}/g, (match, name) => values[name] ?? match);
  const text = (config, key, fallback, values) => format(config?.text?.[key] || fallback, values || {});
  // One trail per top-level chart. Level 0 is the parent; each later level is one opened child section.
  const trails = new WeakMap();
  const pathOf = trail => trail.levels.map(level => ({ id: level.target?.id ?? null, label: level.label }));
  const announce = (trail, message) => {
    const status = trail.status;
    status.textContent = '';
    requestAnimationFrame(() => { if (!trail.disposed) status.textContent = message; });
  };
  const emit = (trail, k, name, detail) => k.emitHostEvent(trail.top, name, { level: trail.levels.length - 1, path: pathOf(trail), ...detail });
  const current = trail => trail.levels[trail.levels.length - 1];
  const copySlot = (root, node) => {
    if (root.slot) node.slot = root.slot;
    else node.removeAttribute('slot');
  };
  const focusBreadcrumb = trail => trail.nav?.querySelector('[aria-current]')?.focus({ preventScroll: true });
  const captureFocus = root => {
    const active = root.getRootNode().activeElement;
    return trails.get(root)?.nav?.contains(active) ? Number(active.dataset.cfxDrillLevel) : null;
  };
  // Breadcrumbs live in the visible section so they take its tokens; the parent level shows none.
  const renderBreadcrumbs = (trail, k) => {
    trail.nav?.remove(); trail.nav = null;
    if (trail.levels.length < 2) return;
    const root = current(trail).root, frame = root.querySelector('.cfx-frame'), stage = root.querySelector('.cfx-stage');
    if (!frame || !stage) return;
    const nav = document.createElement('nav'), list = document.createElement('ol');
    nav.className = 'cfx-hierarchy-breadcrumb cfx-drill-breadcrumb'; nav.dataset.cfxDrillBreadcrumbs = 'true';
    nav.setAttribute('aria-label', text(trail.config, 'DrilldownNavigation', 'Drill-down path'));
    trail.levels.forEach((level, index) => {
      const item = document.createElement('li'), button = document.createElement('button');
      // WebKit can skip native buttons unless their place in the tab order is explicit.
      button.type = 'button'; button.tabIndex = 0; button.className = 'cfx-tool';
      button.textContent = level.label; button.dataset.cfxDrillLevel = String(index);
      if (index === trail.levels.length - 1) button.setAttribute('aria-current', 'page');
      else button.addEventListener('click', () => back(trail, k, index));
      item.appendChild(button); list.appendChild(item);
    });
    nav.appendChild(list); stage.before(nav); trail.nav = nav;
  };
  const release = (trail, k, level) => { trails.delete(level.root); k.releaseChart(level.root); level.root.remove(); };
  const createTrail = (root, k) => {
    const config = k.drillConfig(root), status = root.ownerDocument.createElement('div');
    status.className = 'cfx-drill-status'; status.dataset.cfxDrillStatus = 'true';
    status.setAttribute('role', 'status'); status.setAttribute('aria-live', 'polite');
    copySlot(root, status); root.before(status);
    const trail = { top: root, config, status, nav: null, pending: null, disposed: false,
      levels: [{ root, label: config.label, target: null, view: null, focus: null }] };
    trails.set(root, trail);
    k.ownDrillTrail(root, () => {
      trail.disposed = true; trail.pending = null;
      while (trail.levels.length > 1) release(trail, k, trail.levels.pop());
      delete root.dataset.cfxDrillHidden; status.remove(); trails.delete(root);
    });
    return trail;
  };
  const show = (trail, k, section, target) => {
    const parent = current(trail).root;
    section.dataset.cfxDrillLevel = String(trail.levels.length);
    copySlot(parent, section);
    parent.dataset.cfxDrillHidden = 'true'; parent.after(section);
    try { k.mountChart(section); } catch (error) {
      section.remove(); delete parent.dataset.cfxDrillHidden;
      throw error;
    }
    trail.levels.push({ root: section, label: target.label, target, view: null, focus: null });
    trails.set(section, trail);
    renderBreadcrumbs(trail, k);
    focusBreadcrumb(trail);
    announce(trail, text(trail.config, 'DrilldownOpened', 'Showing {label}, level {level} of {count}',
      { label: target.label, level: trail.levels.length, count: trail.levels.length }));
    emit(trail, k, 'cfxdrill', { action: 'open', targetId: target.id, category: target.category });
  };
  const back = (trail, k, index) => {
    if (trail.disposed || index < 0 || index >= trail.levels.length - 1) return false;
    trail.pending = null;
    while (trail.levels.length - 1 > index) release(trail, k, trail.levels.pop());
    const level = current(trail);
    delete level.root.dataset.cfxDrillHidden;
    k.restoreView(level.root, level.view);
    renderBreadcrumbs(trail, k);
    if (!k.focusTarget(level.root, level.focus)) {
      if (trail.nav) focusBreadcrumb(trail);
      else { level.root.tabIndex = -1; level.root.focus({ preventScroll: true }); }
    }
    announce(trail, text(trail.config, 'DrilldownReturned', 'Back to {label}', { label: level.label }));
    emit(trail, k, 'cfxdrill', { action: 'return', targetId: level.target?.id ?? null, category: level.target?.category ?? null });
    return true;
  };
  const open = (root, k, node, target) => {
    const trail = trails.get(root) || createTrail(root, k);
    if (trail.disposed || current(trail).root !== root) return false;
    trail.pending = null;
    const level = current(trail);
    level.view = k.captureView(root); level.focus = k.targetIdentity(node);
    k.clearHover(root, true, true); k.hideTip(root, root.querySelector('.cfx-tooltip'), true);
    const config = k.drillConfig(root);
    const detail = { targetId: target.id, category: target.category, label: target.label };
    const fail = reason => {
      announce(trail, text(config, 'DrilldownFailed', '{label} could not be loaded.', { label: target.label }));
      emit(trail, k, 'cfxdrillerror', { ...detail, reason: reason == null ? '' : String(reason) });
    };
    if (target.embedded) {
      const section = k.drillTemplate(root, target.id)?.content.firstElementChild?.cloneNode(true);
      if (section) try { show(trail, k, section, target); } catch (error) { fail(error.message); }
      else fail('Missing embedded child section.');
      return true;
    }
    // The host supplies an on-demand child. A later drill or return supersedes an unanswered request.
    const token = {}; trail.pending = token;
    announce(trail, text(config, 'DrilldownLoading', 'Loading {label}…', { label: target.label }));
    const settled = () => trail.pending === token && !trail.disposed && root.isConnected && current(trail).root === root;
    const reject = reason => {
      if (!settled()) return false;
      trail.pending = null;
      fail(reason);
      return true;
    };
    const respond = value => {
      if (!settled()) return false;
      trail.pending = null;
      try { show(trail, k, k.readSection(value), target); } catch (error) { fail(error.message); throw error; }
      return true;
    };
    emit(trail, k, 'cfxdrillrequest', { ...detail, respond, reject });
    return true;
  };
  // Drillable categories describe where they lead; the description goes when the drawing does.
  const bind = (root, k) => {
    const config = k.drillConfig(root);
    if (!config) return;
    const described = [];
    root.querySelectorAll('.cfx-stage [data-cfx-role="point"][data-cfx-x]').forEach(node => {
      const target = k.drillTargetFor(root, node);
      if (!target || node.hasAttribute('aria-description')) return;
      node.setAttribute('aria-description', text(config, 'DrilldownAvailable', 'Opens {label}', { label: target.label }));
      node.dataset.cfxDrillable = 'true'; described.push(node);
    });
    k.ownChartWork(root, () => described.forEach(node => { node.removeAttribute('aria-description'); delete node.dataset.cfxDrillable; }));
  };
  const refresh = (root, k, adaptive, focusedLevel) => {
    const trail = trails.get(root);
    if (!trail || current(trail).root !== root) return;
    if (!adaptive) trail.pending = null;
    renderBreadcrumbs(trail, k);
    if (focusedLevel != null) trail.nav?.querySelectorAll('button')[focusedLevel]?.focus({ preventScroll: true });
  };
  registry.drilldown = Object.freeze({ open, bind, captureFocus, refresh });
  document.dispatchEvent(new Event('cfxdrilldownready'));
})();
