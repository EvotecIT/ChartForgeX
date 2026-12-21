// ChartForgeX schedule editing feature: opt-in add, move, resize, regroup and delete for Gantt lane items.
// Each proposal goes to the host first (cancelable cfxscheduleedit and an optional validator); only accepted edits change state.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry['schedule-edit']) return;
  const editors = new WeakMap(), svgNs = 'http://www.w3.org/2000/svg';
  let nextHatchId = 0;
  const svgElement = (tag, attributes) => {
    const element = document.createElementNS(svgNs, tag);
    for (const [name, value] of Object.entries(attributes)) element.setAttribute(name, value);
    return element;
  };
  const itemSelector = '[data-cfx-role="gantt-lane-item"],[data-cfx-schedule-item]';
  const minute = 1 / 1440;
  const readoutFields = ['start', 'end', 'range-start', 'range-end', 'range-start-instant', 'range-end-instant',
    'range-inclusive-end-instant', 'range-label', 'formatted-start', 'formatted-end',
    'meta-start', 'meta-end', 'meta-duration', 'schedule-lane-label', 'open'].map(key => 'data-cfx-' + key).concat('aria-label');
  const copyItem = item => ({ id: item.id, laneId: item.laneId, start: item.start, end: item.end, category: item.category,
      ...(item.sourceLane ? { sourceLane: item.sourceLane, source: item.source } : {}), ...(item.label ? { label: item.label } : {}) });
  // Match the time axis's 100-microsecond resolution without truncating to JavaScript Date's milliseconds.
  const axisInstant = value => {
    const end = 2958466; // First OLE day beyond DateTime.MaxValue.
    if (!(value >= 0 && value < end)) return null;
    const tenths = Math.min(Math.round((value - 25569) * 864e6), (end - 25569) * 864e6 - 1);
    const milliseconds = Math.floor(tenths / 10);
    return new Date(milliseconds).toISOString().slice(0, -1) + (tenths - milliseconds * 10) + '000Z';
  };
  const samePosition = (left, right) => left.start === right.start && left.end === right.end && left.laneId === right.laneId;
  const snapshot = editor => {
    const lanes = editor.laneOrder.map(id => ({ id, items: [] }));
    const byId = new Map(lanes.map(lane => [lane.id, lane.items]));
    for (const item of editor.items) {
      const { id, laneId, ...value } = copyItem(item);
      byId.get(laneId).push(value);
    }
    for (const lane of lanes) lane.items.sort((left, right) => left.start - right.start);
    return { lanes };
  };
  const bind = (root, k) => {
    if (editors.has(root)) return;
    const svg = root.querySelector('.cfx-stage svg');
    let options, prepared, source;
    try {
      options = JSON.parse(root.dataset.cfxScheduleEdit || 'null');
      source = JSON.parse(root.dataset.cfxScheduleSource);
      prepared = JSON.parse(root.dataset.cfxPreparedChart);
    } catch (_) { return; }
    const projection = prepared?.dataProjection;
    if (!svg || !options || !projection?.plotBounds || !projection.x) return;
    const plot = projection.plotBounds, axis = projection.x, span = axis.maximum - axis.minimum;
    if (!(span > 0) || !Number.isFinite(span) || axis.reversed) return;
    const layer = svg.querySelector('[data-cfx-role="gantt-lanes"]');
    if (!layer) return;
    const rows = new Map(Array.from(svg.querySelectorAll('[data-cfx-role="schedule-row"][data-cfx-lane-id]'),
      row => [row.dataset.cfxLaneId, row]));
    const bounds = new Map(source.rows.map(row => [row.id, row]));
    const laneOrder = source.lanes.map(lane => lane.id);
    const laneLabels = new Map(source.lanes.map(lane => [lane.id, lane.label]));
    const seriesIndices = new Map(prepared.series.map((series, index) => [series.key, index]));
    const categories = new Map(source.categories.map(category => [category.key, category]));
    const marks = new Map(Array.from(layer.querySelectorAll('[data-cfx-role="gantt-lane-item"]'),
      node => [node.dataset.cfxLaneId + ':' + node.dataset.cfxPoint, node]));
    const items = source.lanes.flatMap(lane => lane.items.map((item, index) => {
      const id = lane.id + ':' + index;
      return { ...item, id, laneId: lane.id, sourceLane: lane.id, source: index, node: marks.get(id) };
    }));
    const editor = { items, laneOrder, drag: null, added: 0, proposing: false };
    editors.set(root, editor);
    const status = document.createElement('div');
    status.className = 'cfx-schedule-status'; status.setAttribute('role', 'status');
    root.appendChild(status);
    const step = options.snapMinutes * minute;
    const snap = value => Math.round(value / step) * step;
    const toSvg = (x, y) => new DOMPoint(x, y).matrixTransform(layer.getScreenCTM().inverse());
    const valueAt = x => axis.minimum + (x - plot.x) / plot.width * span;
    const xAt = value => plot.x + (value - axis.minimum) / span * plot.width;
    const endOf = item => item.end ?? (source.now !== null && source.now >= item.start ? source.now : Math.max(axis.maximum, item.start));
    // An item that ends at its start marks one instant: its diamond keeps its size and can move but not stretch.
    const isPoint = item => item.end === item.start;
    const bar = item => {
      if (isPoint(item)) {
        const center = xAt(item.start), shape = shapeOf(item.node || editor.items.find(other => other.id === item.id)?.node);
        const width = shapeBases.get(item.node)?.width ?? shape?.getBBox().width ?? 14;
        return { x: center - width / 2, width: center < plot.x || center > plot.x + plot.width ? 0 : Number(width) };
      }
      const limit = plot.x + plot.width, start = xAt(item.start), end = xAt(endOf(item));
      const x = Math.min(limit, Math.max(plot.x, start));
      const width = start >= limit || end < plot.x ? 0 : Math.min(limit - x, Math.max(2, end - x));
      return { x, width };
    };
    const shiftOf = node => Number(node?.dataset.cfxLaneShift || 0);
    const shapeOf = node => node?.querySelector('[data-cfx-role="gantt-lane-item-shape"],[data-cfx-schedule-shape]');
    const laneCenter = (id, original = false) => {
      const row = rows.get(id);
      const collapsed = row?.classList.contains('cfx-lane-collapsed');
      if (collapsed && !original) return null;
      const area = bounds.get(id);
      if (area) return (area.top + area.bottom) / 2 + (original ? 0 : shiftOf(row));
      if (collapsed) {
        const box = row.getBBox();
        return box.height > 0 ? box.y + box.height / 2 : null;
      }
      const node = row || shapeOf(editor.items.find(item => item.laneId === id && shapeOf(item.node))?.node);
      if (!node) return null;
      const box = node.getBoundingClientRect();
      return toSvg(box.left, box.top + box.height / 2).y - (original ? shiftOf(row) : 0);
    };
    const laneAt = y => {
      if (bounds.size) {
        for (const [id, area] of bounds) {
          const row = rows.get(id), shift = shiftOf(row);
          if (!row?.classList.contains('cfx-lane-collapsed') && y >= area.top + shift && y < area.bottom + shift)
            return laneLabels.has(id) ? id : null;
        }
        return null;
      }
      let best = null, distance = Infinity;
      for (const id of laneOrder) {
        const center = laneCenter(id);
        if (center !== null && Math.abs(center - y) < distance) { best = id; distance = Math.abs(center - y); }
      }
      return best;
    };
    const shapeBases = new WeakMap(), addedMarks = new Set(), deletedMarks = new Map(), originalReadouts = new Map();
    const deleteMark = node => {
      if (!node) return;
      deletedMarks.set(node, node.getAttribute('data-cfx-visible'));
      node.classList.add('cfx-schedule-deleted');
      node.setAttribute('data-cfx-visible', 'false');
    };
    const editLayer = (container, children) => {
      const layer = document.createElementNS(svgNs, 'g');
      layer.setAttribute('data-cfx-edit-offset', '');
      container.insertBefore(layer, children[0]);
      layer.append(...children);
      return layer;
    };
    // Move the ink inside the stationary plot clip. The separate caption layer has no plot clip.
    const surface = (node, shape, laneId) => {
      if (shapeBases.has(node)) return shapeBases.get(node);
      const clip = shape.closest('[clip-path]'), content = clip && node.contains(clip) ? clip : node;
      const layers = [editLayer(content, Array.from(content.childNodes))];
      if (content !== node) {
        const owner = content.parentNode;
        const captions = Array.from(owner.childNodes).filter(child => child !== content && child.localName !== 'title');
        if (captions.length) layers.push(editLayer(owner, captions));
      }
      const box = shape.localName === 'rect' ? Object.fromEntries(['x', 'y', 'width', 'height'].map(name => [name, Number(shape.getAttribute(name))])) : shape.getBBox();
      const height = box.height, y = box.y + height / 2;
      const base = { layers, clipped: content !== node, x: box.x, width: shape.getAttribute('width') ?? box.width,
        y, height, laneId, laneOffset: y - (laneCenter(laneId, true) ?? y), region: node._cfxNativeRegion,
        hatch: node.querySelector('[data-cfx-schedule-hatch]') };
      const caption = layers[1];
      if (caption) {
        const box = caption.getBBox();
        base.caption = { node: caption, box, inside: box.width > 0 && box.height > 0 && box.x >= base.x
          && box.x + box.width <= base.x + Number(base.width) && box.y >= y - height / 2 && box.y + box.height <= y + height / 2 };
      }
      shapeBases.set(node, base);
      return base;
    };
    const resizeShape = (shape, base, width) => {
      if (shape.localName !== 'rect') return;
      shape.setAttribute('width', width);
      base.hatch?.setAttribute('width', width);
    };
    const paint = (item, draft, preview = false) => {
      const node = item.node, shape = shapeOf(node);
      const base = surface(node, shape, item.laneId);
      const { x, width } = bar({ ...draft, node });
      const slot = draft.laneId === item.laneId ? item.slot : null;
      const center = slot?.center ?? ((laneCenter(draft.laneId, true) ?? base.y)
        + (draft.laneId === base.laneId ? base.laneOffset : 0));
      const height = Math.min(base.height, slot?.height ?? base.height);
      const dy = center - base.y + (preview ? shiftOf(rows.get(draft.laneId)) - shiftOf(node) : 0);
      const dx = x - base.x, authoredWidth = Number(base.width);
      const scaleX = isPoint(draft) ? Number(width > 0) : base.clipped && authoredWidth > 0 ? width / authoredWidth : 1;
      const scaleY = base.height > 0 ? height / base.height : 1;
      // Keep the plot clip stationary and scale the bar, outline and hatch together.
      base.layers[0].setAttribute('transform', 'translate(' + dx + ' ' + dy + ') translate(' + base.x + ' ' + base.y
        + ') scale(' + scaleX + ' ' + scaleY + ') translate(' + -base.x + ' ' + -base.y + ')');
      if (!base.clipped || !(authoredWidth > 0)) resizeShape(shape, base, width);
      let outsideCaption;
      if (base.caption) {
        const { node: caption, box, inside } = base.caption;
        const fits = inside ? box.width <= width && box.height <= height
          : Math.abs(width - authoredWidth) < .01 && Math.abs(height - base.height) < .01;
        if (fits) caption.removeAttribute('display');
        else caption.setAttribute('display', 'none');
        const captionX = inside ? x + (width - box.width) / 2 - box.x : dx;
        caption.setAttribute('transform', 'translate(' + captionX + ' ' + dy + ')');
        if (fits && !inside) outsideCaption = { node: caption, left: box.x + captionX, top: box.y + dy,
          right: box.x + captionX + box.width, bottom: box.y + dy + box.height };
      }
      if (!preview) node._cfxNativeRegion = Object.freeze({ x, y: center - height / 2, width, height });
      return outsideCaption;
    };
    const repackLane = laneId => {
      const row = bounds.get(laneId);
      if (!row) return;
      const ordered = editor.items.filter(item => item.laneId === laneId && shapeOf(item.node))
        .sort((a, b) => a.start - b.start || (a.end ?? Infinity) - (b.end ?? Infinity));
      const ends = [], packed = [];
      // Use the first available sub-row, as the static renderer does, within this lane's existing height.
      for (const item of ordered) {
        const { x, width } = bar(item);
        if (!width) continue;
        const available = ends.findIndex(end => end <= x), index = available < 0 ? ends.length : available;
        ends[index] = x + width;
        packed.push({ item, index });
      }
      const unit = (row.bottom - row.top) / Math.max(1, ends.length);
      const captions = [];
      for (const { item, index } of packed) {
        item.slot = { center: row.top + (index + .5) * unit, height: unit * .9 };
        const caption = paint(item, item);
        if (caption) captions.push({ item, caption });
      }
      // Outside captions need a clear space after all bars have their new positions.
      for (const { item, caption } of captions) {
        const covered = packed.some(({ item: other }) => {
          if (item === other) return false;
          const { x, y, width, height } = other.node._cfxNativeRegion;
          return caption.left < x + width && caption.right > x && caption.top < y + height && caption.bottom > y;
        });
        if (covered) caption.node.setAttribute('display', 'none');
      }
    };
    let timeFormat;
    try {
      timeFormat = new Intl.DateTimeFormat('en-GB', { timeZone: source.zone, year: 'numeric', month: '2-digit', day: '2-digit',
        hour: '2-digit', minute: '2-digit', second: '2-digit', fractionalSecondDigits: 3, timeZoneName: 'shortOffset', hourCycle: 'h23' });
    } catch (_) { /* The UTC fallback also covers browsers that cannot identify the configured time zone. */ }
    const formatTime = value => {
      const date = new Date(Math.round((value - 25569) * 864e5));
      if (value < 0 || !Number.isFinite(date.getTime())) return String(value);
      if (!timeFormat) return date.toISOString().slice(0, 16).replace('T', ' ') + ' UTC';
      const parts = Object.fromEntries(timeFormat.formatToParts(date).map(part => [part.type, part.value]));
      const seconds = parts.second !== '00' || parts.fractionalSecond !== '000' ? ':' + parts.second : '';
      const fraction = parts.fractionalSecond !== '000' ? '.' + parts.fractionalSecond : '';
      return parts.year + '-' + parts.month + '-' + parts.day + ' ' + parts.hour + ':' + parts.minute + seconds + fraction + ' '
        + (source.zone === 'UTC' || parts.timeZoneName === 'GMT' ? 'UTC' : parts.timeZoneName);
    };
    const duration = days => {
      const seconds = Math.max(0, days * 86400);
      if (seconds < 1) return seconds ? Math.round(seconds * 1000) + 'ms' : '0s';
      const minutes = Math.floor(Math.round(seconds) / 60), hours = Math.floor(minutes / 60);
      if (minutes === 0) return Math.round(seconds) + 's';
      if (hours === 0) return minutes + 'm';
      const part = (count, unit) => count ? ' ' + count + unit : '';
      return hours < 48 ? hours + 'h' + part(minutes % 60, 'm') : Math.floor(hours / 24) + 'd' + part(hours % 24, 'h');
    };
    const label = item => laneLabels.get(item.laneId) + ' · ' + formatTime(item.start) + (isPoint(item) ? '' : ' – ' + (item.end === null ? '…' : formatTime(item.end)));
    const refreshReadout = item => {
      const node = item.node, title = node.querySelector('title');
      if (addedMarks.has(node)) {
        node.dataset.cfxSeries = seriesIndices.get(item.laneId);
        node.dataset.cfxSeriesKey = item.laneId;
        node.dataset.cfxSeriesName = laneLabels.get(item.laneId);
        k.syncSeriesIsolation(root, node);
      }
      if (!addedMarks.has(node) && !originalReadouts.has(node))
        originalReadouts.set(node, { fields: readoutFields.map(name => [name, node.getAttribute(name)]), title, text: title?.textContent });
      const point = isPoint(item), stop = endOf(item), start = formatTime(item.start), end = formatTime(stop), elapsed = duration(stop - item.start);
      const range = point ? start : start + ' – ' + (item.end === null ? source.ongoing : end);
      const description = [laneLabels.get(item.laneId), node.dataset.cfxStateLabel || categories.get(item.category)?.label || item.category, item.label,
        point ? range : range + ' (' + elapsed + (item.end === null ? ' ' + source.soFar : '') + ')', node.dataset.cfxMetaDetail].filter(Boolean).join(' · ');
      Object.assign(node.dataset, { cfxScheduleLaneLabel: laneLabels.get(item.laneId), cfxStart: item.start, cfxEnd: stop, cfxRangeStart: item.start, cfxRangeEnd: stop, cfxRangeLabel: range,
        cfxFormattedStart: start, cfxFormattedEnd: end, cfxMetaStart: start, cfxMetaEnd: end, cfxMetaDuration: elapsed, cfxOpen: item.end === null });
      if (point) { delete node.dataset.cfxMetaEnd; delete node.dataset.cfxMetaDuration; }
      if (axis.scale === 'time') {
        for (const [key, value] of [['cfxRangeStartInstant', item.start], ['cfxRangeEndInstant', stop]]) {
          const instant = axis.minimum >= 0 && axisInstant(value);
          if (instant) node.dataset[key] = instant;
          else delete node.dataset[key];
        }
        delete node.dataset.cfxRangeInclusiveEndInstant;
      }
      node.setAttribute('aria-label', description);
      if (title) title.textContent = description;
    };
    const paintNewCategory = (node, shape, category) => {
      if (category?.outline) {
        shape.setAttribute('stroke', category.outline);
        shape.setAttribute('stroke-width', source.outlineWidth);
        shape.setAttribute('stroke-dasharray', source.outlineDash);
      }
      if (!category?.hatch) return;
      const spacing = source.hatchSpacing, tree = root.getRootNode();
      let id;
      do { id = 'cfx-schedule-hatch-' + (++nextHatchId); } while (tree.getElementById?.(id));
      const pattern = svgElement('pattern', { id, width: spacing, height: spacing, patternUnits: 'userSpaceOnUse' });
      // Extend the diagonals across tile corners so the stroke joins its neighbours.
      const forward = 'M -1 1 L 1 -1 M 0 ' + spacing + ' L ' + spacing + ' 0 M -1 ' + (2 * spacing + 1) + ' L ' + (2 * spacing + 1) + ' -1';
      const backward = ' M -1 -1 L ' + (spacing + 1) + ' ' + (spacing + 1);
      pattern.appendChild(svgElement('path', { d: forward + (category.crossHatch ? backward : ''),
        fill: 'none', stroke: category.hatch, 'stroke-width': source.hatchWidth }));
      const hatch = shape.cloneNode(false);
      hatch.removeAttribute('data-cfx-schedule-shape');
      hatch.setAttribute('data-cfx-schedule-hatch', '');
      hatch.setAttribute('fill', 'url(#' + id + ')');
      hatch.setAttribute('pointer-events', 'none');
      node.append(pattern, hatch);
    };
    const create = item => {
      const node = document.createElementNS(svgNs, 'g'), category = categories.get(item.category);
      const sample = layer.querySelector('[data-cfx-role="gantt-lane-item-shape"],[data-cfx-schedule-shape]');
      const height = Number(sample?.getAttribute('height')) || 12, center = laneCenter(item.laneId, true) ?? plot.y;
      const { x, width } = bar(item);
      const y = Math.max(plot.y, center - height / 2), bottom = Math.min(plot.y + plot.height, center + height / 2);
      const bounds = { x, y, width, height: Math.max(0, bottom - y) };
      const shape = svgElement('rect', { ...bounds, rx: source.barRadius,
        fill: category?.fill || source.fallback, 'data-cfx-schedule-shape': '' });
      node._cfxNativeRegion = Object.freeze(bounds);
      node.setAttribute('data-cfx-schedule-item', item.id); node.setAttribute('data-cfx-lane-id', item.laneId);
      node.setAttribute('data-cfx-target-kind', 'point'); node.setAttribute('data-cfx-target-id', 'schedule-edit:' + item.id);
      node.dataset.cfxMetaState = category?.label || item.category;
      if (axis.scale === 'time') node.dataset.cfxRangeScale = 'time';
      node.setAttribute('tabindex', k.hasFeature(root, 'KeyboardNavigation') ? '-1' : '0');
      node.setAttribute('role', 'img'); node.setAttribute('aria-label', label(item));
      node.appendChild(shape);
      paintNewCategory(node, shape, category);
      layer.appendChild(node);
      k.bindTargetFocus(root, node, root.querySelector('.cfx-tooltip'), root.querySelector('.cfx-crosshair'));
      k.listenChart(root, node, 'click', event => {
        if (event.defaultPrevented || toolOwnsPointer()) return;
        event.stopPropagation();
        k.activateDataMark(root, root.querySelector('.cfx-tooltip'), node, event);
      });
      addedMarks.add(node);
      refreshReadout({ ...item, node });
      return node;
    };
    const commitPosition = (item, draft) => {
      const shape = shapeOf(item.node);
      if (shape) {
        paint(item, draft);
        if (item.end === null && draft.end !== null) {
          const base = shapeBases.get(item.node), arrow = item.node.querySelector('[data-cfx-role="gantt-lane-open-end"]');
          if (arrow) {
            base.openArrow = arrow;
            arrow.setAttribute('display', 'none');
          } else {
            base.openFill = shape.getAttribute('fill');
            shape.setAttribute('fill', categories.get(item.category)?.fill || source.fallback);
          }
        }
      }
      else item.node = create(draft);
      Object.assign(item, draft);
      item.node.setAttribute('data-cfx-lane-id', item.laneId);
      refreshReadout(item);
    };
    editor.restore = saved => {
      editor.changed = true;
      editor.added = saved.added;
      const original = new Map(editor.items.map(item => [item.id, item])), lanes = new Set();
      editor.items = saved.items.map(draft => {
        const item = original.get(draft.id);
        if (!item) {
          lanes.add(draft.laneId);
          return { ...draft, node: create(draft) };
        }
        original.delete(draft.id);
        if (!samePosition(item, draft)) {
          lanes.add(item.laneId);
          lanes.add(draft.laneId);
          commitPosition(item, draft);
        }
        return item;
      });
      for (const item of original.values()) {
        deleteMark(item.node);
        lanes.add(item.laneId);
      }
      lanes.forEach(repackLane);
      registry.schedule?.refresh(root);
      k.refreshKeyboardNavigation(root);
    };
    const announce = text => { status.textContent = ''; status.textContent = text; };
    const isCurrent = () => editors.get(root) === editor && svg.isConnected;
    // One gate for every gesture: the host may cancel the event or reject through its validator.
    const propose = (operation, item, draft) => {
      if (!options[operation] || editor.proposing) return false;
      if (draft && (!Number.isFinite(draft.start) || (draft.end !== null && !(isPoint(draft) && (!item || isPoint(item))) && (!Number.isFinite(draft.end) ||
          Math.round(draft.end * 864e6) <= Math.round(draft.start * 864e6))) || !laneLabels.has(draft.laneId))) return false;
      if (draft && item && samePosition(item, draft)) return false;
      const accepted = draft ? { ...item, ...draft } : null;
      const next = { ...editor, items: editor.items.map(other => other === item ? accepted : other).filter(Boolean) };
      if (operation === 'add') next.items.push(accepted);
      const detail = { operation, item: copyItem(accepted || item), previous: item ? copyItem(item) : null, state: snapshot(next) };
      const chartId = root.dataset.cfxChartId || '';
      const event = new CustomEvent('cfxscheduleedit', { bubbles: true, composed: true, cancelable: true, detail: structuredClone({ chartId, ...detail }) });
      editor.proposing = true;
      try {
        let verdict;
        try {
          root.dispatchEvent(event);
          if (!isCurrent()) return false;
          const validator = k.scheduleValidator(root);
          verdict = event.defaultPrevented ? false : validator?.(structuredClone({ chartId, ...detail }));
        } catch (_) {
          verdict = false;
        }
        if (!isCurrent()) return false;
        if (verdict !== true && verdict !== undefined) {
          k.emitHostEvent(root, 'cfxscheduleeditrejected', { operation, item: detail.item, reason: typeof verdict === 'string' ? verdict : '' });
          announce(k.uiText(root, 'scheduleEditRejected', 'Edit rejected') + (typeof verdict === 'string' ? ': ' + verdict : ''));
          return false;
        }
        if (operation === 'add') {
          draft.node = create(draft);
          editor.items.push(draft);
          repackLane(draft.laneId);
        }
        else if (operation === 'delete') {
          editor.items = editor.items.filter(other => other !== item);
          const target = k.targetIdentity(item.node);
          if (item.node.classList.contains('cfx-selected'))
            k.runSelectionCommand(root, { targets: [target] }, { mode: 'remove', emit: true, sync: true }, isCurrent);
          if (!isCurrent()) return false;
          if (root.dataset.cfxPinnedTarget === k.targetKey(target)) k.unpinTooltip(root);
          if (!isCurrent()) return false;
          deleteMark(item.node);
          repackLane(item.laneId);
        }
        else {
          const key = k.targetKey(k.targetIdentity(item.node)), previousLane = item.laneId;
          commitPosition(item, draft);
          repackLane(item.laneId);
          if (previousLane !== item.laneId) repackLane(previousLane);
          const tip = root.querySelector('.cfx-tooltip');
          if (root.dataset.cfxPinnedTarget === key) k.pinTip(root, tip, item.node, null, false, isCurrent);
          else if (root.dataset.cfxHoverKey === key) {
            k.setHover(root, item.node, false, false);
            k.showTip(root, tip, item.node);
          }
          if (!isCurrent()) return false;
          if (item.node.classList.contains('cfx-selected')) k.publishCompare(root, false);
          if (!isCurrent()) return false;
        }
        editor.changed = true;
        if (operation === 'regroup' || operation === 'add') registry.schedule?.refresh(root);
        k.refreshKeyboardNavigation(root);
        if (!isCurrent()) return false;
        announce(label(draft || item));
        k.emitHostEvent(root, 'cfxschedulechange', { operation, item: detail.item, state: detail.state });
        return true;
      } finally {
        editor.proposing = false;
      }
    };
    const itemOf = node => { const mark = node instanceof Element ? node.closest(itemSelector) : null; return mark ? editor.items.find(item => item.node === mark) : null; };
    const pointer = event => toSvg(event.clientX, event.clientY);
    const toolOwnsPointer = () => ['pan', 'brush'].includes(root.dataset.cfxMode);
    k.listenChart(root, svg, 'pointerdown', event => {
      editor.suppressClick = false;
      if (event.defaultPrevented || toolOwnsPointer()) return;
      const item = event.button === 0 && !editor.drag ? itemOf(event.target) : null;
      const node = shapeOf(item?.node);
      if (!node) return;
      const shape = node.getBoundingClientRect(), edge = Math.min(6, shape.width / 4);
      const mode = options.resize && !isPoint(item) && event.clientX - shape.left <= edge ? 'start'
        : options.resize && !isPoint(item) && shape.right - event.clientX <= edge ? 'end' : 'move';
      if (mode === 'move' && !options.move && !options.regroup) return;
      editor.drag = { item, mode, origin: pointer(event), moved: false, draft: null, pointerId: event.pointerId };
      event.preventDefault();
    });
    k.listenChart(root, window, 'pointermove', event => {
      const drag = editor.drag;
      if (!drag || drag.pointerId !== event.pointerId) return;
      const at = pointer(event), delta = snap(valueAt(at.x) - valueAt(drag.origin.x)), item = drag.item;
      drag.moved ||= Math.hypot(at.x - drag.origin.x, at.y - drag.origin.y) > 3;
      if (!drag.moved) return;
      if (!drag.restore) {
        svg.setPointerCapture?.(event.pointerId);
        const shape = shapeOf(item.node), width = shape.getAttribute('width');
        const base = surface(item.node, shape, item.laneId);
        const transforms = base.layers.map(layer => layer.getAttribute('transform'));
        const caption = base.caption?.node, captionDisplay = caption?.getAttribute('display');
        drag.restore = () => {
          resizeShape(shape, base, width);
          if (captionDisplay === null) caption.removeAttribute('display');
          else if (caption) caption.setAttribute('display', captionDisplay);
          base.layers.forEach((layer, index) => {
            if (transforms[index] === null) layer.removeAttribute('transform');
            else layer.setAttribute('transform', transforms[index]);
          });
        };
      }
      const lane = drag.mode === 'move' && options.regroup ? laneAt(at.y) || item.laneId : item.laneId;
      drag.draft = drag.mode === 'start' ? { start: Math.min(item.start + delta, endOf(item) - step), end: item.end, laneId: item.laneId }
        : drag.mode === 'end' ? { start: item.start, end: Math.max(endOf(item) + delta, item.start + step), laneId: item.laneId }
        : { start: item.start + (options.move ? delta : 0), end: item.end === null ? null : item.end + (options.move ? delta : 0), laneId: lane };
      paint(item, drag.draft, true);
    }, true);
    const finish = (commit) => {
      const drag = editor.drag; editor.drag = null;
      if (!drag) return;
      if (svg.hasPointerCapture?.(drag.pointerId)) svg.releasePointerCapture(drag.pointerId);
      editor.suppressClick = drag.moved;
      drag.restore?.();
      if (!drag.draft) return;
      const item = drag.item, draft = drag.draft;
      const operation = drag.mode !== 'move' ? 'resize' : draft.laneId !== item.laneId ? 'regroup' : 'move';
      if (commit) propose(operation, item, draft);
    };
    const finishPointer = (event, commit) => { if (editor.drag?.pointerId === event.pointerId) finish(commit); };
    k.listenChart(root, window, 'pointerup', event => finishPointer(event, true), true);
    k.listenChart(root, window, 'pointercancel', event => finishPointer(event, false), true);
    k.listenChart(root, svg, 'lostpointercapture', event => finishPointer(event, false));
    k.listenChart(root, svg, 'click', event => {
      if (editor.suppressClick) { editor.suppressClick = false; event.preventDefault(); event.stopPropagation(); }
    }, true);
    k.listenChart(root, svg, 'dblclick', event => {
      if (!options.add || toolOwnsPointer() || itemOf(event.target)) return;
      const at = pointer(event);
      if (at.x < plot.x || at.x > plot.x + plot.width || at.y < plot.y || at.y > plot.y + plot.height) return;
      const laneId = laneAt(at.y);
      if (!laneId) return;
      event.preventDefault();
      event.stopPropagation();
      const start = snap(valueAt(at.x));
      propose('add', null, { id: 'new-' + (++editor.added), laneId, start, end: start + options.newItemMinutes * minute, category: options.category || source.category });
    });
    k.listenChart(root, window, 'keydown', event => { if (event.key === 'Escape' && editor.drag) { finish(false); event.preventDefault(); event.stopPropagation(); } }, true);
    // Alt+arrows move, Alt+Shift+arrows resize the end, Alt+Up/Down regroup, Delete removes, Insert adds; Escape cancels a drag.
    k.listenChart(root, svg, 'keydown', event => {
      const item = itemOf(event.target);
      if (!shapeOf(item?.node) || editor.drag) return;
      let handled = true;
      if (event.altKey && (event.key === 'ArrowLeft' || event.key === 'ArrowRight')) {
        if (!(event.shiftKey ? options.resize && !isPoint(item) : options.move)) return;
        const delta = event.key === 'ArrowLeft' ? -step : step;
        if (event.shiftKey) propose('resize', item, { start: item.start, end: Math.max(endOf(item) + delta, item.start + step), laneId: item.laneId });
        else propose('move', item, { start: item.start + delta, end: item.end === null ? null : item.end + delta, laneId: item.laneId });
      } else if (event.altKey && (event.key === 'ArrowUp' || event.key === 'ArrowDown')) {
        if (!options.regroup) return;
        const visibleLanes = laneOrder.map(id => ({ id, y: laneCenter(id) })).filter(lane => lane.y !== null).sort((a, b) => a.y - b.y);
        const index = visibleLanes.findIndex(lane => lane.id === item.laneId);
        const lane = visibleLanes[index + (event.key === 'ArrowUp' ? -1 : 1)]?.id;
        if (lane) propose('regroup', item, { start: item.start, end: item.end, laneId: lane });
      } else if (event.key === 'Delete' || event.key === 'Backspace') {
        if (!options.delete) return;
        const next = editor.items.find(other => other !== item && other.laneId === item.laneId && shapeOf(other.node))?.node;
        if (propose('delete', item, null)) next?.focus();
      } else if (event.key === 'Insert') {
        if (!options.add) return;
        const start = snap(endOf(item)), draft = { id: 'new-' + (++editor.added), laneId: item.laneId, start, end: start + options.newItemMinutes * minute, category: options.category || source.category };
        if (propose('add', null, draft) && bar(draft).width > 0) draft.node.focus();
      } else if (addedMarks.has(item.node) && k.hasFeature(root, 'KeyboardNavigation') && !event.altKey && !event.ctrlKey && !event.metaKey) {
        if ((event.key === 'Enter' || event.key === ' ') && bar(item).width > 0)
          k.activateDataMark(root, root.querySelector('.cfx-tooltip'), item.node, event);
        else handled = k.focusAdjacentTarget(root, item.node, event.key);
      } else handled = false;
      if (handled) { event.preventDefault(); event.stopPropagation(); }
    }, true);
    k.ownChartWork(root, () => {
      finish(false);
      for (const node of marks.values()) {
        const base = shapeBases.get(node);
        if (base) {
          const shape = shapeOf(node);
          resizeShape(shape, base, base.width);
          if (base.region === undefined) delete node._cfxNativeRegion;
          else node._cfxNativeRegion = base.region;
          if (base.openArrow) base.openArrow.removeAttribute('display');
          if (base.openFill) shape.setAttribute('fill', base.openFill);
          node.setAttribute('data-cfx-lane-id', base.laneId);
          for (const layer of base.layers) layer.replaceWith(...layer.childNodes);
        }
      }
      for (const [node, visible] of deletedMarks) {
        node.classList.remove('cfx-schedule-deleted');
        if (visible === null) node.removeAttribute('data-cfx-visible');
        else node.setAttribute('data-cfx-visible', visible);
      }
      for (const [node, readout] of originalReadouts) {
        for (const [name, value] of readout.fields) {
          if (value === null) node.removeAttribute(name); else node.setAttribute(name, value);
        }
        if (readout.title) readout.title.textContent = readout.text;
      }
      for (const node of addedMarks) node.remove();
      status.remove();
      if (editors.get(root) === editor) editors.delete(root);
    });
  };
  const state = root => { const editor = editors.get(root); return editor ? snapshot(editor) : null; };
  const capture = root => {
    const editor = editors.get(root);
    return editor?.changed && { items: editor.items.map(copyItem), added: editor.added };
  };
  const restore = (root, saved) => editors.get(root)?.restore(saved);
  registry['schedule-edit'] = Object.freeze({ bind, state, capture, restore });
})();
