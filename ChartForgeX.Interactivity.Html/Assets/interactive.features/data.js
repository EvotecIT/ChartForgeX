// ChartForgeX data feature: CSV/JSON download and copy, Excel/PDF through an optional OfficeIMO adapter, and the chart context menu.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry.data) return;
  const finite = value => value !== undefined && value !== null && String(value).trim() !== '' && Number.isFinite(Number(value));
  const targetNodes = (root, k) => Array.from(root.querySelectorAll('[data-cfx-target-kind][data-cfx-target-id]'))
    .filter(node => {
      const kind = k.renderedTargetKind(node);
      return kind !== 'legend' && (kind !== 'series' || node.dataset.cfxValue !== undefined)
        && !k.isPassiveTarget(node) && !node.closest('defs,[data-cfx-role="legend-item"]');
    });
  const targetRows = (k, nodes) => {
    const seen = new Set();
    // Viewport visibility controls hit testing, not the saved report's data.
    return nodes.flatMap(node => {
      const target = k.targetIdentity(node), key = JSON.stringify([target.targetKind, target.targetId, target.seriesKey]);
      if (seen.has(key)) return [];
      seen.add(key);
      const data = node.dataset, measure = name => data['cfx' + name[0].toUpperCase() + name.slice(1)];
      return [{ node, row: { ...target, seriesIndex: target.series, series: k.seriesLabel(node), category: target.category ?? target.label, x: target.x,
        nodeId: data.cfxNode, parentId: data.cfxParent, sourceId: data.cfxSource, destinationId: data.cfxTarget,
        hierarchyPath: k.tooltipHierarchy(node)?.path,
        value: target.numericValue ?? target.value, ...(target.sourcePoint !== undefined ? { sourcePoint: Number(target.sourcePoint) } : {}),
        ...Object.fromEntries(['open', 'high', 'low', 'close', 'size', 'colorValue'].filter(name => finite(measure(name)))
          .map(name => [name, Number(measure(name))])) } }];
    });
  };
  const rows = (root, k) => targetRows(k, targetNodes(root, k)).map(entry => entry.row);
  // Excel and PDF come from OfficeIMO's ChartForgeX adapter when the page loads it; nothing here writes either format.
  const officeWriter = () => {
    const office = globalThis.OfficeIMO;
    return office && typeof office.exportChartForgeX === 'function' ? office.exportChartForgeX : null;
  };
  // PDF text outside Windows-1252 needs embedded TrueType fonts. A host names them with data-cfx-pdf-font (and
  // optionally data-cfx-pdf-font-bold) on the chart or an ancestor. Each URL is fetched once per page; a failed fetch
  // is reported and retried on the next download, which falls back to OfficeIMO's built-in font meanwhile.
  const pdfFontCache = new Map();
  const loadPdfFont = (office, url, root, diagnostics) => {
    const unavailable = error => {
      diagnostics.push({ code: 'PDF_FONT_UNAVAILABLE', url, message: String(error?.message || error) });
      return null;
    };
    let href;
    try { href = new URL(url, root.ownerDocument.baseURI).href; } catch (error) { return unavailable(error); }
    let pending = pdfFontCache.get(href);
    if (!pending) {
      pending = fetch(href, { credentials: 'same-origin' }).then(response => {
        if (!response.ok) throw new Error('HTTP ' + response.status);
        return response.arrayBuffer();
      }).then(buffer => new office.PdfFont(new Uint8Array(buffer)));
      pdfFontCache.set(href, pending);
      pending.catch(() => pdfFontCache.delete(href));
    }
    return pending.catch(unavailable);
  };
  const pdfFonts = async (root, diagnostics) => {
    const office = globalThis.OfficeIMO, host = root.closest('[data-cfx-pdf-font]');
    const regularUrl = host?.dataset.cfxPdfFont?.trim(), boldUrl = host?.dataset.cfxPdfFontBold?.trim();
    if (!regularUrl) return null;
    if (typeof office?.PdfFont !== 'function') { diagnostics.push({ code: 'PDF_FONT_UNSUPPORTED', url: regularUrl }); return null; }
    const [regular, bold] = await Promise.all([loadPdfFont(office, regularUrl, root, diagnostics),
      boldUrl ? loadPdfFont(office, boldUrl, root, diagnostics) : null]);
    return regular ? { regular, ...(bold ? { bold } : {}) } : null;
  };
  // A PDF never carries altered text: characters that neither the named fonts nor OfficeIMO's Windows-1252 font
  // cover stop the export before anything is written (OfficeIMO would otherwise replace or strip them).
  const missingPdfGlyphs = async (root, capture, fonts) => {
    const office = globalThis.OfficeIMO;
    if (typeof office?.preflightPdfText !== 'function') return [];
    const drawn = Array.from(root.querySelectorAll('.cfx-stage svg text'), node => node.textContent);
    const text = [capture.title, capture.description, ...drawn].filter(Boolean).join(' ').replace(/\s+/g, ' ');
    const options = fonts ? { fonts } : {};
    if ((await office.preflightPdfText(text, options)).supported) return [];
    const missing = [];
    for (const character of new Set(text)) if (!(await office.preflightPdfText(character, options)).supported) missing.push(character);
    return missing;
  };
  const pdfFontRequired = (root, k, characters) => {
    // A writer that only reported a substitution does not say which characters; the message then shows an ellipsis.
    const shown = !characters.length ? '…' : characters.slice(0, 8).map(character => '\u201c' + character + '\u201d').join(', ') + (characters.length > 8 ? ', \u2026' : '');
    const message = k.uiText(root, 'PdfFontRequired', 'PDF export needs a font for {characters}. Add the PDF font to this page.', { characters: shown });
    const error = new Error(message);
    error.code = 'PDF_FONT_REQUIRED'; error.characters = characters;
    return error;
  };
  // The reader sees why nothing downloaded; the notice goes with the next export or after a while.
  const showExportNotice = (root, message) => {
    root.querySelector(':scope > .cfx-export-notice')?.remove();
    if (!message) return;
    const notice = root.ownerDocument.createElement('div');
    notice.className = 'cfx-export-notice'; notice.setAttribute('role', 'alert'); notice.textContent = message;
    root.appendChild(notice);
    root.ownerDocument.defaultView?.setTimeout(() => notice.remove(), 12000);
  };
  // A workbook row represents one numeric value per observation.
  const scalarKinds = new Set('line stepline area steparea stackedarea scatter bar horizontalbar lollipop slope trendline pie donut funnel pyramid'.split(' '));
  const officeNodes = (root, k) => {
    const nodes = targetNodes(root, k).filter(node => k.renderedTargetKind(node) !== 'annotation');
    return nodes.some(({ dataset: data }) => finite(data.cfxValue ?? data.cfxY))
      && nodes.every(({ dataset: data }) => scalarKinds.has((data.cfxKind || '').toLowerCase()) && !finite(data.cfxColorValue)) ? nodes : null;
  };
  const chartCapture = (root, k, nodes, markup) => {
    const entries = nodes ? targetRows(k, nodes).filter(({ row }) => Number.isFinite(row.value)) : [];
    const kind = entries.length && entries.every(({ row }) => typeof row.x === 'string') ? 'date'
      : !k.hasCategoryBindings(root) && entries.length && entries.every(({ row }) => Number.isFinite(row.x)) ? 'number' : 'category';
    const series = new Map();
    for (const { node, row } of entries) {
      const id = row.seriesKey || row.seriesIndex || row.series || '', data = node.dataset;
      if (!series.has(id)) series.set(id, { id, name: row.series || id || 'Value', points: [] });
      const shownX = data.cfxXLabel ?? data.cfxFormattedX;
      const caption = data.cfxFormattedValue ?? data.cfxFullLabel;
      const category = row.categoryPath?.join(' / ') ?? row.category;
      const point = { x: kind === 'category' ? category : row.x, y: row.value };
      if (kind !== 'category' && shownX !== undefined) point.xCaption = shownX;
      if (caption !== undefined) point.caption = caption;
      series.get(id).points.push(point);
    }
    const svg = root.querySelector('.cfx-stage svg'), title = root.getAttribute('aria-label') || svg?.querySelector(':scope > title')?.textContent;
    const description = svg?.querySelector(':scope > desc')?.textContent?.trim();
    return { version: 1, title, description, x: { kind }, y: { title: root.dataset.cfxLabelValue },
      series: [...series.values()], svg: markup || undefined };
  };
  const exportOffice = async (root, k, format) => {
    const write = officeWriter();
    if (!write) return false;
    let active = true;
    const release = k.ownChartWork(root, () => { active = false; });
    // OfficeIMO reports lossy output (for example TEXT_SUBSTITUTED) once per code; hosts hear it as cfxexportwarning.
    const diagnostics = [], onDiagnostic = diagnostic => { diagnostics.push({ ...diagnostic }); };
    try {
      if (!active || !root.isConnected) return false;
      const nodes = format === 'xlsx' && officeNodes(root, k);
      const markup = format === 'pdf' && k.serializeSvg(root);
      if (!nodes && !markup) return false;
      const capture = chartCapture(root, k, nodes, markup);
      if (format === 'xlsx' && !capture.series.length) return false;
      showExportNotice(root, null);
      const fonts = format === 'pdf' ? await pdfFonts(root, diagnostics) : null;
      const missing = format === 'pdf' ? await missingPdfGlyphs(root, capture, fonts) : [];
      if (!active || !root.isConnected) return false;
      if (missing.length) throw pdfFontRequired(root, k, missing);
      const blob = await write(capture, format, { onDiagnostic, ...(fonts ? { pdf: { fonts } } : {}) });
      if (!active || !root.isConnected) return false;
      // A writer without preflight still reports what it replaced; such a PDF is never saved.
      if (format === 'pdf' && diagnostics.some(item => item.code === 'TEXT_SUBSTITUTED')) throw pdfFontRequired(root, k, []);
      k.downloadBlob(root, blob, format, format);
      if (diagnostics.length) k.emitHostEvent(root, 'cfxexportwarning', { format, action: 'download', diagnostics });
      return true;
    } catch (error) {
      if (active && root.isConnected) {
        const message = String(error?.message || error);
        if (error?.code === 'PDF_FONT_REQUIRED') showExportNotice(root, message);
        k.emitHostEvent(root, 'cfxexporterror', { format, action: 'download', message, diagnostics,
          ...(error?.code ? { code: error.code, characters: error.characters } : {}) });
      }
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
  const copy = async (root, k, format) => {
    const value = text(root, k, format);
    try {
      if (navigator.clipboard?.writeText) await navigator.clipboard.writeText(value);
      else {
        const active = root.getRootNode().activeElement, input = document.createElement('textarea');
        input.value = value; input.style.cssText = 'position:fixed;left:-10000px;top:0';
        document.body.appendChild(input);
        try { input.select(); if (!document.execCommand('copy')) throw new Error('Clipboard copy is unavailable.'); }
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
    ]) : []), ...(canExport && officeWriter() ? [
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
    (tree instanceof ShadowRoot ? tree : root.ownerDocument.body).appendChild(menu);
    const bounds = menu.getBoundingClientRect(), gap = 8;
    menu.style.left = Math.max(gap, Math.min(x, view.innerWidth - bounds.width - gap)) + 'px';
    menu.style.top = Math.max(gap, Math.min(y, view.innerHeight - bounds.height - gap)) + 'px';
    menu.style.visibility = '';
    // A portal snapshots its island's roles. Dismiss it when that island changes.
    const theme = new view.MutationObserver(() => closeMenu(root, true));
    for (let owner = root; owner; owner = owner.assignedSlot || owner.parentElement || owner.getRootNode().host)
      theme.observe(owner, { attributes: true, attributeFilter: ['class', 'style', 'data-theme', 'data-hfx-theme', 'data-hfx-style'] });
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
