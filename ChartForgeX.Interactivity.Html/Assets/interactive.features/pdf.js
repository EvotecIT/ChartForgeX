// ChartForgeX PDF feature, loaded only when a reader exports a PDF on a page with shared assets.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry.pdf) return;
  // PDF text outside Windows-1252 needs embedded TrueType fonts. A host names them with data-cfx-pdf-font (and
  // optionally data-cfx-pdf-font-bold) on the chart or an ancestor. Each URL is fetched once per page; a failed fetch
  // is reported and retried on the next download, which falls back to OfficeIMO's built-in font meanwhile.
  let pdfFontCache;
  const loadPdfFont = (office, url, root, diagnostics) => {
    const unavailable = error => {
      diagnostics.push({ code: 'PDF_FONT_UNAVAILABLE', url, message: String(error?.message || error) });
      return null;
    };
    let href;
    try { href = new URL(url, root.ownerDocument.baseURI).href; } catch (error) { return unavailable(error); }
    pdfFontCache ||= new Map();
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
    const office = globalThis.OfficeIMO;
    const regularUrl = root.closest('[data-cfx-pdf-font]')?.dataset.cfxPdfFont?.trim();
    const boldUrl = root.closest('[data-cfx-pdf-font-bold]')?.dataset.cfxPdfFontBold?.trim();
    if (!regularUrl) return null;
    if (typeof office?.PdfFont !== 'function') { diagnostics.push({ code: 'PDF_FONT_UNSUPPORTED', url: regularUrl }); return null; }
    const [regular, bold] = await Promise.all([loadPdfFont(office, regularUrl, root, diagnostics),
      boldUrl ? loadPdfFont(office, boldUrl, root, diagnostics) : null]);
    return regular ? { regular, ...(bold ? { bold } : {}) } : null;
  };
  const pdfFontRequired = (root, k, characters) => {
    // A writer that only reported a substitution does not say which characters; the message then shows an ellipsis.
    const shown = !characters.length ? '…' : characters.slice(0, 8).map(character => '\u201c' + character + '\u201d').join(', ') + (characters.length > 8 ? ', \u2026' : '');
    const message = k.uiText(root, 'PdfFontRequired', 'PDF export needs a font for {characters}. Add the PDF font to this page.', { characters: shown });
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
    const clipRects = copy.querySelectorAll('clipPath > rect');
    source.querySelectorAll('clipPath > rect').forEach((rect, index) => {
      const style = rect.ownerDocument.defaultView.getComputedStyle(rect);
      for (const property of ['x', 'y', 'width', 'height', 'rx', 'ry'])
        clipRects[index].style.setProperty(property, style.getPropertyValue(property));
    });
    // Raster-backed text has a hidden copy with the original content and baselines.
    copy.querySelectorAll('[data-cfx-pdf-raster-text]').forEach(text => {
      text.parentElement.querySelector('[data-cfx-native-raster-text-ink]')?.remove();
      text.removeAttribute('display');
      text.style.removeProperty('display');
    });
  };
  const missingPdfGlyphs = (capture, svg, fonts) => {
    const preflight = globalThis.OfficeIMO?.preflightPdfText;
    const missing = new Set();
    const check = (text, bold = false) => {
      if (!text) return;
      // The standard-font SVG adapter silently drops soft hyphens even though preflight accepts them.
      const supported = value => (fonts || value !== '\u00ad') && (!preflight || preflight(value, { fonts, bold }).supported);
      if ((!fonts && text.includes('\u00ad')) || !supported(text))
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
  const writePdf = async (root, k, write, capture, svg, diagnostics, onDiagnostic, active) => {
    showExportNotice(root, null);
    try {
      const subtitle = root.querySelector('.cfx-responsive-heading[data-cfx-shown] .cfx-responsive-heading__subtitle')?.textContent;
      if (subtitle) capture.description = [subtitle, capture.description].filter(Boolean).join('\n');
      const fonts = await pdfFonts(root, diagnostics);
      if (!active()) return null;
      const missing = missingPdfGlyphs(capture, svg, fonts);
      if (missing.length) throw pdfFontRequired(root, k, missing);
      const blob = await write(capture, 'pdf', { onDiagnostic, ...(fonts ? { pdf: { fonts } } : {}) });
      if (diagnostics.some(item => item.code === 'TEXT_SUBSTITUTED')) throw pdfFontRequired(root, k, []);
      return blob;
    } catch (error) {
      if (active() && error?.code === 'PDF_FONT_REQUIRED') showExportNotice(root, error.message);
      throw error;
    }
  };
  registry.pdf = Object.freeze({ prepare, writePdf });
})();
