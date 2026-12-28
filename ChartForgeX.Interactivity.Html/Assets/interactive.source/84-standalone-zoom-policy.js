  // Saved reports re-project these Cartesian families from the scene's data projection: linear,
  // logarithmic or symmetric-logarithmic axes, an automatic calendar X axis (UTC or a captured display
  // zone, invariant or captured culture captions), and vertical or horizontal charts with up to two value axes.
  // Stacked bars and aligned stacked areas restack on legend toggles; waterfall steps carry their captured running totals.
  const standaloneAxisNames = ['x', 'y', 'secondaryX', 'secondaryY'];
  const standaloneReprojectedKinds = ['line', 'stepline', 'area', 'steparea', 'stackedarea', 'bar', 'horizontalbar', 'scatter', 'bubble',
    'candlestick', 'ohlc', 'rangeband', 'rangearea', 'boxplot', 'errorbar', 'waterfall', 'lollipop', 'dumbbell', 'rangebar'];
  const standaloneReprojects = (metadata, svg) => {
    const projection = metadata.dataProjection, horizontal = metadata.orientation === 'horizontal';
    const axes = standaloneAxisNames.filter(name => metadata[name + 'Projection'] || projection?.[name]);
    const axis = name => metadata[name + 'Projection'] || projection[name], scale = name => axis(name).scale;
    // A horizontal chart's second value axis runs along the top (secondaryX); a vertical chart's along the right.
    return !!projection && !!(projection.x || metadata.xProjection) && !!(projection.y || metadata.yProjection)
      && !(horizontal ? metadata.secondaryYProjection : metadata.secondaryXProjection)
      && axes.every(name => axis(name).ticks !== 'static' && (['linear', 'logarithmic', 'symmetriclogarithmic'].includes(scale(name))
        || scale(name) === 'time' && name === 'x' && !horizontal && standaloneTimeCaptured(projection.x)))
      && !!metadata.series?.length && metadata.series.every(row => standaloneReprojectedKinds.includes(row.kind))
      && standaloneStacksAligned(metadata, svg);
  };
  // A saved report zooms only what it can re-project with native-consistent ticks. Matrices, maps,
  // polar, hierarchy, flow and diagram scenes, and Cartesian charts outside the families above
  // (axes with breaks, formatted, zoned, session or spaced time axes, calendar tick steps or tick policies on time axes, alternating grid bands,
  // symmetric-logarithmic axes, a secondary X axis,
  // stacked areas whose members miss each other's X, lollipop, dumbbell, range-bar and
  // timeline marks) have no window it can redraw faithfully. Scaling their whole drawing would only
  // enlarge text, so zoom and pan decline for them; a connected .NET host re-prepares every family natively instead.
  const standaloneZoomDeclined = root => {
    if (!hasFeature(root, 'Zoom') || nativePreparationBinding(root, 'viewport') || standaloneViewport(root)) return false;
    return !standaloneReprojects(capturedCartesianMetadata(root), root.querySelector('.cfx-stage svg'));
  };
  const syncStandaloneZoomDecline = root => {
    const declined = standaloneZoomDeclined(root), reason = uiText(root, 'ZoomUnavailable', 'Zoom is not available for this chart type');
    if (declined) root.dataset.cfxZoomDeclined = 'true'; else root.removeAttribute('data-cfx-zoom-declined');
    root.querySelectorAll('[data-cfx-zoom],[data-cfx-mode-button="pan"]').forEach(button => {
      if (declined) {
        if (button.dataset.cfxDeclinedTitle === undefined) button.dataset.cfxDeclinedTitle = button.getAttribute('title') || '';
        button.disabled = true; button.title = reason; button.setAttribute('aria-description', reason);
      } else if (button.dataset.cfxDeclinedTitle !== undefined) {
        button.title = button.dataset.cfxDeclinedTitle; button.removeAttribute('aria-description');
        delete button.dataset.cfxDeclinedTitle; button.disabled = false;
      }
    });
    if (declined && root.dataset.cfxMode === 'pan') applyMode(root, '');
    return declined;
  };
