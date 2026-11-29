

  const withPersistentExportPaint = (root, svg, read) => {
    const transientClasses = ['cfx-hovered', 'cfx-hover-related', 'cfx-hover-column', 'cfx-hover-series', 'cfx-hover-dim-unit', 'cfx-trail', 'cfx-crosshair-covered'];
    const classes = Array.from(svg.querySelectorAll('[class]')).map(node => [node, node.getAttribute('class')]);
    const attributes = ['data-cfx-hovering', 'data-cfx-hover-mode', 'data-cfx-hover-unit', 'data-cfx-hover-continuous', 'data-cfx-flow-hover',
      'data-cfx-hover-point-dim', 'data-cfx-hover-series-dim', 'data-cfx-hover-root-branch', 'data-cfx-hover-fade',
      'data-cfx-hover-series-unit', 'data-cfx-hover-point-unit', 'data-cfx-export-probe'];
    const rootState = attributes.map(name => [name, root.getAttribute(name)]);
    const probe = root.getAttribute('data-cfx-export-probe');
    try {
      // A node left with no class exports without the attribute, so equal drawings export equal bytes; the restore below
      // puts every original class attribute back.
      for (const [node] of classes) { node.classList.remove(...transientClasses); if (!node.classList.length) node.removeAttribute('class'); }
      for (const name of attributes) root.removeAttribute(name);
      root.setAttribute('data-cfx-export-probe', '');
      return read();
    } finally {
      for (const [node, value] of classes) node.setAttribute('class', value);
      for (const [name, value] of rootState) {
        if (name === 'data-cfx-export-probe') continue;
        if (value === null) root.removeAttribute(name); else root.setAttribute(name, value);
      }
      svg.getBoundingClientRect();
      if (probe === null) root.removeAttribute('data-cfx-export-probe'); else root.setAttribute('data-cfx-export-probe', probe);
    }
  };
  const serializeSvg = (root, png = false, preparePdf) => {
    settleChartUpdateMotion(root);
    const svg = root._cfxStandaloneHierarchy?.overlay || root.querySelector('.cfx-stage svg');
    if (!svg) return null;
    settleChartLoadMotion(root);
    // A host can select and export before the marker observer runs.
    svg.querySelectorAll('.cfx-selected,.cfx-highlighted').forEach(materializePointMarker);
    return withPersistentExportPaint(root, svg, () => {
      const copy = svg.cloneNode(true);
      const schedule = chartFeature('schedule');
      const prepare = () => {
        window[Symbol.for('ChartForgeX.nativeTextExport')].prepare(svg, copy, png, !!preparePdf);
        preparePdf?.(svg, copy);
      };
      if (schedule) schedule.withVisibleRows(svg, prepare); else prepare();
      // Downloaded geometry depends on persistent state, without circles left by previous hovers.
      copy.querySelectorAll('.cfx-lazy-marker').forEach(node => {
        if (node.parentElement.matches('.cfx-selected,.cfx-highlighted')) node.classList.remove('cfx-lazy-marker');
        else node.remove();
      });
      copy.querySelectorAll('[data-cfx-highlight-paint]').forEach(node => node.style.removeProperty('--cfx-highlight-opacity'));
      for (const target of [copy, ...copy.querySelectorAll('*')])
        for (const attribute of ['tabindex', 'data-cfx-keyboard-component', 'data-cfx-trail-index', 'data-cfx-highlight-state'])
          target.removeAttribute(attribute);
      copy.style.removeProperty('transform'); copy.style.removeProperty('transition');
      // Collapsed lane groups export expanded, so a saved drawing lists every lane.
      schedule?.expand(copy);
      copy.querySelectorAll('[data-cfx-browser-hit-area],[data-cfx-highlight-outline],[data-cfx-keyboard-focus-outline],[data-cfx-annotation-editor],[data-cfx-replaced-axis],[data-cfx-window-label-hidden],[data-cfx-window-point-hidden]').forEach(node => node.remove());
      // Browser-drawn axis captions stand in for the removed native ones, so each keeps the native caption role.
      copy.querySelectorAll('[data-cfx-browser-axis][data-cfx-caption-role]').forEach(layer => {
        for (const text of [...layer.children]) {
          const group = document.createElementNS(copy.namespaceURI, 'g');
          group.setAttribute('data-cfx-role', layer.dataset.cfxCaptionRole); text.replaceWith(group); group.appendChild(text);
        }
        layer.removeAttribute('data-cfx-caption-role');
      });
      return { svg: copy, data: new XMLSerializer().serializeToString(copy) };
    });
  };
  const downloadBlob = (root, blob, extension, format) => {
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = (root.dataset.cfxChartId || 'chart') + '.' + extension;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
    emitHostEvent(root, 'cfxexport', { format });
  };
  const svgSize = (svg) => {
    const viewBox = svg.viewBox && svg.viewBox.baseVal ? svg.viewBox.baseVal : null;
    const rect = svg.getBoundingClientRect ? svg.getBoundingClientRect() : { width: 0, height: 0 };
    const width = Math.max(1, Math.round((viewBox && viewBox.width) || (svg.width && svg.width.baseVal ? svg.width.baseVal.value : 0) || rect.width || 800));
    const height = Math.max(1, Math.round((viewBox && viewBox.height) || (svg.height && svg.height.baseVal ? svg.height.baseVal.value : 0) || rect.height || 450));
    return { width, height };
  };
  const exportSvg = (root) => {
    if (!hasFeature(root, 'Export')) return;
    const serialized = serializeSvg(root);
    if (!serialized) return;
    downloadBlob(root, new Blob([serialized.data], { type: 'image/svg+xml;charset=utf-8' }), 'svg', 'svg');
  };
  const exportPng = (root) => {
    if (!hasFeature(root, 'Export')) return;
    const serialized = serializeSvg(root, true);
    if (!serialized) return;
    const sourceUrl = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(serialized.data);
    const image = new Image();
    let canceled = false;
    const release = ownChartWork(root, () => {
      canceled = true; image.onload = null; image.onerror = null; image.src = '';
    });
    image.onload = () => {
      if (canceled) return;
      const size = svgSize(serialized.svg);
      const scale = Math.max(1, Math.ceil(window.devicePixelRatio || 1));
      const canvas = document.createElement('canvas');
      canvas.width = size.width * scale;
      canvas.height = size.height * scale;
      const context = canvas.getContext('2d');
      if (!context) {
        release();
        return;
      }
      context.setTransform(scale, 0, 0, scale, 0, 0);
      context.clearRect(0, 0, size.width, size.height);
      context.drawImage(image, 0, 0, size.width, size.height);
      canvas.toBlob((blob) => {
        if (canceled) return;
        release();
        if (blob && root.isConnected) downloadBlob(root, blob, 'png', 'png');
      }, 'image/png');
    };
    image.onerror = release;
    image.src = sourceUrl;
  };
