// ChartForgeX data feature: CSV/JSON download and copy, Excel/PDF through an optional OfficeIMO adapter, and the chart context menu.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry.data) return;
  const finite = value => value !== undefined && value !== null && String(value).trim() !== '' && Number.isFinite(Number(value));
  const targetNodes = (root, k) => Array.from(root.querySelectorAll('[data-cfx-target-kind][data-cfx-target-id]'))
    .filter(node => {
      const kind = k.renderedTargetKind(node);
      return kind !== 'legend' && (kind !== 'series' || node.dataset.cfxValue !== undefined)
        && !k.isPassiveTarget(node) && !node.closest('defs,[data-cfx-role="legend-item"],.cfx-schedule-deleted');
    });
  // The measures one observation carries, in the column order CSV and Excel share. Kinds left out export one value.
  const families = Object.fromEntries(Object.entries({ bubble: 'value', errorbar: 'value xLower xUpper yLower yUpper',
    candlestick: 'open high low close', ohlc: 'open high low close', rangeband: 'lower upper', rangearea: 'lower upper',
    rangebar: 'start end', dumbbell: 'start end', waterfall: 'value start end', differencearea: 'first second',
    boxplot: 'minimum q1 median q3 maximum', boxplotoutlier: 'outlier' }).map(([kind, names]) => [kind, names.split(' ')]));
  const kindOf = node => (node.dataset.cfxKind || '').toLowerCase();
  const member = name => name[0].toUpperCase() + name.slice(1);
  const measures = (node, row) => [...(families[kindOf(node)] || ['value']), 'size', 'colorValue'].flatMap(name => {
    const raw = name !== 'value' && name !== 'outlier' ? node.dataset['cfx' + member(name)]
      : typeof row.value === 'number' ? row.value : undefined;
    if (!finite(raw)) return name === 'value' ? [] : [[name]];
    // Horizontal error bounds share the X axis, so a time axis gives them the same ISO form as x.
    const date = name[0] === 'x' && typeof row.x === 'string';
    return [[name, date ? new Date(Math.round((raw - 25569) * 864e5)).toISOString() : Number(raw)]];
  });
  const targetRows = (k, nodes) => {
    const seen = new Set();
    // Viewport visibility controls hit testing, not the saved report's data.
    const entries = nodes.flatMap(node => {
      const target = k.targetIdentity(node), key = JSON.stringify([target.targetKind, target.targetId, target.seriesKey]);
      if (seen.has(key)) return [];
      seen.add(key);
      const data = node.dataset, row = { ...target, seriesIndex: target.series, series: k.seriesLabel(node), category: target.category ?? target.label, x: target.x,
        nodeId: data.cfxNode, parentId: data.cfxParent, sourceId: data.cfxSource, destinationId: data.cfxTarget,
        hierarchyPath: k.tooltipHierarchy(node)?.path,
        ...(data.cfxScheduleLaneLabel !== undefined ? { laneId: data.cfxLaneId, lane: data.cfxScheduleLaneLabel } : {}),
        value: target.numericValue ?? target.value, ...(target.sourcePoint !== undefined ? { sourcePoint: Number(target.sourcePoint) } : {}) };
      return [{ node, row, facts: measures(node, row) }];
    });
    // A measure any observation of a kind carries keeps its place for all of them, so gaps never reorder columns.
    const id = (node, name) => kindOf(node) + ' ' + name;
    const present = new Set(entries.flatMap(({ node, facts }) => facts.filter(fact => fact[1] !== undefined).map(([name]) => id(node, name))));
    return entries.map(({ node, row, facts }) => {
      const kept = facts.filter(([name]) => present.has(id(node, name)));
      return { node, row: Object.assign(row, Object.fromEntries(kept)), facts: kept };
    });
  };
  const rows = (root, k) => targetRows(k, targetNodes(root, k)).map(entry => entry.row);
  // Excel and PDF come from OfficeIMO's ChartForgeX adapter when the page loads it; nothing here writes either format.
  const officeWriter = () => {
    const office = globalThis.OfficeIMO;
    return office && typeof office.exportChartForgeX === 'function' ? office.exportChartForgeX : null;
  };
  const scalarKinds = new Set('line stepline area steparea stackedarea scatter bar horizontalbar lollipop slope trendline pie donut funnel pyramid'.split(' '));
  const officeNodes = (root, k) => {
    const nodes = targetNodes(root, k).filter(node => k.renderedTargetKind(node) !== 'annotation');
    return nodes.some(({ dataset: data }) => finite(data.cfxValue ?? data.cfxY ?? data.cfxMedian))
      && nodes.every(node => scalarKinds.has(kindOf(node)) || families[kindOf(node)]) ? nodes : null;
  };
  // Excel's day number for an ISO instant, including its 29 February 1900.
  const excelDay = iso => {
    const time = Date.parse(iso), day = time / 864e5 + 25568 + (time >= -2203891200000);
    if (!(day >= 1)) throw new RangeError('Excel dates start in 1900.');
    return day;
  };
  const chartCapture = (root, k, nodes, markup) => {
    const entries = nodes ? targetRows(k, nodes).filter(({ facts }) => facts.some(fact => fact[1] !== undefined)) : [];
    const kind = entries.length && entries.every(({ row }) => typeof row.x === 'string') ? 'date'
      : !k.hasCategoryBindings(root) && entries.length && entries.every(({ row }) => Number.isFinite(row.x)) ? 'number' : 'category';
    const scalar = entries.every(({ node, facts }) => !families[kindOf(node)] && facts.length === 1);
    // OfficeIMO writes one number per series and x value, so each measure travels as its own series and an observation
    // stays on one row. If any series repeats an x value, every row is numbered: OfficeIMO joins rows on one x column,
    // so numbering only the repeats could merge an observation number with a real x value.
    const build = numbered => {
      const series = new Map(), shown = new Map(), seen = new Set();
      let unique = true;
      entries.forEach(({ node, row, facts }, index) => {
        const data = node.dataset, owner = row.seriesKey || row.seriesIndex || row.series || '';
        const label = data.cfxXLabel ?? data.cfxFormattedX, category = row.categoryPath?.join(' / ') ?? row.category;
        const x = numbered ? index + 1 : kind === 'category' ? category : row.x;
        const xCaption = numbered === (kind === 'category') ? numbered ? category : label : undefined;
        // OfficeIMO matches dates by millisecond, so instants that differ below that repeat an x value too.
        // Positions that share a category label must not share a row either.
        const match = kind === 'date' && !numbered ? Date.parse(x) : x, place = xCaption ?? row.x;
        const key = JSON.stringify([owner, match]);
        // A box and its only outlier repeat an x value too, although their columns differ.
        if (x === undefined || seen.has(key) || shown.has(match) && shown.get(match) !== place) unique = false;
        shown.set(match, place); seen.add(key);
        const add = (id, name, value, caption, measure) => {
          // OfficeIMO adds the series ID to headings that repeat, so measures carry their owner's, and their own
          // name only when two measures of one series share a label.
          if (!series.has(id)) series.set(id, { id: [...series.values()].some(other => other.id === owner && other.name === name) ? owner + ' ' + measure : owner, name, points: [] });
          if (value === undefined) return;
          const target = series.get(id), date = typeof value === 'string';
          if (date && !target.format?.includes(':')) target.format = 'yyyy-mm-dd' + (Date.parse(value) % 864e5 ? ' hh:mm:ss' : '');
          target.points.push({ x, y: date ? excelDay(value) : value, xCaption, caption });
        };
        if (numbered && kind !== 'category') add('x', 'X', row.x, label);
        for (const [name, value] of facts) {
          const main = name === 'value' || name === 'outlier', plain = name === 'value' && !families[kindOf(node)];
          const key = data.cfxWhiskerPolicy === 'Iqr' && { minimum: 'lower-whisker', maximum: 'upper-whisker' }[name]
            || (name === 'colorValue' ? 'color' : name.replace(/[A-Z]/g, letter => '-' + letter.toLowerCase()));
          const attribute = 'data-cfx-label-' + key;
          const heading = plain ? '' : ' ' + (node.closest('[' + attribute + ']')?.getAttribute(attribute) || member(key.replace('-', ' ')));
          add(scalar ? owner : JSON.stringify([owner, name]), (row.series || owner || 'Value') + heading, value,
            main ? data.cfxFormattedValue ?? data.cfxFullLabel : data['cfxFormatted' + member(name)], name);
        }
      });
      return (unique || scalar || numbered) && { x: numbered ? { kind: 'number', title: 'Observation' } : { kind }, series: [...series.values()] };
    };
    const svg = root.querySelector('.cfx-stage svg'), title = root.getAttribute('aria-label') || svg?.querySelector(':scope > title')?.textContent;
    const description = svg?.querySelector(':scope > desc')?.textContent?.trim();
    return { version: 1, title, description, ...(build(false) || build(true)), y: { title: root.dataset.cfxLabelValue }, svg: markup || undefined };
  };
  const exportOffice = async (root, k, format) => {
    const ready = officeWriter();
    if (!ready && !registry.office) return false;
    const work = new AbortController();
    const release = k.ownChartWork(root, () => work.abort());
    const active = () => !work.signal.aborted && root.isConnected;
    const diagnostics = [], onDiagnostic = diagnostic => { diagnostics.push({ ...diagnostic }); };
    try {
      if (!active()) return false;
      const nodes = format === 'xlsx' && officeNodes(root, k);
      const pdf = format === 'pdf' && await k.loadChartFeature('pdf');
      if (!active()) return false;
      if (format === 'pdf' && !pdf) throw new Error('The chart PDF export script could not be loaded.');
      const drawing = pdf && k.capturePdfSvg(root, pdf.prepare);
      if (!nodes && !drawing) return false;
      const capture = chartCapture(root, k, nodes, drawing?.data);
      if (format === 'xlsx' && !capture.series.length) return false;
      const write = ready || await registry.office(work.signal);
      if (!active()) return false;
      const blob = pdf ? await pdf.writePdf(root, k, write, capture, drawing.svg, diagnostics, onDiagnostic, active, work.signal)
        : await write(capture, format, { onDiagnostic });
      if (!blob || !active()) return false;
      k.downloadBlob(root, blob, format, format);
      if (diagnostics.length) k.emitHostEvent(root, 'cfxexportwarning', { format, action: 'download', diagnostics });
      return true;
    } catch (error) {
      if (active()) k.emitHostEvent(root, 'cfxexporterror', { format, action: 'download', message: String(error?.message || error), diagnostics,
        ...(error?.code ? { code: error.code, characters: error.characters } : {}) });
      return false;
    } finally { release(); }
  };
  const text = (root, k, format) => {
    const data = rows(root, k);
    if (format === 'json') return JSON.stringify(data, null, 2);
    const fields = Array.from(new Set(data.flatMap(row => Object.keys(row))));
    // Spreadsheet readers execute formulas even inside quoted CSV cells. Only
    // text receives the literal prefix; numeric facts and raw JSON stay exact.
    const cell = value => {
      let content = value && typeof value === 'object' ? JSON.stringify(value) : String(value ?? '');
      if (typeof value !== 'number' && /^[\s\u0000-\u001f]*[=+@-]|^[\t\r\n]/.test(content)) content = "'" + content;
      return '"' + content.replace(/"/g, '""') + '"';
    };
    return [fields.map(cell).join(','), ...data.map(row => fields.map(field => cell(row[field])).join(','))].join('\r\n');
  };
  // A modal dialog makes the rest of the page inert and paints over it, so chart-owned floating UI joins the
  // chart's open dialog and, where the Popover API exists, the top layer above it.
  const openDialog = root => {
    for (let node = root; node; node = node.assignedSlot || node.parentElement || node.getRootNode().host)
      if (node.localName === 'dialog' && node.open) return node;
  };
  const mountFloating = (root, node, dialog = openDialog(root)) => {
    const tree = root.getRootNode();
    if (dialog?.getRootNode() === tree) { dialog.appendChild(node); return; }
    // Keep the chart's styles and focus scope when its light DOM is slotted into a shadow dialog.
    if (dialog) for (let child = root; child; child = child.parentElement) {
      if (!child.assignedSlot) continue;
      node.slot = child.slot;
      child.parentNode.appendChild(node);
      return;
    }
    (tree.host ? tree : root.ownerDocument.body).appendChild(node);
  };
  const copy = async (root, k, format) => {
    const value = text(root, k, format);
    try {
      if (navigator.clipboard?.writeText) await navigator.clipboard.writeText(value);
      else {
        const doc = root.ownerDocument, input = doc.createElement('textarea');
        let active = root.getRootNode().activeElement || doc.activeElement;
        while (active?.shadowRoot?.activeElement) active = active.shadowRoot.activeElement;
        input.className = 'cfx-chart-clipboard'; input.value = value;
        mountFloating(root, input);
        try { input.focus({ preventScroll: true }); input.select(); if (!doc.execCommand('copy')) throw new Error('Clipboard copy is unavailable.'); }
        finally { input.remove(); active?.focus?.({ preventScroll: true }); }
      }
      k.emitHostEvent(root, 'cfxexport', { format, action: 'copy' }); return true;
    } catch (error) {
      k.emitHostEvent(root, 'cfxexporterror', { format, action: 'copy', message: String(error.message || error) }); return false;
    }
  };
  const exportData = (root, k, format, copied) => {
    if (!k.hasFeature(root, 'Export')) return Promise.resolve(false);
    if (format === 'xlsx' || format === 'pdf') return copied ? Promise.resolve(false) : exportOffice(root, k, format);
    if (copied) return copy(root, k, format);
    k.downloadBlob(root, new Blob([text(root, k, format)], { type: format === 'json' ? 'application/json;charset=utf-8' : 'text/csv;charset=utf-8' }), format, format);
    return Promise.resolve(true);
  };
  // Host items come from C# (dispatched as cfxcontextaction), the controller, or a
  // saved page's cfxContextMenuItems property. Invalid page-provided items are ignored.
  const hostItems = (root, k) => {
    let declared = [];
    try { declared = JSON.parse(root.dataset.cfxContextItems || '[]'); } catch (_) { declared = []; }
    const page = Array.isArray(root.cfxContextMenuItems) ? root.cfxContextMenuItems.filter(item => item && typeof item.id === 'string'
      && typeof item.label === 'string' && item.label.trim() && typeof item.action === 'function') : [];
    const items = [...declared.filter(item => item && item.id && item.label).map(item => ({ id: item.id, label: item.label, disabled: item.disabled === true,
      action: context => root.dispatchEvent(new CustomEvent('cfxcontextaction', { bubbles: true, composed: true,
        detail: { id: item.id, chartId: context.chartId, selection: context.selection, data: context.data } })) })),
      ...k.contextMenuItems(root), ...page];
    const ids = new Set();
    return items.filter(item => !ids.has(item.id) && ids.add(item.id));
  };
  const menus = new WeakMap();
  const closeMenu = (root, restore = false) => {
    const state = menus.get(root); if (!state) return;
    menus.delete(root);
    for (const cleanup of state.cleanups.splice(0)) cleanup?.();
    state.menu.remove();
    if (restore && state.returnFocus?.isConnected) state.returnFocus.focus?.({ preventScroll: true });
  };
  const openMenu = (root, k, x, y) => {
    const view = root.ownerDocument.defaultView, stage = root.querySelector('.cfx-stage');
    if (!view || !stage) return false;
    const label = (key, fallback) => k.uiText(root, key, fallback);
    const actions = Array.from(root.querySelectorAll('[data-cfx-reset],.cfx-toolbar [data-cfx-export]'));
    const canExport = k.hasFeature(root, 'Export');
    const extras = [...(canExport ? ['csv', 'json'].flatMap(format => [
      { id: format, label: label('Download' + format.toUpperCase(), 'Download ' + format.toUpperCase()), action: () => exportData(root, k, format, false) },
      { id: 'copy-' + format, label: label('Copy' + format.toUpperCase(), 'Copy ' + format.toUpperCase()), action: () => exportData(root, k, format, true) }
    ]) : []), ...(canExport && (officeWriter() || registry.office) ? [
      ...(officeNodes(root, k) ? [{ id: 'xlsx', label: label('DownloadXlsx', 'Download Excel (.xlsx)'), action: () => exportData(root, k, 'xlsx') }] : []),
      ...(stage.querySelector('svg') ? [{ id: 'pdf', label: label('DownloadPdf', 'Download PDF'), action: () => exportData(root, k, 'pdf') }] : [])
    ] : []), ...hostItems(root, k),
    ...(k.annotationsDisconnected(root) ? [{ id: 'annotations', label: label('AnnotationDisconnected', 'Annotations need a connected host'), disabled: true }] : [])];
    if (!actions.some(action => !action.disabled && !action.hidden) && !extras.some(item => !item.disabled)) return false;
    closeMenu(root);
    // The menu replaces any transient readout under the pointer.
    k.clearHover(root, true, true); k.hideTip(root, root.querySelector('.cfx-tooltip'), true); k.hideCrosshair(root, root.querySelector('.cfx-crosshair'));
    const tree = root.getRootNode(), style = view.getComputedStyle(root);
    const returnFocus = tree.activeElement || root;
    k.rememberMenuFocus(root, root.contains(returnFocus) ? returnFocus : stage);
    const menu = root.ownerDocument.createElement('div');
    const state = { menu, returnFocus, cleanups: [() => k.rememberMenuFocus(root, null)] };
    menus.set(root, state);
    menu.className = 'cfx-chart-context-menu'; menu.setAttribute('role', 'menu');
    menu.setAttribute('aria-label', label('ChartControls', 'Chart controls'));
    menu.dir = style.direction; menu.lang = root.lang;
    for (const name of ['--cfx-tooltip-surface', '--cfx-tooltip-text', '--cfx-tooltip-muted', '--cfx-tooltip-line', '--cfx-tooltip-font',
      '--cfx-tooltip-shadow', '--cfx-tooltip-radius', '--cfx-control-radius', '--cfx-focus-ring', '--cfx-default-host-accent', '--cfx-host-accent',
      '--hfx-type-body-size', '--hfx-type-body-line-height'])
      menu.style.setProperty(name, style.getPropertyValue(name));
    menu.style.visibility = 'hidden';
    const button = (text, id, disabled) => {
      const item = root.ownerDocument.createElement('button'); item.type = 'button'; item.setAttribute('role', 'menuitem');
      item.textContent = text; item.disabled = disabled; item.dataset.cfxContextAction = id;
      menu.appendChild(item); return item;
    };
    const items = actions.map(action => {
      const item = button(action.title || action.textContent, action.dataset.cfxExport || 'reset', action.disabled || action.hidden);
      state.cleanups.push(k.listenChart(root, item, 'click', () => {
        const enabled = action.isConnected && root.contains(action) && !action.disabled && !action.hidden;
        closeMenu(root, true); if (enabled) action.click();
      }));
      return item;
    });
    extras.forEach((action, index) => {
      if (index === 0 && items.length) menu.appendChild(root.ownerDocument.createElement('hr')).setAttribute('role', 'separator');
      const item = button(action.label, action.id, action.disabled === true);
      items.push(item);
      state.cleanups.push(k.listenChart(root, item, 'click', () => {
        closeMenu(root, true);
        action.action({ root, chartId: root.dataset.cfxChartId, selection: k.selectedTargets(root), data: rows(root, k) });
      }));
    });
    const dialog = openDialog(root), layered = dialog && menu.showPopover;
    if (layered) menu.popover = 'manual';
    mountFloating(root, menu, dialog);
    if (layered) menu.showPopover();
    const bounds = menu.getBoundingClientRect(), gap = 8;
    const clip = dialog && !layered ? dialog.getBoundingClientRect() : null;
    const left = Math.max(gap, (clip?.left ?? 0) + gap, Math.min(x, Math.min(clip?.right ?? Infinity, view.innerWidth) - bounds.width - gap));
    const top = Math.max(gap, (clip?.top ?? 0) + gap, Math.min(y, Math.min(clip?.bottom ?? Infinity, view.innerHeight) - bounds.height - gap));
    // The first measurement starts at the fixed containing block's origin.
    menu.style.left = (left - bounds.left) / (clip ? bounds.width / menu.offsetWidth || 1 : 1) + 'px';
    menu.style.top = (top - bounds.top) / (clip ? bounds.height / menu.offsetHeight || 1 : 1) + 'px';
    menu.style.visibility = '';
    // A portal snapshots its island's roles. Dismiss it when that island changes.
    const theme = new view.MutationObserver(records => {
      const closed = records.some(record => record.attributeName === 'open' && (record.oldValue === null || !record.target.open));
      if (closed || records.some(record => record.attributeName !== 'open')) closeMenu(root, !closed);
    });
    const attributes = ['class', 'style', 'data-theme', 'data-hfx-theme', 'data-hfx-style'];
    for (let owner = root; owner; owner = owner.assignedSlot || owner.parentElement || owner.getRootNode().host) {
      const modalAncestor = owner.localName === 'dialog' && owner.open;
      theme.observe(owner, { attributeFilter: modalAncestor ? [...attributes, 'open'] : attributes, attributeOldValue: modalAncestor });
    }
    state.cleanups.push(() => theme.disconnect());
    state.cleanups.push(k.listenChart(root, view.matchMedia('(prefers-color-scheme: dark)'), 'change', () => closeMenu(root, true)));
    const enabled = items.filter(item => !item.disabled);
    state.cleanups.push(k.listenChart(root, menu, 'keydown', event => {
      if (event.key === 'Escape') { event.preventDefault(); event.stopPropagation(); closeMenu(root, true); return; }
      if (event.key === 'Tab') { closeMenu(root, true); return; }
      if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) return;
      event.preventDefault();
      const current = enabled.indexOf(root.getRootNode().activeElement);
      const index = event.key === 'Home' ? 0 : event.key === 'End' ? enabled.length - 1
        : (current + (event.key === 'ArrowDown' ? 1 : -1) + enabled.length) % enabled.length;
      enabled[index]?.focus();
    }));
    state.cleanups.push(k.listenChart(root, root.ownerDocument, 'pointerdown', event => {
      if (!event.composedPath().includes(menu)) closeMenu(root);
    }, true));
    state.cleanups.push(k.listenChart(root, view, 'resize', () => closeMenu(root, true)));
    state.cleanups.push(k.listenChart(root, root.ownerDocument, 'scroll', event => {
      if (!event.composedPath().includes(menu)) closeMenu(root, true);
    }, true));
    enabled[0]?.focus({ preventScroll: true });
    return true;
  };
  registry.data = Object.freeze({ exportData, openMenu, closeMenu, rows });
})();
