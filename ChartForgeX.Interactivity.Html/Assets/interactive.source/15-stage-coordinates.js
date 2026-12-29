

  const stageProjection = stage => {
    const rect = stage.getBoundingClientRect();
    return { rect, scaleX: rect.width / stage.offsetWidth || 1, scaleY: rect.height / stage.offsetHeight || 1 };
  };
  const stagePoint = (stage, point, bounded = false) => {
    const { rect, scaleX, scaleY } = stageProjection(stage);
    const x = (point.x - rect.left) / scaleX - stage.clientLeft + stage.scrollLeft;
    const y = (point.y - rect.top) / scaleY - stage.clientTop + stage.scrollTop;
    return bounded ? {
      x: clamp(x, stage.scrollLeft, stage.scrollLeft + stage.clientWidth),
      y: clamp(y, stage.scrollTop, stage.scrollTop + stage.clientHeight)
    } : { x, y };
  };
  const stagePointer = (stage, event, bounded = false) => stagePoint(stage, { x: event.clientX, y: event.clientY }, bounded);


  const visibleCartesianPlot = (root, stage, plot = root._cfxCartesianPlot) => {
    const svg = stage.querySelector('svg');
    if (!plot || !svg || stage.clientWidth <= 0 || stage.clientHeight <= 0) return null;
    const matrix = svgScreenMatrix(svg);

    if (!matrix || matrix.is2D === false || matrix.b !== 0 || matrix.c !== 0 || matrix.a <= 0 || matrix.d <= 0) return null;
    const corners = [[plot.x, plot.y], [plot.x + plot.width, plot.y],
      [plot.x, plot.y + plot.height], [plot.x + plot.width, plot.y + plot.height]]
      .map(([x, y]) => stagePoint(stage, new DOMPoint(x, y).matrixTransform(matrix)));
    if (!corners.every(point => Number.isFinite(point.x) && Number.isFinite(point.y))) return null;
    const left = Math.max(stage.scrollLeft, Math.min(...corners.map(point => point.x)));
    const top = Math.max(stage.scrollTop, Math.min(...corners.map(point => point.y)));
    const right = Math.min(stage.scrollLeft + stage.clientWidth, Math.max(...corners.map(point => point.x)));
    const bottom = Math.min(stage.scrollTop + stage.clientHeight, Math.max(...corners.map(point => point.y)));
    const precision = svgCoordinatePrecision(matrix), { scaleX, scaleY } = stageProjection(stage);
    return right > left && bottom > top ? { left, top, width: right - left, height: bottom - top,
      precisionX: precision.x / scaleX, precisionY: precision.y / scaleY } : null;
  };


  const bindStageLayout = (root, stage, crosshair) => {
    bindResponsiveReadout(root);
    if (!stage || !hasFeature(root, 'Crosshair') && !hasFeature(root, 'KeyboardNavigation')) return;
    // The first resize notification records the size, so binding reads no layout after the readout's card writes.
    let width, height;
    let frame = 0;
    let observer;
    const hideGuide = () => hideCrosshair(root, crosshair);

    const finishViewport = event => {
      if (event.target === stage.querySelector('svg') && event.propertyName === 'transform') hideGuide();
    };
    const queueRefresh = () => {
      if (chartLifetimes.get(root)?.disposed !== false) return;
      if (frame) cancelAnimationFrame(frame);
      frame = requestAnimationFrame(() => {
        frame = 0;
        if (!root.isConnected) {
          if (observer) observer.disconnect();
          window.removeEventListener('resize', queueRefresh);
          stage.removeEventListener('scroll', hideGuide);
          stage.removeEventListener('transitionend', finishViewport);
          stage.removeEventListener('transitioncancel', finishViewport);
          return;
        }
        const resized = width !== stage.clientWidth || height !== stage.clientHeight;
        width = stage.clientWidth;
        height = stage.clientHeight;
        refreshKeyboardNavigation(root);
        if (resized) resetCrosshair(root);
      });
    };
    listenChart(root, stage, 'scroll', hideGuide, { passive: true });
    listenChart(root, stage, 'transitionend', finishViewport);
    listenChart(root, stage, 'transitioncancel', finishViewport);
    listenChart(root, window, 'resize', queueRefresh);
    if (typeof ResizeObserver !== 'undefined') {
      // The first notification repeats the size read at binding; only a change can move keyboard targets.
      observer = new ResizeObserver(() => {
        if (width === undefined) { width = stage.clientWidth; height = stage.clientHeight; } else if (width !== stage.clientWidth || height !== stage.clientHeight) queueRefresh();
      });
      observer.observe(stage);
    }
    ownChartWork(root, () => { if (frame) cancelAnimationFrame(frame); observer?.disconnect(); });
  };
