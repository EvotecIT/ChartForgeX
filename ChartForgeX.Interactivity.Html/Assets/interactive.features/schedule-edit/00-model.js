// ChartForgeX schedule editing feature: opt-in add, move, resize, regroup and delete for Gantt lane items,
// state timeline segments and classic Gantt tasks.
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
  // Each lane kind has its own drawing layer and marks. Classic tasks own their row, so they never regroup or take new items.
  const role = name => '[data-cfx-role="' + name + '"]';
  const kinds = { lane: ['gantt-lanes', 'gantt-lane-item'], state: ['state-timeline', 'state-timeline-segment'], task: ['gantt-chart', 'gantt-task', 'gantt-milestone'] };
  const markRoles = Object.values(kinds).flatMap(([, ...roles]) => roles);
  const markSelector = markRoles.map(role).join(','), itemSelector = markSelector + ',[data-cfx-schedule-item]';
  const shapeSelector = markRoles.map(name => role(name + '-shape')).join(',') + ',[data-cfx-schedule-shape]';
  const minute = 1 / 1440;
  const readoutFields = ['start', 'end', 'range-start', 'range-end', 'range-start-instant', 'range-end-instant',
    'range-inclusive-end-instant', 'range-label', 'label', 'duration', 'formatted-start', 'formatted-end',
    'meta-start', 'meta-end', 'meta-duration', 'schedule-lane-label', 'open'].map(key => 'data-cfx-' + key).concat('aria-label');
  const copyItem = item => ({ id: item.id, laneId: item.laneId, start: item.start, end: item.end, category: item.category,
      ...(item.sourceLane ? { sourceLane: item.sourceLane, source: item.source } : {}), ...(item.label ? { label: item.label } : {}), ...(item.parts ? { parts: item.parts } : {}) });
  // A drawn run can join several source segments. Moving shifts them together; resizing keeps the ones the run still covers.
  const partsFor = (item, draft, resize) => {
    const delta = draft.start - item.start;
    const parts = resize ? item.parts.filter(part => part.end > draft.start && part.start < draft.end).map(part => ({ ...part }))
      : item.parts.map(part => ({ ...part, start: part.start + delta, end: part.end + delta }));
    parts[0].start = draft.start;
    parts[parts.length - 1].end = draft.end;
    return parts;
  };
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
      const { id, laneId, parts, ...value } = copyItem(item);
      byId.get(laneId).push(...(parts ? parts.map(part => ({ ...value, ...part })) : [value]));
    }
    for (const lane of lanes) lane.items.sort((left, right) => left.start - right.start);
    return { version: editor.version, lanes };
  };
  const boxOf = shape => shape.localName === 'rect'
    ? Object.fromEntries(['x', 'y', 'width', 'height'].map(name => [name, Number(shape.getAttribute(name))])) : shape.getBBox();
  // The same connector routes as VisualScheduleCompiler.DependencyRouting.cs, so an accepted edit keeps its links when C# renders it.
  const linkRoute = (source, target, surfaces, layout) => {
    const { top, bottom, right, slot, arrow, stub, clearance, half, radius } = layout, terminal = half + .0001;
    const fits = route => half <= 0 || route.every(([x, y], index) => {
      if (y - half < top || y + half > bottom) return false;
      const [fromX, fromY] = route[Math.max(0, index - 1)];
      return !index || !surfaces.some(box => Math.min(x, fromX) - half < box.x + box.width && Math.max(x, fromX) + half > box.x
        && Math.min(y, fromY) - half < box.y + box.height && Math.max(y, fromY) + half > box.y);
    });
    const middle = box => box.y + box.height / 2, center = box => box.x + box.width / 2;
    const inset = box => Math.min(radius, Math.min(box.width, box.height) / 2);
    const sourceRight = source.x + source.width, start = [sourceRight + terminal, middle(source)];
    const fromAbove = () => {
      const sourceBottom = source.y + source.height;
      if (arrow <= 0 || target.y - sourceBottom <= half * 2 + arrow) return null;
      const targetInset = Math.max(arrow, inset(target));
      const end = [target.diamond ? center(target) : Math.min(target.x + target.width - targetInset, Math.max(start[0] + arrow * 2, target.x + targetInset)),
        target.y - terminal];
      const elbow = [start, [end[0], start[1]], end];
      if (end[0] >= start[0] + arrow && fits(elbow)) return elbow;
      const finish = source.diamond ? center(source) : sourceRight;
      if (Math.abs(finish - (target.diamond ? center(target) : target.x)) <= clearance * 2) {
        const sourceInset = inset(source);
        const from = [source.diamond ? finish : Math.max(source.x + sourceInset, Math.min(sourceRight - sourceInset, end[0])), sourceBottom + terminal];
        if (end[0] >= from[0] && end[1] > from[1]) {
          const gutter = (from[1] + end[1]) / 2, direct = [from, [from[0], gutter], [end[0], gutter], end];
          if (fits(direct)) return direct;
        }
      }
      if (end[0] < start[0]) return null;
      if (fits(elbow)) return elbow;
      const corridor = Math.max(start[0] + arrow, ...surfaces.filter(box => box.y < target.y && box.y + box.height > source.y)
        .map(box => box.x + box.width + clearance));
      const gutter = target.y - Math.max(clearance, arrow + half + .0001);
      const bypass = [start, [corridor, start[1]], [corridor, gutter], [end[0], gutter], end];
      return fits(bypass) ? bypass : null;
    };
    const fromLeft = () => {
      const end = [target.x - terminal, middle(target)], [x, y] = start, direction = Math.sign(end[1] - y), before = end[0] - arrow;
      const exit = x < right - half ? Math.max(x + arrow, Math.min(x + stub, right - half)) : x + stub;
      const around = (corridor, gutter) => [start, [corridor, y], [corridor, gutter], [before, gutter], [before, end[1]], end];
      const elbow = x / 2 + end[0] / 2;
      const direct = end[0] - x >= arrow * 2 ? [start, [elbow, y], [elbow, end[1]], end] : around(exit, y + direction * slot / 2);
      if (fits(direct)) return direct;
      const bypass = around(Math.max(exit, ...surfaces.map(box => box.x + box.width + clearance)), end[1] - direction * slot / 2);
      return fits(bypass) ? bypass : null;
    };
    const above = fromAbove(), route = above || fromLeft();
    if (!route) return null;
    const [x, y] = route[route.length - 1];
    const head = [[x - arrow, y - arrow], [x, y], above ? [x + arrow, y - arrow] : [x - arrow, y + arrow]];
    return fits(head) ? [route, head] : null;
  };
  const pathOf = points => points.map(([x, y], index) => (index ? 'L ' : 'M ') + Number(x.toFixed(3)) + ' ' + Number(y.toFixed(3))).join(' ');
