  // Reference lines and bands carry raw axis values in the native SVG. Pixel
  // geometry alone loses the source endpoints of bands already clipped at export.
  const captureStandaloneAnnotations = svg => Array.from(svg.querySelectorAll('[data-cfx-role="annotation"][data-cfx-value]')).flatMap(owner => {
    const axis = { HorizontalLine: 'y', HorizontalBand: 'y', VerticalLine: 'x', VerticalBand: 'x' }[owner.dataset.cfxKind];
    if (!axis) return [];
    const band = owner.dataset.cfxKind.endsWith('Band'), vertical = axis === 'y';
    const geometry = owner.querySelector(band ? 'rect[data-cfx-role="annotation-band"]' : 'path[data-cfx-role="annotation-line"]');
    if (!geometry) return [];
    const first = Number(owner.dataset.cfxValue), last = band ? Number(owner.dataset.cfxEndValue) : first;
    const keys = band ? vertical ? ['y', 'height'] : ['x', 'width'] : ['d'];
    const plate = owner.querySelector('[data-cfx-role="annotation-label-backplate"]');
    const leader = owner.querySelector('[data-cfx-role="annotation-label-leader"]');
    const captions = Array.from(owner.querySelectorAll(':is([data-cfx-role="annotation-label"],[data-cfx-role="annotation-label-backplate"])'))
      .map(node => ({ node, transform: node.getAttribute('transform') }));
    const display = owner.getAttribute('display'), attrs = keys.map(key => geometry.getAttribute(key));
    return [{ owner, geometry, band, vertical, axis: owner.dataset.cfxValueAxis === 'Secondary' ? 'secondaryY' : axis,
      first, last, plate, leader, leaderPath: leader?.getAttribute('d'), captions, display, keys, attrs, moved: false }];
  });
  const standaloneAnnotationAttribute = (node, name, value) => {
    if (value == null) { if (node.hasAttribute(name)) node.removeAttribute(name); }
    else if (node.getAttribute(name) !== String(value)) node.setAttribute(name, value);
  };
  const restoreStandaloneAnnotation = annotation => {
    if (!annotation.moved) return;
    annotation.moved = false;
    standaloneAnnotationAttribute(annotation.owner, 'display', annotation.display);
    annotation.keys.forEach((key, index) => standaloneAnnotationAttribute(annotation.geometry, key, annotation.attrs[index]));
    if (annotation.leader) standaloneAnnotationAttribute(annotation.leader, 'd', annotation.leaderPath);
    annotation.captions.forEach(({ node, transform }) => standaloneAnnotationAttribute(node, 'transform', transform));
  };
  const paintStandaloneAnnotations = (view, axisOf) => {
    const plot = view.source.dataProjection.plotBounds;
    for (const annotation of view.annotations) {
      const { owner, geometry, axis, first, last, band, vertical, plate, leader, captions, display, keys } = annotation;
      if (!view.windows[axis]) { restoreStandaloneAnnotation(annotation); continue; }
      const target = axisOf(axis), source = standaloneSourceAxis(view, axis);
      if (!target || !source) continue;
      annotation.moved = true;
      const low = Math.min(first, last), high = Math.max(first, last);
      const admitted = band ? high > target.minimum && low < target.maximum
        : first >= target.minimum && (target.maximumInclusive === false ? first < target.maximum : first <= target.maximum);
      standaloneAnnotationAttribute(owner, 'display', admitted ? display : 'none');
      if (!admitted) continue;
      const start = vertical ? plot.y : plot.x, end = start + (vertical ? plot.height : plot.width);
      const position = (projection, value) => clamp(standaloneCoordinate(projection, value, plot, vertical), start, end);
      const a = position(target, first), b = position(target, last);
      if (band) {
        standaloneAnnotationAttribute(geometry, keys[0], standaloneRound(Math.min(a, b)));
        standaloneAnnotationAttribute(geometry, keys[1], standaloneRound(Math.abs(b - a)));
      } else {
        const p = standaloneRound(a);
        const path = vertical ? `M${plot.x} ${p} L${plot.x + plot.width} ${p}` : `M${p} ${plot.y} L${p} ${plot.y + plot.height}`;
        standaloneAnnotationAttribute(geometry, 'd', path);
      }
      if (!plate) continue;
      // Move captions by the guide's travel, keeping their native size inside the plot's axis span.
      const plateStart = Number(plate.getAttribute(vertical ? 'y' : 'x'));
      const plateSize = Number(plate.getAttribute(vertical ? 'height' : 'width'));
      const delta = standaloneRound(clamp(a - position(source, first), Math.min(0, start - plateStart), Math.max(0, end - plateStart - plateSize)));
      captions.forEach(({ node, transform }) => standaloneAnnotationAttribute(node, 'transform', delta
        ? `translate(${vertical ? '0 ' + delta : delta + ' 0'})${transform ? ' ' + transform : ''}` : transform));
      if (leader) {
        // The label may stop at the edge before the guide does. Attach the leader to both.
        const left = Number(plate.getAttribute('x')), right = left + Number(plate.getAttribute('width'));
        const x = Math.min(plot.x + plot.width, (left + right) / 2), top = plateStart + delta;
        const path = `M${x} ${a} L${clamp(x, left, right)} ${clamp(a, top, top + plateSize)}`;
        standaloneAnnotationAttribute(leader, 'd', path);
      }
    }
  };
