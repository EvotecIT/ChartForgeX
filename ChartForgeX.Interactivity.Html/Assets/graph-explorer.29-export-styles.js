  const applyGraphExportStyles = (root, svg, clone) => {
    // The standalone SVG no longer inherits typography from its HTML host.
    const inherited = root.ownerDocument.defaultView?.getComputedStyle(svg);
    ['font-family', 'font-size', 'font-weight', 'font-style', 'color'].forEach(property => {
      const value = inherited?.getPropertyValue(property);
      if (value) clone.style.setProperty(property, value);
    });
    const styleSource = root.ownerDocument.querySelector('style[data-cfx-graph-assets="true"]')
      || Array.from(root.ownerDocument.querySelectorAll('style')).find(style => (style.textContent || '').includes('.cfx-graph-explorer'));
    // A page split into files carries the graph rules in its own stylesheet.
    const dedicatedStyle = root.ownerDocument.querySelector('link[data-cfx-graph-assets="true"]');
    const externalStyles = dedicatedStyle ? [dedicatedStyle]
      : Array.from(root.ownerDocument.querySelectorAll('link[data-cfx-external-styles="true"]'));
    let exportCss = styleSource?.textContent || '';
    let unreadableStyles = false;
    if (!exportCss) {
      for (const link of externalStyles) {
        try {
          if (link.sheet) exportCss += Array.from(link.sheet.cssRules, rule => rule.cssText).join('\n') + '\n';
        } catch {
          unreadableStyles = true;
        }
      }
    }
    if (externalStyles.length && (!exportCss || unreadableStyles)) materializeGraphExportStyles(root, svg, clone);
    if (exportCss) {
      const style = root.ownerDocument.createElementNS('http:' + '//www.w3.org/2000/svg', 'style');
      style.setAttribute('data-cfx-export-style', 'true');
      style.textContent = exportCss;
      const defs = clone.querySelector('defs');
      if (defs) defs.insertBefore(style, defs.firstChild);
      else clone.insertBefore(style, clone.firstChild);
    }
  };

  // Measure a temporary copy in the graph stage while the export itself stays detached.
  const materializeGraphExportStyles = (root, svg, clone) => {
    const stage = svg.parentNode;
    const properties = ['fill', 'fill-opacity', 'stroke', 'stroke-opacity', 'stroke-width',
      'stroke-dasharray', 'stroke-linecap', 'stroke-linejoin', 'clip-path', 'filter', 'opacity', 'display',
      'visibility', 'font-family', 'font-size', 'font-weight', 'font-style', 'color',
      'text-anchor', 'dominant-baseline', 'paint-order', 'vector-effect', 'marker-start',
      'marker-mid', 'marker-end'];
    clone.style.display = 'block';
    clone.style.opacity = '1';
    const probe = clone.cloneNode(true);
    const targets = [clone, ...clone.querySelectorAll('*')];
    probe.style.position = 'absolute';
    probe.style.left = '-100000px';
    probe.style.top = '0';
    stage.appendChild(probe);
    try {
      [probe, ...probe.querySelectorAll('*')].forEach((element, index) => {
        if (element.localName === 'style') return;
        const computed = root.ownerDocument.defaultView?.getComputedStyle(element);
        if (!computed) return;
        properties.forEach(property => {
          if (element === probe && (property === 'opacity' || property === 'display')) return;
          const value = computed.getPropertyValue(property);
          if (value) targets[index].style.setProperty(property, value);
        });
      });
    } finally {
      probe.remove();
    }
  };
