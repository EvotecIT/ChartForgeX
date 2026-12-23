// ChartForgeX PDF feature, loaded only when a reader exports a PDF on a page with shared assets.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry.pdf) return;
  const urlFaces = new Map();
  const hostFaces = new WeakMap();
  const sameBytes = (a, b) => a.length === b.length && a.every((value, index) => value === b[index]);
  // Each export can stop waiting independently. A canceled or failed load can be retried.
  const loadFace = async (cache, key, bytes, prepare, signal) => {
    signal.throwIfAborted();
    const forget = face => { if (cache.get(key) === face) cache.delete(key); };
    let face = cache.get(key);
    if (!face || (bytes && !sameBytes(face.bytes, bytes))) {
      const created = face = { bytes: bytes?.slice(), work: new AbortController(), waiting: 0, ready: false };
      cache.set(key, face);
      face.font = Promise.resolve().then(async () => {
        const signal = created.work.signal;
        signal.throwIfAborted();
        const font = await prepare(created.bytes, signal);
        created.ready = true;
        return font;
      });
      face.font.catch(() => forget(created));
    }
    face.waiting++;
    let abort;
    try {
      return await new Promise((resolve, reject) => {
        abort = () => reject(signal.reason);
        signal.addEventListener('abort', abort, { once: true });
        face.font.then(resolve, reject);
      });
    } finally {
      signal.removeEventListener('abort', abort);
      if (!--face.waiting && !face.ready) { forget(face); face.work.abort(); }
    }
  };
  const loadPdfFont = (office, url, root, signal) => {
    const href = new URL(url, root.ownerDocument.baseURI).href;
    return loadFace(urlFaces, href, null, async (_, signal) => {
      const response = await fetch(href, { credentials: 'same-origin', signal });
      if (!response.ok) throw new Error('HTTP ' + response.status);
      return new office.PdfFont(new Uint8Array(await response.arrayBuffer()));
    }, signal);
  };
  const hostPdfFont = (office, source, view, signal) => {
    if (source instanceof office.PdfFont) return source;
    const loader = typeof source === 'function' ? source : null;
    const bytes = loader ? null : view(typeof source.toBytes === 'function' ? source.toBytes() : source);
    if (!loader && !bytes) throw new TypeError('A PDF font face must provide TrueType bytes.');
    return loadFace(hostFaces, source, bytes, async (bytes, signal) =>
      office.PdfFont.create(loader ? view(await loader({ signal })) : bytes, { signal }), signal);
  };
  const pdfFontUrls = root => {
    const family = root.closest('[data-cfx-pdf-font]');
    const boldOwner = root.closest('[data-cfx-pdf-font-bold]');
    let regular = family?.dataset.cfxPdfFont?.trim();
    // A nearer regular override starts its own family. A chart can still add bold to an enclosing family.
    let bold = family?.contains(boldOwner) ? boldOwner.dataset.cfxPdfFontBold?.trim() : null;
    if (!family && !boldOwner) {
      const adapter = Array.from(root.ownerDocument.scripts).find(({ src }) =>
        /^(?:https?|file):[^?#]*\/officeimo-chartforgex-adapter\.[^/?#]+\.js(?:[?#]|$)/.test(src));
      if (adapter) {
        regular = new URL('cfx-default-regular.ttf', adapter.src).href;
        bold = new URL('cfx-default-bold.ttf', adapter.src).href;
      }
    }
    return regular ? { regular, bold } : null;
  };
  const pdfFonts = async (root, k, diagnostics, signal) => {
    const office = globalThis.OfficeIMO, host = k.pdfFonts(root), source = host || pdfFontUrls(root);
    if (!source) return null;
    if (typeof office?.PdfFont !== 'function' || typeof office.preflightPdfText !== 'function') {
      diagnostics.push({ code: 'PDF_FONT_UNSUPPORTED', ...(host ? {} : { url: source.regular }) });
      return null;
    }
    if (signal.aborted) return null;
    const family = new AbortController();
    const cancel = () => family.abort();
    signal.addEventListener('abort', cancel, { once: true });
    const load = async face => {
      try {
        return await (host ? hostPdfFont(office, source[face], k.pdfFontByteView, family.signal)
          : loadPdfFont(office, source[face], root, family.signal));
      } catch (error) {
        if (!family.signal.aborted) diagnostics.push({ code: 'PDF_FONT_UNAVAILABLE',
          ...(host ? { face } : { url: source[face] }), message: String(error?.message || error) });
        throw error;
      }
    };
    try {
      const [regular, bold] = await Promise.all([load('regular'), source.bold ? load('bold') : null]);
      return { regular, ...(bold ? { bold } : {}) };
    } catch {
      return null;
    } finally {
      cancel();
      signal.removeEventListener('abort', cancel);
    }
  };
  const pdfFontUnavailable = (root, k) => {
    const error = new Error(k.uiText(root, 'PdfFontUnavailable',
      'PDF export could not load its font. Serve the PDF font files over HTTP or specify another font.'));
    error.code = 'PDF_FONT_UNAVAILABLE';
    return error;
  };
  const pdfFontRequired = (root, k, characters) => {
    // A writer that only reported a substitution does not say which characters; the message then shows an ellipsis.
    const shown = !characters.length ? '…' : characters.slice(0, 8).map(character => '\u201c' + character + '\u201d').join(', ') + (characters.length > 8 ? ', \u2026' : '');
    const message = k.uiText(root, 'PdfFontRequired', 'PDF export needs a font for {characters}. Choose a PDF font that covers this text.', { characters: shown });
    const error = new Error(message);
    error.code = 'PDF_FONT_REQUIRED'; error.characters = characters;
    return error;
  };
  // The reader sees why nothing downloaded; the notice goes with the next PDF export or after a while.
  const showExportNotice = (root, message) => {
    root.querySelector(':scope > .cfx-export-notice')?.remove();
    if (!message) return;
    const notice = root.ownerDocument.createElement('div');
    notice.className = 'cfx-export-notice'; notice.setAttribute('role', 'alert'); notice.textContent = message;
    root.appendChild(notice);
    root.ownerDocument.defaultView?.setTimeout(() => notice.remove(), 12000);
  };
  const prepare = (source, copy) => {
    // OfficeIMO's drawing already clips to the outer SVG viewport. Keep any real crop or plot clip.
    if (copy.style.clipPath === 'inset(0px)') copy.style.setProperty('clip-path', 'none');
    const clips = copy.querySelectorAll('clipPath, clipPath > rect');
    source.querySelectorAll('clipPath, clipPath > rect').forEach((node, index) => {
      const style = node.ownerDocument.defaultView.getComputedStyle(node);
      for (const property of ['transform', 'transform-origin', 'transform-box'])
        clips[index].style.setProperty(property, style.getPropertyValue(property));
      if (node.localName === 'rect') for (const property of ['x', 'y', 'width', 'height', 'rx', 'ry'])
        clips[index].style.setProperty(property, style.getPropertyValue(property));
    });
    // Contours carry the original text and baseline so the selected PDF family can draw them as text.
    for (const ink of copy.querySelectorAll('[data-cfx-ink-line][data-cfx-pdf-x]')) {
      const text = copy.ownerDocument.createElementNS(copy.namespaceURI, 'text');
      text.setAttribute('x', ink.dataset.cfxPdfX);
      text.setAttribute('y', ink.dataset.cfxPdfY);
      text.setAttributeNS('http://www.w3.org/XML/1998/namespace', 'xml:space', 'preserve');
      text.style.cssText = ink.style.cssText;
      text.textContent = ink.dataset.cfxInkLine;
      ink.replaceWith(text);
    }
    // Raster-backed text has a hidden copy with the original content and baselines.
    copy.querySelectorAll('[data-cfx-pdf-raster-text]').forEach(text => {
      text.parentElement.querySelector('[data-cfx-native-raster-text-ink]')?.remove();
      text.removeAttribute('display');
      text.style.removeProperty('display');
    });
    // The PDF draws labels in its own font, so the page font's name, digit style and fitted widths no longer apply.
    copy.querySelectorAll('text, tspan').forEach(text => {
      text.style.cssText += ';font-family:sans-serif;font-variant-numeric:normal';
      text.removeAttribute('textLength');
    });
  };
  const missingPdfGlyphs = (capture, svg, fonts) => {
    const preflight = globalThis.OfficeIMO?.preflightPdfText;
    const missing = new Set();
    const check = (text, bold = false) => {
      if (!text) return;
      const supported = value => preflight(value, { fonts, bold }).supported;
      if (!supported(text))
        for (const character of new Set(text)) if (!supported(character)) missing.add(character);
    };
    check(capture.title, true);
    check(capture.description);
    for (const node of svg.querySelectorAll('text')) {
      if (node.style.visibility === 'hidden' || node.style.visibility === 'collapse') continue;
      let visible = true;
      for (let ancestor = node; ancestor; ancestor = ancestor.parentElement) {
        if (ancestor.localName === 'defs' || ancestor.style.display === 'none' || ancestor.style.opacity === '0') {
          visible = false;
          break;
        }
      }
      if (!visible) continue;
      const { fontWeight, fontStyle } = node.style;
      const bold = !/italic|oblique/.test(fontStyle) && (fontWeight === 'bold' || fontWeight === 'bolder' || Number(fontWeight) >= 600);
      check(node.textContent, bold);
    }
    return [...missing];
  };
  const writePdf = async (root, k, write, capture, svg, diagnostics, onDiagnostic, active, signal) => {
    showExportNotice(root, null);
    try {
      const subtitle = root.querySelector('.cfx-responsive-heading[data-cfx-shown] .cfx-responsive-heading__subtitle')?.textContent;
      if (subtitle) capture.description = [subtitle, capture.description].filter(Boolean).join('\n');
      const fonts = await pdfFonts(root, k, diagnostics, signal);
      if (!active()) return null;
      if (!fonts) throw pdfFontUnavailable(root, k);
      const missing = missingPdfGlyphs(capture, svg, fonts);
      if (missing.length) throw pdfFontRequired(root, k, missing);
      const blob = await write(capture, 'pdf', { onDiagnostic, pdf: { fonts } });
      if (diagnostics.some(item => item.code === 'TEXT_SUBSTITUTED')) throw pdfFontRequired(root, k, []);
      return blob;
    } catch (error) {
      if (active() && (error?.code === 'PDF_FONT_REQUIRED' || error?.code === 'PDF_FONT_UNAVAILABLE')) showExportNotice(root, error.message);
      throw error;
    }
  };
  registry.pdf = Object.freeze({ prepare, writePdf });
})();
