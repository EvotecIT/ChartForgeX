// ChartForgeX schedule feature: collapse and expand nested state timeline and Gantt lane groups and classic Gantt sections.
// Group identity is the registered ChartLaneGroup ID or the section name, so the collapsed set survives chart updates.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry.schedule) return;
  const collapsedByRoot = new WeakMap(), groupsByRoot = new WeakMap();
  const headerSelector = '[data-cfx-lane-group-id][data-cfx-lane-group-level]';
  const svgNs = 'http://www.w3.org/2000/svg';
  // One entry per header and lane row, top to bottom, with the logical height it takes from the plot.
  const readRows = svg => {
    const rows = Array.from(svg.querySelectorAll('[data-cfx-row-top]'), node => ({ node,
      group: node.dataset.cfxLaneGroupId, lane: node.dataset.cfxLaneId, top: Number(node.dataset.cfxRowTop),
      level: Number(node.dataset.cfxLaneGroupLevel) || 0 }));
    rows.sort((left, right) => left.top - right.top);
    rows.forEach((row, index) => { row.height = index + 1 < rows.length ? rows[index + 1].top - row.top : 0; });
    return rows;
  };
  const model = svg => {
    const rows = readRows(svg), groups = new Map(), headers = new Map(), parents = [];
    for (const row of rows) {
      if (row.lane) {
        row.parent = parents[(groups.get(row.group)?.level || 0) - 1];
        continue;
      }
      if (!row.level) { parents.length = 0; continue; }
      const { node, group: id, level } = row;
      if (!groups.has(id)) groups.set(id, { id, parent: node.dataset.cfxLaneGroupParent || null, level,
        label: node.dataset.cfxLaneGroupLabel || node.querySelector('[aria-label]')?.getAttribute('aria-label') || node.textContent.trim() || id,
        initial: node.dataset.cfxLaneGroupCollapsed === 'true', headers: [], lanes: new Set() });
      groups.get(id).headers.push(node);
      // One group ID may recur in source order. Tree navigation follows each occurrence.
      const parent = parents[level - 2] || null;
      headers.set(node, { parent, child: null });
      if (parent && !headers.get(parent).child) headers.get(parent).child = node;
      parents[level - 1] = node;
      parents.length = level;
    }
    const ancestors = id => { const chain = []; for (let group = groups.get(id); group && !chain.includes(group.id); group = groups.get(group.parent)) chain.push(group.id); return chain; };
    rows.forEach(row => { row.chain = ancestors(row.group); if (row.level) row.chain.shift(); });
    rows.filter(row => row.lane).forEach(row => row.chain.forEach(id => groups.get(id)?.lanes.add(row.lane)));
    return { svg, groups, headers, rows, marks: readMarks(svg), links: readLinks(svg),
      reversed: svg.querySelector('[data-cfx-rows-reversed="true"]') !== null, focus: null };
  };
  const readLinks = svg => Array.from(svg.querySelectorAll('[data-cfx-schedule-link]'), node => ({
    node, mirror: Number(node.dataset.cfxScheduleLink), line: node.querySelector('[data-cfx-role="gantt-dependency-line"]'),
    arrow: node.querySelector('[data-cfx-role="gantt-dependency-arrow"]')
  })).filter(link => link.line && link.arrow);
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
  const originalPath = 'data-cfx-schedule-original-path';
  const restoreLink = node => {
    if (!node.hasAttribute(originalPath)) return;
    node.setAttribute('d', node.getAttribute(originalPath));
    node.removeAttribute(originalPath);
  };
  const layoutLinks = (state, hiddenRows) => {
    const hiddenLanes = new Set(hiddenRows.map(row => row.lane));
    for (const { node, mirror, line, arrow } of state.links) {
      hideNode(node, hiddenLanes.has(node.dataset.cfxPredecessorId) || hiddenLanes.has(node.dataset.cfxSuccessorId));
      if (!hiddenRows.length) { restoreLink(line); restoreLink(arrow); continue; }
      const shift = y => {
        const logical = state.reversed ? mirror - y : y;
        const removed = hiddenRows.reduce((sum, row) => sum + Math.min(row.height, Math.max(0, logical - row.top)), 0);
        return state.reversed ? removed : -removed;
      };
      for (const node of [line, arrow]) if (!node.hasAttribute(originalPath)) node.setAttribute(originalPath, node.getAttribute('d'));
      // The native connector emits absolute move/line commands. Keep the arrowhead rigid at its tip.
      const vertex = /([ML]\s+-?[\d.]+\s+)(-?[\d.]+)/g;
      const tip = Array.from(arrow.getAttribute(originalPath).matchAll(vertex))[1];
      if (!tip) continue;
      const tipShift = shift(Number(tip[2]));
      line.setAttribute('d', line.getAttribute(originalPath).replace(vertex, (_, prefix, y) => prefix + (Number(y) + shift(Number(y)))));
      arrow.setAttribute('d', arrow.getAttribute(originalPath).replace(vertex, (_, prefix, y) => prefix + (Number(y) + tipShift)));
    }
  };
  // A classic section names itself beside its band, without a header row. Collapsed, the band keeps one row for the name.
  const bandHeight = 'data-cfx-section-height';
  const layoutBand = (band, height, shift) => {
    if (!band) return;
    if (!band.hasAttribute(bandHeight)) band.setAttribute(bandHeight, band.getAttribute('height'));
    shiftNode(band, shift);
    if (height) { band.setAttribute('height', height); return; }
    band.setAttribute('height', band.getAttribute(bandHeight));
    band.removeAttribute(bandHeight);
  };
  // A wrapped name keeps the lines that fit its one row, centered there; the header still carries the full name.
  const layoutLabel = (header, slot) => {
    const label = header.querySelector('[data-cfx-role="gantt-section-label"]'), pitch = Number(header.dataset.cfxSectionLine);
    // A name captured as one picture can't lose a line.
    if (!label || label.querySelector('image')) return;
    // A line is glyphs or text. Glyphs that name an owned font are followed by the same line as text.
    let count = 0, copy = false;
    const nodes = Array.from(label.children, node => {
      if (!copy) count++;
      copy = node.hasAttribute('data-cfx-owned-font-native');
      return [node, count];
    });
    const kept = slot ? Math.min(count, Math.max(1, Math.floor(slot / pitch))) : count;
    nodes.forEach(([node, line]) => hideNode(node, line > kept));
    shiftNode(label, (count - kept) * pitch / 2);
  };
  // Rows inside a collapsed group give their space to the rows below; print and export still read the expanded drawing.
  const layout = (root, state, expanded = false) => {
    let removed = 0, keepRow = false;
    const hiddenRows = [];
    for (const row of state.rows) {
      const hidden = !expanded && row.chain.some(id => isCollapsed(root, state, id));
      const shift = hidden ? 0 : (state.reversed ? removed : -removed);
      const nodes = row.lane ? [row.node, ...(state.marks.get(row.lane) || [])] : [row.node];
      nodes.forEach(node => { hideNode(node, hidden); shiftNode(node, hidden ? 0 : shift); });
      const slot = Number(row.node.dataset.cfxSectionSlot);
      if (slot) {
        const band = row.node.parentNode.querySelector('[data-cfx-role="gantt-section-band"]');
        const full = Number(band.getAttribute(bandHeight) || band.getAttribute('height'));
        keepRow = !expanded && isCollapsed(root, state, row.group);
        layoutLabel(row.node, keepRow && slot);
        layoutBand(band, keepRow && slot, shift + (keepRow && state.reversed ? full - slot : 0));
        if (keepRow) shiftNode(row.node, shift + (state.reversed ? full - slot : slot - full) / 2);
      }
      if (hidden) {
        const height = keepRow ? 0 : row.height;
        keepRow = false;
        removed += height;
        hiddenRows.push({ ...row, height });
      }
    }
    layoutLinks(state, hiddenRows);
    for (const group of state.groups.values()) {
      const collapsed = !expanded && isCollapsed(root, state, group.id);
      group.headers.forEach(node => {
        node.setAttribute('aria-expanded', String(!collapsed));
        node.querySelector('.cfx-lane-toggle')?.setAttribute('data-cfx-collapsed', String(collapsed));
      });
    }
  };
  const hidden = node => node.classList.contains('cfx-lane-collapsed');
  const visibleHeaders = state => Array.from(state.headers.keys()).filter(node => !hidden(node));
  const setStop = (state, node) => {
    state.groups.forEach(group => group.headers.forEach(header => header.setAttribute('tabindex', header === node ? '0' : '-1')));
    state.focus = node;
  };
  const toggleIcon = (node, size, gap) => {
    let box; try { box = node.getBBox(); } catch (_) { return; }
    if (!box || !box.width) return;
    const icon = document.createElementNS(svgNs, 'path'), x = box.x + box.width + gap, y = box.y + box.height / 2, s = Math.min(size, box.height / 2);
    icon.setAttribute('d', 'M ' + (x - s / 2) + ' ' + (y - s / 4) + ' L ' + x + ' ' + (y + s / 4) + ' L ' + (x + s / 2) + ' ' + (y - s / 4));
    icon.setAttribute('class', 'cfx-lane-toggle'); icon.setAttribute('aria-hidden', 'true');
    node.appendChild(icon);
  };
  const clearHeader = node => {
    node.querySelector('.cfx-lane-toggle')?.remove();
    ['role', 'aria-level', 'aria-label', 'aria-expanded', 'aria-owns', 'tabindex', 'data-cfx-lane-header'].forEach(name => node.removeAttribute(name));
    if (node.hasAttribute('data-cfx-lane-owned-id')) { node.removeAttribute('id'); node.removeAttribute('data-cfx-lane-owned-id'); }
  };
  const attachTree = (root, svg, state, label) => {
    const chrome = document.createElementNS(svgNs, 'g'), tree = document.createElementNS(svgNs, 'g');
    chrome.setAttribute('data-cfx-lane-tree', '');
    tree.setAttribute('role', 'tree'); tree.setAttribute('aria-label', label);
    chrome.appendChild(tree);
    const children = new Map([[null, []]]);
    let index = 0;
    for (const [node, { parent }] of state.headers) {
      const group = state.groups.get(node.dataset.cfxLaneGroupId);
      if (!node.id) { node.id = (root.dataset.cfxChartId || 'chart') + '-lane-group-' + (index++); node.setAttribute('data-cfx-lane-owned-id', ''); }
      if (!children.has(parent)) children.set(parent, []);
      children.get(parent).push(node.id);
      node.setAttribute('role', 'treeitem'); node.setAttribute('aria-level', String(group.level)); node.setAttribute('aria-label', group.label);
      node.setAttribute('data-cfx-lane-header', '');
      // The name column of a section leaves one theme space before the task titles.
      if (node.dataset.cfxSectionSlot) toggleIcon(node, 5, 5.5); else toggleIcon(node, 8, 6);
    }
    // Keep paint in its native SVG rows while each header owns its own accessible subtree.
    for (const [parent, ids] of children) {
      if (!parent) { tree.setAttribute('aria-owns', ids.join(' ')); continue; }
      const branch = document.createElementNS(svgNs, 'g');
      branch.id = parent.id + '-children';
      branch.setAttribute('role', 'group'); branch.setAttribute('aria-owns', ids.join(' '));
      parent.setAttribute('aria-owns', branch.id);
      chrome.appendChild(branch);
    }
    svg.insertBefore(chrome, svg.firstChild);
    return chrome;
  };
  const imageRole = 'data-cfx-lane-image-role';
  const restoreImageRole = svg => {
    if (!svg.hasAttribute(imageRole)) return;
    svg.setAttribute('role', 'img');
    svg.removeAttribute(imageRole);
  };
  const bind = (root, k) => {
    if (groupsByRoot.has(root)) return;
    const svg = root.querySelector('.cfx-stage svg');
    if (!svg || !svg.querySelector(headerSelector + '[data-cfx-row-top]')) return;
    const state = model(svg);
    groupsByRoot.set(root, state);
    const set = collapsedSet(root);
    for (const id of Array.from(set.keys())) if (!state.groups.has(id)) set.delete(id);
    if (svg.getAttribute('role') === 'img') {
      svg.setAttribute(imageRole, '');
      svg.setAttribute('role', 'graphics-document');
    }
    const tree = attachTree(root, svg, state, k.uiText(root, 'laneGroups', 'Lane groups'));
    const headers = () => visibleHeaders(state);
    layout(root, state);
    setStop(state, headers()[0] || null);
    const toggle = (id, expanded, source) => {
      const group = state.groups.get(id);
      if (!group || expanded === !isCollapsed(root, state, id)) return false;
      const active = svg.getRootNode().activeElement;
      const row = svg.contains(active) ? active.closest('[data-cfx-role="schedule-row"]') : null;
      const hadFocus = active === state.focus;
      set.set(id, !expanded);
      layout(root, state);
      const hiddenRow = row && hidden(row);
      if (hiddenRow || (state.focus && hidden(state.focus))) {
        let parent = hiddenRow ? state.rows.find(item => item.node === row)?.parent : state.headers.get(state.focus).parent;
        while (parent && hidden(parent)) parent = state.headers.get(parent).parent;
        setStop(state, parent || headers()[0]);
        if (hadFocus || hiddenRow) state.focus?.focus();
      }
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
        else if (event.key === 'ArrowRight') { if (collapsed) toggle(group.id, true, 'keyboard'); else next = state.headers.get(node).child; }
        else if (event.key === 'ArrowLeft') { if (!collapsed) toggle(group.id, false, 'keyboard'); else next = state.headers.get(node).parent; }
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
      restoreImageRole(svg);
      for (const node of state.headers.keys()) clearHeader(node);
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
  // Read the expanded paint without changing the saved collapse state or firing host events.
  const withVisibleRows = (svg, read) => {
    const collapsed = svg.querySelectorAll('.cfx-lane-collapsed');
    const headers = svg.querySelectorAll('[data-cfx-lane-header][aria-expanded="false"]');
    try {
      collapsed.forEach(node => hideNode(node, false));
      headers.forEach(node => node.setAttribute('aria-expanded', 'true'));
      return read();
    } finally {
      headers.forEach(node => node.setAttribute('aria-expanded', 'false'));
      collapsed.forEach(node => hideNode(node, true));
    }
  };
  // Export copies drop the browser collapse state and tree chrome.
  const expand = copy => {
    copy.querySelectorAll('[data-cfx-lane-transform]').forEach(node => shiftNode(node, 0));
    copy.querySelectorAll('[' + bandHeight + ']').forEach(node => layoutBand(node, 0, 0));
    copy.querySelectorAll('[' + originalPath + ']').forEach(restoreLink);
    copy.querySelectorAll('.cfx-lane-collapsed').forEach(node => hideNode(node, false));
    copy.querySelectorAll('[data-cfx-lane-header]').forEach(clearHeader);
    copy.querySelector('[data-cfx-lane-tree]')?.remove();
    restoreImageRole(copy);
  };
  const refresh = root => {
    const state = groupsByRoot.get(root);
    if (state) { state.marks = readMarks(state.svg); state.links = readLinks(state.svg); layout(root, state); }
  };
  const captureFocus = (root, node) => {
    const state = groupsByRoot.get(root);
    if (!state?.headers.has(node)) return null;
    const id = node.dataset.cfxLaneGroupId;
    return { id, occurrence: state.groups.get(id).headers.indexOf(node) };
  };
  const restoreFocus = (root, focus) => {
    if (!focus) return false;
    const header = groupsByRoot.get(root)?.groups.get(focus.id)?.headers[focus.occurrence];
    if (!header || hidden(header)) return false;
    header.focus({ preventScroll: true });
    return true;
  };
  registry.schedule = Object.freeze({ bind, groups, setExpanded, withVisibleRows, expand, captureFocus, restoreFocus, refresh });
  document.dispatchEvent(new Event('cfxscheduleready'));
})();
