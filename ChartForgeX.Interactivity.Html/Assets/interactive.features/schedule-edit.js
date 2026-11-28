// ChartForgeX schedule editing feature: opt-in add, move, resize, regroup and delete for Gantt lane items.
// Each proposal goes to the host first (cancelable cfxscheduleedit and an optional validator); only accepted edits change state.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry['schedule-edit']) return;
  const editors = new WeakMap(), svgNs = 'http://www.w3.org/2000/svg';
  const itemSelector = '[data-cfx-role="gantt-lane-item"],[data-cfx-schedule-item]';
  const minute = 1 / 1440;
  const copyItem = item => ({ id: item.id, laneId: item.laneId, start: item.start, end: item.end, category: item.category,
    ...(item.sourceLane ? { sourceLane: item.sourceLane, source: item.source } : {}), ...(item.label ? { label: item.label } : {}) });
  const snapshot = editor => ({ lanes: editor.laneOrder.map(id => ({ id, items: editor.items.filter(item => item.laneId === id)
    .sort((left, right) => left.start - right.start || String(left.id).localeCompare(String(right.id))).map(item => {
      const copy = copyItem(item); delete copy.id; delete copy.laneId; return copy;
    }) })) });
  const bind = (root, k) => {
    const svg = root.querySelector('.cfx-stage svg');
    let options, projection;
    try { options = JSON.parse(root.dataset.cfxScheduleEdit || 'null'); projection = JSON.parse(root.dataset.cfxPreparedChart).dataProjection; } catch (_) { return; }
    if (!svg || !options || !projection?.plotBounds || !projection.x) return;
    const plot = projection.plotBounds, axis = projection.x, span = axis.maximum - axis.minimum;
    if (!(span > 0) || axis.reversed) return;
    const rows = Array.from(svg.querySelectorAll('[data-cfx-role="schedule-row"][data-cfx-lane-id]'));
    const items = Array.from(svg.querySelectorAll('[data-cfx-role="gantt-lane-item"]')).map(node => ({
      id: node.dataset.cfxLaneId + ':' + node.dataset.cfxPoint, laneId: node.dataset.cfxLaneId, sourceLane: node.dataset.cfxLaneId, source: Number(node.dataset.cfxPoint),
      start: Number(node.dataset.cfxStart), end: node.dataset.cfxOpen === 'true' ? null : Number(node.dataset.cfxEnd), category: node.dataset.cfxStatus, node }));
    if (!items.length) return;
    const laneOrder = rows.map(row => row.dataset.cfxLaneId).filter((id, index, all) => all.indexOf(id) === index);
    const editor = { options, items, laneOrder, validator: null, drag: null, added: 0 };
    editors.set(root, editor);
    const status = document.createElement('div');
    status.className = 'cfx-schedule-status'; status.setAttribute('role', 'status');
    root.appendChild(status);
    const step = options.snapMinutes * minute;
    const snap = value => Math.round(value / step) * step;
    const toSvg = (x, y) => new DOMPoint(x, y).matrixTransform(svg.getScreenCTM().inverse());
    const valueAt = x => axis.minimum + (x - plot.x) / plot.width * span;
    const xAt = value => plot.x + (value - axis.minimum) / span * plot.width;
    const endOf = item => item.end ?? axis.maximum;
    const laneCenter = id => {
      const row = rows.find(node => node.dataset.cfxLaneId === id && !node.classList.contains('cfx-lane-collapsed'));
      if (!row) return null;
      const box = row.getBoundingClientRect();
      return toSvg(box.left, box.top + box.height / 2).y;
    };
    const laneAt = y => {
      let best = null, distance = Infinity;
      for (const id of laneOrder) { const center = laneCenter(id); if (center !== null && Math.abs(center - y) < distance) { best = id; distance = Math.abs(center - y); } }
      return best;
    };
    const fillFor = category => svg.querySelector('[data-cfx-status="' + CSS.escape(category) + '"] [data-cfx-role="gantt-lane-item-shape"]')?.getAttribute('fill') || 'currentColor';
    const shapeOf = node => node.querySelector('[data-cfx-role="gantt-lane-item-shape"],[data-cfx-schedule-shape]');
    // Edits paint inside an inner group so the outer mark keeps lane-group transforms.
    const surface = node => {
      let inner = node.querySelector(':scope > [data-cfx-edit-offset]');
      if (!inner) {
        inner = document.createElementNS(svgNs, 'g'); inner.setAttribute('data-cfx-edit-offset', '');
        inner.append(...Array.from(node.childNodes)); node.appendChild(inner);
        const shape = shapeOf(node); node._cfxBase = { x: Number(shape.getAttribute('x')), width: Number(shape.getAttribute('width')), center: Number(shape.getAttribute('y')) + Number(shape.getAttribute('height')) / 2, lane: node.dataset.cfxLaneId };
      }
      return inner;
    };
    const paint = (item, draft) => {
      const node = item.node, inner = surface(node), base = node._cfxBase, shape = shapeOf(node);
      const left = xAt(draft.start), width = Math.max(2, xAt(draft.end ?? axis.maximum) - left);
      const center = laneCenter(draft.laneId), origin = laneCenter(base.lane);
      const dy = center === null || origin === null ? 0 : center - origin;
      inner.setAttribute('transform', 'translate(' + (left - base.x) + ' ' + dy + ')');
      shape.setAttribute('width', String(width));
      node.setAttribute('data-cfx-edited', 'true');
    };
    const label = item => (rows.find(row => row.dataset.cfxLaneId === item.laneId)?.textContent.trim() || item.laneId) + ' · '
      + new Date(Math.round((item.start - 25569) * 864e5)).toISOString().slice(0, 16).replace('T', ' ') + ' – '
      + (item.end === null ? '…' : new Date(Math.round((item.end - 25569) * 864e5)).toISOString().slice(0, 16).replace('T', ' '));
    const create = item => {
      const node = document.createElementNS(svgNs, 'g'), shape = document.createElementNS(svgNs, 'rect'), sample = shapeOf(items[0].node);
      const height = Number(sample.getAttribute('height')) || 12, center = laneCenter(item.laneId) ?? plot.y;
      shape.setAttribute('x', String(xAt(item.start))); shape.setAttribute('y', String(center - height / 2));
      shape.setAttribute('width', String(Math.max(2, xAt(endOf(item)) - xAt(item.start)))); shape.setAttribute('height', String(height));
      shape.setAttribute('rx', sample.getAttribute('rx') || '0'); shape.setAttribute('fill', fillFor(item.category)); shape.setAttribute('data-cfx-schedule-shape', '');
      node.setAttribute('data-cfx-schedule-item', item.id); node.setAttribute('data-cfx-lane-id', item.laneId);
      node.setAttribute('tabindex', '-1'); node.setAttribute('role', 'img');
      node.appendChild(shape); items[0].node.parentNode.appendChild(node);
      return node;
    };
    const announce = text => { status.textContent = ''; status.textContent = text; };
    // One gate for every gesture: the host may cancel the event or reject through its validator.
    const propose = (operation, item, draft) => {
      if (!options[operation === 'regroup' ? 'regroup' : operation]) return false;
      if (draft && (draft.end !== null && draft.end <= draft.start || !laneOrder.includes(draft.laneId))) return false;
      const next = { ...editor, items: editor.items.map(other => other === item ? (draft ? { ...other, ...draft } : null) : other).filter(Boolean) };
      if (operation === 'add') next.items.push(draft);
      const detail = { operation, item: draft ? copyItem({ ...item, ...draft }) : copyItem(item), previous: operation === 'add' ? null : copyItem(item), state: snapshot(next) };
      const event = new CustomEvent('cfxscheduleedit', { bubbles: true, composed: true, cancelable: true, detail: { chartId: root.dataset.cfxChartId || '', ...detail } });
      root.dispatchEvent(event);
      let verdict = event.defaultPrevented ? false : true;
      if (verdict && editor.validator) { try { verdict = editor.validator(structuredClone(detail)); } catch (_) { verdict = false; } }
      if (verdict !== true && verdict !== undefined) {
        if (item?.node && operation !== 'add') paint(item, item);
        k.emitHostEvent(root, 'cfxscheduleeditrejected', { operation, item: detail.item, reason: typeof verdict === 'string' ? verdict : '' });
        announce(k.uiText(root, 'scheduleEditRejected', 'Edit rejected') + (typeof verdict === 'string' ? ': ' + verdict : ''));
        return false;
      }
      if (operation === 'add') { draft.node = create(draft); editor.items.push(draft); }
      else if (operation === 'delete') { item.node.classList.add('cfx-schedule-deleted'); editor.items = editor.items.filter(other => other !== item); }
      else { Object.assign(item, draft); paint(item, item); }
      k.emitHostEvent(root, 'cfxschedulechange', { operation, item: detail.item, state: detail.state });
      announce(label(draft || item));
      return true;
    };
    editor.propose = propose;
    const itemOf = node => { const mark = node instanceof Element ? node.closest(itemSelector) : null; return mark ? editor.items.find(item => item.node === mark) : null; };
    const pointer = event => toSvg(event.clientX, event.clientY);
    k.listenChart(root, svg, 'pointerdown', event => {
      const item = event.button === 0 ? itemOf(event.target) : null;
      if (!item) return;
      const shape = shapeOf(item.node).getBoundingClientRect(), edge = Math.min(6, shape.width / 4);
      const mode = event.clientX - shape.left <= edge ? 'start' : shape.right - event.clientX <= edge ? 'end' : 'move';
      editor.drag = { item, mode, origin: pointer(event), moved: false, draft: null, pointerId: event.pointerId };
      svg.setPointerCapture?.(event.pointerId);
      event.preventDefault();
    });
    k.listenChart(root, svg, 'pointermove', event => {
      const drag = editor.drag;
      if (!drag || drag.pointerId !== event.pointerId) return;
      const at = pointer(event), delta = snap(valueAt(at.x) - valueAt(drag.origin.x)), item = drag.item;
      drag.moved ||= Math.hypot(at.x - drag.origin.x, at.y - drag.origin.y) > 3;
      if (!drag.moved) return;
      const lane = drag.mode === 'move' && options.regroup ? laneAt(at.y) || item.laneId : item.laneId;
      drag.draft = drag.mode === 'start' ? { start: Math.min(item.start + delta, endOf(item) - step), end: item.end, laneId: item.laneId }
        : drag.mode === 'end' ? { start: item.start, end: Math.max(endOf(item) + delta, item.start + step), laneId: item.laneId }
        : { start: item.start + (options.move ? delta : 0), end: item.end === null ? null : item.end + (options.move ? delta : 0), laneId: lane };
      paint(item, drag.draft);
    });
    const finish = (commit) => {
      const drag = editor.drag; editor.drag = null;
      if (!drag) return;
      if (drag.moved) root._cfxSuppressScheduleClick = true;
      if (!drag.draft) return;
      const item = drag.item, draft = drag.draft;
      const operation = drag.mode !== 'move' ? 'resize' : draft.laneId !== item.laneId ? 'regroup' : 'move';
      if (!commit || !propose(operation, item, draft)) paint(item, item);
    };
    k.listenChart(root, svg, 'pointerup', () => finish(true));
    k.listenChart(root, svg, 'pointercancel', () => finish(false));
    k.listenChart(root, svg, 'click', event => { if (root._cfxSuppressScheduleClick) { delete root._cfxSuppressScheduleClick; event.preventDefault(); event.stopPropagation(); } }, true);
    k.listenChart(root, svg, 'dblclick', event => {
      if (!options.add || itemOf(event.target)) return;
      const at = pointer(event);
      if (at.x < plot.x || at.x > plot.x + plot.width) return;
      const lane = laneAt(at.y), start = snap(valueAt(at.x));
      if (lane) { event.preventDefault(); propose('add', null, { id: 'new-' + (++editor.added), laneId: lane, start, end: start + options.newItemMinutes * minute, category: options.category || items[0].category }); }
    });
    k.listenChart(root, window, 'keydown', event => { if (event.key === 'Escape' && editor.drag) { finish(false); event.preventDefault(); event.stopPropagation(); } }, true);
    // Alt+arrows move, Alt+Shift+arrows resize the end, Alt+Up/Down regroup, Delete removes, Insert adds; Escape cancels a drag.
    k.listenChart(root, svg, 'keydown', event => {
      const item = itemOf(event.target);
      if (!item) return;
      const index = laneOrder.indexOf(item.laneId);
      let handled = true;
      if (event.altKey && (event.key === 'ArrowLeft' || event.key === 'ArrowRight')) {
        const delta = event.key === 'ArrowLeft' ? -step : step;
        if (event.shiftKey) propose('resize', item, { start: item.start, end: Math.max(endOf(item) + delta, item.start + step), laneId: item.laneId });
        else propose('move', item, { start: item.start + delta, end: item.end === null ? null : item.end + delta, laneId: item.laneId });
      } else if (event.altKey && (event.key === 'ArrowUp' || event.key === 'ArrowDown')) {
        const lane = laneOrder[index + (event.key === 'ArrowUp' ? -1 : 1)];
        if (lane) propose('regroup', item, { start: item.start, end: item.end, laneId: lane });
      } else if (event.key === 'Delete' || event.key === 'Backspace') {
        const next = editor.items.find(other => other !== item && other.laneId === item.laneId)?.node;
        if (propose('delete', item, null)) next?.focus();
      } else if (event.key === 'Insert') {
        const start = snap(endOf(item)), draft = { id: 'new-' + (++editor.added), laneId: item.laneId, start, end: start + options.newItemMinutes * minute, category: options.category || item.category };
        if (propose('add', null, draft)) draft.node.focus();
      } else handled = false;
      if (handled) { event.preventDefault(); event.stopPropagation(); }
    }, true);
    k.ownChartWork(root, () => { status.remove(); if (editors.get(root) === editor) editors.delete(root); });
  };
  const state = root => { const editor = editors.get(root); return editor ? snapshot(editor) : null; };
  const setValidator = (root, validator) => { const editor = editors.get(root); if (!editor) return false; editor.validator = validator; return true; };
  registry['schedule-edit'] = Object.freeze({ bind, state, setValidator });
})();
