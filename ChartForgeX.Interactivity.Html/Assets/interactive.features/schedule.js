// ChartForgeX schedule feature: collapse and expand nested state timeline and Gantt lane groups.
// Group identity is the registered ChartLaneGroup ID, so the collapsed set survives chart updates.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry.schedule) return;
  const collapsedByRoot = new WeakMap(), groupsByRoot = new WeakMap();
  const headerSelector = '[data-cfx-lane-group-id][data-cfx-lane-group-level]';
  const svgNs = 'http://www.w3.org/2000/svg';
  // One entry per header and lane row, top to bottom, with the logical height it takes from the plot.
  const readRows = svg => {
    const rows = [];
    svg.querySelectorAll(headerSelector).forEach(node => rows.push({ node, group: node.dataset.cfxLaneGroupId, header: true }));
    svg.querySelectorAll('[data-cfx-role="schedule-row"][data-cfx-row-top]').forEach(node =>
      rows.push({ node, group: node.dataset.cfxLaneGroupId || node.dataset.cfxLaneGroup || null, lane: node.dataset.cfxLaneId }));
    rows.forEach(row => { row.top = Number(row.node.dataset.cfxRowTop); });
    rows.sort((left, right) => left.top - right.top);
    rows.forEach((row, index) => { row.height = index + 1 < rows.length ? rows[index + 1].top - row.top : 0; });
    return rows;
  };
  const model = (root, svg) => {
    const headers = Array.from(svg.querySelectorAll(headerSelector));
    const groups = new Map();
    headers.forEach(node => {
      const id = node.dataset.cfxLaneGroupId;
      if (!groups.has(id)) groups.set(id, { id, parent: node.dataset.cfxLaneGroupParent || null, level: Number(node.dataset.cfxLaneGroupLevel) || 1,
        label: node.querySelector('[aria-label]')?.getAttribute('aria-label') || node.textContent.trim() || id,
        initial: node.dataset.cfxLaneGroupCollapsed === 'true', headers: [], lanes: new Set() });
      groups.get(id).headers.push(node);
    });
    const rows = readRows(svg);
    const ancestors = id => { const chain = []; for (let group = groups.get(id); group && !chain.includes(group.id); group = groups.get(group.parent)) chain.push(group.id); return chain; };
    rows.forEach(row => { row.chain = row.group ? ancestors(row.group) : []; if (row.header) row.chain = row.chain.slice(1); });
    rows.filter(row => row.lane).forEach(row => row.chain.forEach(id => groups.get(id)?.lanes.add(row.lane)));
    return { svg, groups, rows, marks: readMarks(svg), reversed: svg.querySelector('[data-cfx-rows-reversed="true"]') !== null, focus: null };
  };
  const readMarks = svg => {
    const marks = new Map();
    svg.querySelectorAll('[data-cfx-lane-id]').forEach(node => {
      if (node.dataset.cfxRole === 'schedule-row' || node.parentElement?.closest('[data-cfx-lane-id]')) return;
      const lane = node.dataset.cfxLaneId;
      if (!marks.has(lane)) marks.set(lane, []);
      marks.get(lane).push(node);
    });
    return marks;
  };
  const collapsedSet = root => { if (!collapsedByRoot.has(root)) collapsedByRoot.set(root, new Map()); return collapsedByRoot.get(root); };
  const isCollapsed = (root, state, id) => { const set = collapsedSet(root); return set.has(id) ? set.get(id) : state.groups.get(id)?.initial === true; };
  const shiftNode = (node, shift) => {
    if (!node.hasAttribute('data-cfx-lane-shift')) node.setAttribute('data-cfx-lane-transform', node.getAttribute('transform') || '');
    const original = node.getAttribute('data-cfx-lane-transform');
    if (!shift) { if (original) node.setAttribute('transform', original); else node.removeAttribute('transform'); node.removeAttribute('data-cfx-lane-shift'); node.removeAttribute('data-cfx-lane-transform'); return; }
    node.setAttribute('data-cfx-lane-shift', String(shift));
    node.setAttribute('transform', 'translate(0 ' + shift + ')' + (original ? ' ' + original : ''));
  };
  const hideNode = (node, hidden) => { node.classList.toggle('cfx-lane-collapsed', hidden); if (!node.classList.length) node.removeAttribute('class'); };
  // Rows inside a collapsed group give their space to the rows below; print and export still read the expanded drawing.
  const layout = (root, state, expanded = false) => {
    let removed = 0;
    for (const row of state.rows) {
      const hidden = !expanded && row.chain.some(id => isCollapsed(root, state, id));
      const shift = hidden ? 0 : (state.reversed ? removed : -removed);
      const nodes = row.lane ? [row.node, ...(state.marks.get(row.lane) || [])] : [row.node];
      nodes.forEach(node => { hideNode(node, hidden); shiftNode(node, hidden ? 0 : shift); });
      if (hidden) removed += row.height;
    }
    for (const group of state.groups.values()) {
      const collapsed = !expanded && isCollapsed(root, state, group.id);
      group.headers.forEach(node => {
        node.setAttribute('aria-expanded', String(!collapsed));
        node.querySelector('.cfx-lane-toggle')?.setAttribute('data-cfx-collapsed', String(collapsed));
      });
    }
  };
  const visibleHeaders = state => Array.from(state.groups.values()).flatMap(group => group.headers)
    .filter(node => !node.classList.contains('cfx-lane-collapsed'))
    .sort((left, right) => Number(left.dataset.cfxRowTop) - Number(right.dataset.cfxRowTop));
  const setStop = (state, node) => {
    state.groups.forEach(group => group.headers.forEach(header => header.setAttribute('tabindex', header === node ? '0' : '-1')));
    state.focus = node;
  };
  const toggleIcon = (node, size) => {
    let box; try { box = node.getBBox(); } catch (_) { return; }
    if (!box || !box.width) return;
    const icon = document.createElementNS(svgNs, 'path'), x = box.x + box.width + 6, y = box.y + box.height / 2, s = Math.min(size, box.height / 2);
    icon.setAttribute('d', 'M ' + (x - s / 2) + ' ' + (y - s / 4) + ' L ' + x + ' ' + (y + s / 4) + ' L ' + (x + s / 2) + ' ' + (y - s / 4));
    icon.setAttribute('class', 'cfx-lane-toggle'); icon.setAttribute('aria-hidden', 'true');
    node.appendChild(icon);
  };
  const bind = (root, k) => {
    const svg = root.querySelector('.cfx-stage svg');
    if (!svg || !svg.querySelector(headerSelector + '[data-cfx-row-top]')) return;
    const state = model(root, svg);
    groupsByRoot.set(root, state);
    const set = collapsedSet(root);
    for (const id of Array.from(set.keys())) if (!state.groups.has(id)) set.delete(id);
    const tree = document.createElementNS(svgNs, 'g');
    tree.setAttribute('role', 'tree'); tree.setAttribute('aria-label', k.uiText(root, 'laneGroups', 'Lane groups'));
    tree.setAttribute('data-cfx-lane-tree', '');
    const owned = [];
    let index = 0;
    for (const group of state.groups.values()) group.headers.forEach(node => {
      if (!node.id) { node.id = (root.dataset.cfxChartId || 'chart') + '-lane-group-' + (index++); node.setAttribute('data-cfx-lane-owned-id', ''); }
      owned.push(node.id);
      node.setAttribute('role', 'treeitem'); node.setAttribute('aria-level', String(group.level)); node.setAttribute('aria-label', group.label);
      node.setAttribute('data-cfx-lane-header', '');
      toggleIcon(node, 8);
    });
    tree.setAttribute('aria-owns', owned.join(' '));
    svg.insertBefore(tree, svg.firstChild);
    const headers = () => visibleHeaders(state);
    setStop(state, headers()[0] || null);
    layout(root, state);
    const toggle = (id, expanded, source) => {
      const group = state.groups.get(id);
      if (!group || expanded === !isCollapsed(root, state, id)) return false;
      set.set(id, !expanded);
      layout(root, state);
      if (state.focus && state.focus.classList.contains('cfx-lane-collapsed')) setStop(state, state.groups.get(id).headers[0]);
      k.refreshKeyboardNavigation(root);
      k.emitHostEvent(root, 'cfxlanegroup', { groupId: id, expanded, source, collapsed: Array.from(state.groups.keys()).filter(key => isCollapsed(root, state, key)) });
      return true;
    };
    state.toggle = toggle;
    for (const group of state.groups.values()) group.headers.forEach(node => {
      k.listenChart(root, node, 'click', event => { event.preventDefault(); setStop(state, node); toggle(group.id, isCollapsed(root, state, group.id), 'pointer'); });
      k.listenChart(root, node, 'focus', () => setStop(state, node));
      k.listenChart(root, node, 'keydown', event => {
        const list = headers(), at = list.indexOf(node), collapsed = isCollapsed(root, state, group.id);
        let next = null;
        if (event.key === 'Enter' || event.key === ' ') toggle(group.id, collapsed, 'keyboard');
        else if (event.key === 'ArrowRight') { if (collapsed) toggle(group.id, true, 'keyboard'); else next = list.slice(at + 1).find(other => other.dataset.cfxLaneGroupParent === group.id); }
        else if (event.key === 'ArrowLeft') { if (!collapsed) toggle(group.id, false, 'keyboard'); else next = group.parent ? state.groups.get(group.parent)?.headers[0] : null; }
        else if (event.key === 'ArrowDown') next = list[at + 1];
        else if (event.key === 'ArrowUp') next = list[at - 1];
        else if (event.key === 'Home') next = list[0];
        else if (event.key === 'End') next = list[list.length - 1];
        else return;
        event.preventDefault(); event.stopPropagation();
        if (next) { setStop(state, next); next.focus(); }
      });
    });
    // Printing shows every lane; the browser state returns afterwards.
    k.listenChart(root, window, 'beforeprint', () => layout(root, state, true));
    k.listenChart(root, window, 'afterprint', () => layout(root, state));
    k.ownChartWork(root, () => {
      layout(root, state, true);
      tree.remove();
      for (const group of state.groups.values()) group.headers.forEach(node => {
        node.querySelector('.cfx-lane-toggle')?.remove();
        ['role', 'aria-level', 'aria-label', 'aria-expanded', 'tabindex', 'data-cfx-lane-header'].forEach(name => node.removeAttribute(name));
        if (node.hasAttribute('data-cfx-lane-owned-id')) { node.removeAttribute('id'); node.removeAttribute('data-cfx-lane-owned-id'); }
      });
      if (groupsByRoot.get(root) === state) groupsByRoot.delete(root);
    });
  };
  const groups = root => {
    const state = groupsByRoot.get(root);
    return state ? Array.from(state.groups.values()).map(group => ({ id: group.id, label: group.label, parentId: group.parent,
      level: group.level, expanded: !isCollapsed(root, state, group.id), lanes: Array.from(group.lanes) })) : [];
  };
  const setExpanded = (root, id, expanded) => {
    const state = groupsByRoot.get(root);
    if (!state || !state.groups.has(id)) return false;
    state.toggle(id, expanded, 'host');
    return true;
  };
  // Export copies drop the browser collapse state and tree chrome.
  const expand = copy => {
    copy.querySelectorAll('[data-cfx-lane-transform]').forEach(node => shiftNode(node, 0));
    copy.querySelectorAll('.cfx-lane-collapsed').forEach(node => hideNode(node, false));
    copy.querySelectorAll('[data-cfx-lane-tree],.cfx-lane-toggle').forEach(node => node.remove());
  };
  const refresh = root => {
    const state = groupsByRoot.get(root);
    if (state) { state.marks = readMarks(state.svg); layout(root, state); }
  };
  registry.schedule = Object.freeze({ bind, groups, setExpanded, expand, refresh });
})();
