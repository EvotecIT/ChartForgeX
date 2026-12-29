
  const cartesianAxisNames = Object.freeze(['x', 'y', 'secondaryX', 'secondaryY']);
  const nativePreparationAxes = (axes, names, defaults) => {
    const selected = axes === undefined ? defaults : axes;
    if (!Array.isArray(selected) || !selected.length || selected.length > names.length
      || selected.some(name => !names.includes(name)) || new Set(selected).size !== selected.length)
      throw new TypeError('Axes: nonempty distinct array of ' + names.join(', ') + '.');
    return Object.freeze([...selected]);
  };
  const nativeViewportAxes = (axes, defaults = ['x']) => nativePreparationAxes(axes, cartesianAxisNames, defaults);
  const capturedCartesianMetadata = root => {
    try { return JSON.parse(root.dataset.cfxPreparedChart); } catch { return {}; }
  };
  const chartAxisProjection = (root, name) => root._cfxStandaloneViewport && !nativePreparationBinding(root, 'viewport')
    ? standaloneAxis(root, name, true) : capturedCartesianMetadata(root)[name + 'Projection'] || null;
  const nativeProjectionWindow = (axis, scale = axis?.scale) => axis ? { minimum: axis.minimum, maximum: axis.maximum,
    ...(scale ? { scale } : {}), ...(axis.innerRadius !== undefined ? { innerRadius: axis.innerRadius, outerRadius: axis.outerRadius } : {}),
    ...(axis.maximumInclusive === false ? { maximumInclusive: false } : {}) } : null;
  const nativeAxisWindow = (root, name) => nativeProjectionWindow(chartAxisProjection(root, name));
  const nativeAxisChanged = axis => !!axis && (axis.minimum !== axis.fullMinimum || axis.maximum !== axis.fullMaximum || axis.maximumInclusive === false);
  const fullAxisWindow = axis => ({ minimum: axis.fullMinimum ?? axis.minimum, maximum: axis.fullMaximum ?? axis.maximum });
  const nativeYWindow = root => nativeAxisWindow(root, 'y');
  const nativeViewportChanged = root => cartesianAxisNames.some(name => nativeAxisChanged(chartAxisProjection(root, name)));
  const cartesianViewportConnected = root => {
    const binding = nativePreparationBinding(root, 'viewport');
    return binding?.legacy === false && binding.coordinateSystem !== 'polar';
  };
  const nativeViewportWindows = (root, connectedOnly = false) => ({ ...Object.fromEntries(
    (connectedOnly ? cartesianAxisNames.filter(name => chartAxisProjection(root, name)) : cartesianAxisNames).map(name => [name, nativeAxisWindow(root, name)])),
    ...(capturedCartesianMetadata(root).valueDomain ? { valueDomain: capturedCartesianMetadata(root).valueDomain } : {}) });
  // A prepared section names the value axes it fitted to the data, and a saved page marks the windows a legend change fitted.
  const fittedAxis = (root, name) => {
    const view = standaloneViewport(root), window = view && (view.motionTarget || view.windows)[name];
    return window ? !!window.fitted : preparedFit(root, name) || movedFits(root).includes(name);
  };
  const preparedFit = (root, name) => (capturedCartesianMetadata(root).fittedAxes || []).includes(name);
  // A pan asks the host for explicit windows, so its reply no longer names the axes that were fitted before they moved.
  const movedFits = root => root._cfxMovedFits || [];
  const valueAxis = (root, name) => !!root._cfxDataProjection?.horizontal === name.toLowerCase().endsWith('x');
  // What a linked chart needs to know about each axis: its full domain, whether it carries values, and whether the
  // reader set its window. A fitted window is not the reader's, nor is the one a saved page was drawn with.
  const linkedAxes = root => {
    const view = standaloneViewport(root);
    return Object.fromEntries(cartesianAxisNames.map(name => [name, chartAxisProjection(root, name)]).filter(([, axis]) => axis).map(([name, axis]) => {
      const set = (view ? !!(view.motionTarget || view.windows)[name] : nativeAxisChanged(axis)) && !fittedAxis(root, name);
      return [name, { ...fullAxisWindow(axis), scale: axis.scale, value: valueAxis(root, name), set }];
    }));
  };
  // Windows to replay later. A value window fitted to the data says so, and stays fitted when it returns.
  const capturedViewportWindows = root => {
    const windows = nativeViewportWindows(root, true);
    for (const name of cartesianAxisNames) if (fittedAxis(root, name) && nativeAxisChanged(chartAxisProjection(root, name))) windows[name].fitted = true;
    return windows;
  };
  // A linked chart takes the category window, and returns to its own full range once the source shows all of its own.
  // A value window carries over only when the reader set it and both charts share that value domain; otherwise the
  // chart keeps fitting its own values. A bookmark also reaches axes without gestures, and keeps a window this chart
  // cannot show so that the whole bookmark is declined.
  const linkedViewport = (root, source, links, bookmark = false) => {
    const view = standaloneViewport(root), own = linkedAxes(root), viewport = {};
    const whole = links && !Object.values(links).some(axis => axis.set);
    const gestures = nativePreparationBinding(root, 'viewport')?.axes || cartesianAxisNames;
    for (const name of cartesianAxisNames) {
      const axis = own[name], link = links?.[name];
      if (!axis || !bookmark && !gestures.includes(name) && !(whole && axis.set)) continue;
      if (bookmark && link && !source[name]) continue; // The bookmark leaves this axis alone.
      const full = () => view ? { ...nativeProjectionWindow(standaloneSourceAxis(view, name)), ...(whole ? { unfit: true } : {}) } : { minimum: axis.minimum, maximum: axis.maximum };
      let window = source[name];
      if (whole) window = full();
      else if (links && (axis.value || link?.value)) {
        const shared = link && ['minimum', 'maximum', 'scale', 'value'].every(key => link[key] === axis[key]);
        if (!shared) continue;
        if (!link.set) {
          if (!axis.set) continue;
          const fit = view?.fits?.[name];
          window = fit || full();
        }
      } else if (link && !link.set) window = full();
      if (bookmark ? window : validSourceAxisWindow(window, chartAxisProjection(root, name))) viewport[name] = window;
    }
    if (source.valueDomain !== undefined) viewport.valueDomain = source.valueDomain;
    return viewport;
  };
  const logicalChartPointer = (root, event) => {
    const matrix = svgScreenMatrix(root.querySelector('.cfx-stage svg'));
    if (!matrix) return null;
    const point = new DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse());
    return Number.isFinite(point.x) && Number.isFinite(point.y) ? { x: point.x, y: point.y } : null;
  };
  const validSourceAxisWindow = (window, projection, axis = projection) => {
    if (!window || !projection || !axis || !Number.isFinite(window.minimum) || !Number.isFinite(window.maximum)
      || window.minimum >= window.maximum || window.scale && window.scale !== projection.scale
      || !validSourceAxisMaximum(window, axis)
      || axis.scale === 'logarithmic' && !(axis.logarithmicDomain === 'negative' ? window.maximum < 0 : window.minimum > 0)) return false;
    const first = transformedAxisBound(axis, window.minimum, false), last = transformedAxisBound(axis, window.maximum, true, window.maximumInclusive !== false);
    return Number.isFinite(first) && Number.isFinite(last) && first !== last;
  };
  const viewportValuePolicy = (root, value) => {
    const policy = value ?? capturedCartesianMetadata(root).valueDomain ?? 'fullData';
    return ['fullData', 'visibleCategories'].includes(policy) ? policy : null;
  };
  const requestCartesianViewport = (root, payload, sync = true, accepted) => {
    const binding = nativePreparationBinding(root, 'viewport');
    if (!cartesianViewportConnected(root) || !Array.isArray(payload.axes) || !payload.axes.length
      || payload.axes.some(name => !chartAxisProjection(root, name))) return false;
    const valueDomain = viewportValuePolicy(root, payload.valueDomain);
    if (!valueDomain) return false;
    if (payload.kind === 'reset') suspendPointerReadout(root);
    let moved;
    return requestNativePreparation(root, 'viewport', { ...payload, ...(valueDomain === 'visibleCategories' ? { valueDomain } : {}) }, {
      eventPrefix: 'cfxviewport', resetView: payload.kind === 'reset',
      validate: next => {
        if (payload.axes.some(name => !chartAxisProjection(next, name)))
          throw new TypeError('Native reply: requested axis lost.');
      },
      beforeCommit: () => {
        moved = cartesianAxisNames.filter(name => fittedAxis(root, name) && (payload.kind === 'pan' || !payload.axes.includes(name)));
        return payload.kind === 'reset' ? selectionSignature(root) : '';
      },
      // A bookmark replays from here, and tells linked charts which windows are the reader's.
      accepted: () => {
        root._cfxMovedFits = moved.filter(name => nativeAxisChanged(chartAxisProjection(root, name)) && !preparedFit(root, name));
        accepted?.();
      },
      committed: (_, previousSelection) => {
        if (payload.kind === 'reset') { emitHostEvent(root, 'cfxreset', {}); publishResetSelection(root, previousSelection); }
        if (sync) emitSync(root, { action: 'viewport', state: getState(root), xWindow: nativeXWindow(root), yWindow: nativeYWindow(root), viewport: nativeViewportWindows(root, true) });
      }
    });
  };
  const nativeSourceWindow = window => Object.freeze({ minimum: window.minimum, maximum: window.maximum,
    ...(window.maximumInclusive === false ? { maximumInclusive: false } : {}) });
  const requestNativeCartesianWindow = (root, viewport, sync = true, accepted) => {
    if (!nativePreparationBinding(root, 'viewport') && standaloneViewport(root)) return requestStandaloneWindow(root, viewport, sync, accepted);
    if (!cartesianViewportConnected(root) || !viewport || typeof viewport !== 'object'
      || Object.keys(viewport).some(name => name !== 'valueDomain' && !cartesianAxisNames.includes(name))) return false;
    const axes = cartesianAxisNames.filter(name => viewport[name]);
    if (!axes.length || axes.some(name => !validSourceAxisWindow(viewport[name], chartAxisProjection(root, name)))) return false;
    const valueDomain = viewportValuePolicy(root, viewport.valueDomain);
    if (!valueDomain) return false;
    // A fitted window asks for the full range again, so the host fits it afresh instead of keeping the old bounds.
    // So does a fitted window that a pan moved, once the categories change.
    if (axes.some(name => !valueAxis(root, name))) axes.push(...movedFits(root).filter(name => !axes.includes(name)));
    const sourceViewport = Object.freeze(Object.fromEntries(axes.map(name => [name,
      nativeSourceWindow(!viewport[name] || viewport[name].fitted ? fullAxisWindow(chartAxisProjection(root, name)) : viewport[name])])));
    return requestCartesianViewport(root, { kind: 'window', axes: Object.freeze(axes), sourceViewport, valueDomain }, sync, accepted);
  };
  const requestViewportReset = root => {
    if (!nativePreparationBinding(root, 'viewport') && resetStandaloneViewport(root)) return true;
    if (nativePreparationBinding(root, 'viewport')?.coordinateSystem === 'polar') return requestPolarViewportReset(root);
    if (!cartesianViewportConnected(root)) return requestXViewport(root, 'reset');
    const axes = cartesianAxisNames.filter(name => chartAxisProjection(root, name));
    return axes.length ? requestCartesianViewport(root, { kind: 'reset', axes: Object.freeze(axes), valueDomain: 'fullData' }) : false;
  };
  // As on a saved page, a zoom changes the categories, and one aimed at the values changes only those. A connection
  // that covers one direction zooms that one.
  const requestCartesianViewportZoom = (root, factor, logicalX, logicalY, values = false) => {
    const binding = nativePreparationBinding(root, 'viewport'), plot = chartXProjection(root)?.plotBounds;
    if (!plot || !binding || !Number.isFinite(factor) || factor <= 0) return;
    const x = Number.isFinite(logicalX) ? clamp(logicalX, plot.x, plot.x + plot.width) : plot.x + plot.width / 2;
    const y = Number.isFinite(logicalY) ? clamp(logicalY, plot.y, plot.y + plot.height) : plot.y + plot.height / 2;
    const aimed = binding.axes.filter(name => valueAxis(root, name) === values), axes = aimed.length ? aimed : [...binding.axes];
    const across = [x - (x - plot.x) / factor, x + (plot.x + plot.width - x) / factor];
    const down = [y - (y - plot.y) / factor, y + (plot.y + plot.height - y) / factor];
    // A fitted value window that a pan moved asks for its full range, so the host fits the new categories.
    const refits = axes.some(name => valueAxis(root, name)) ? [] : movedFits(root).filter(name => chartAxisProjection(root, name));
    for (const name of refits) {
      const axis = chartAxisProjection(root, name), vertical = standaloneVertical(name), size = vertical ? plot.height : plot.width;
      const beyond = size * ((axis.transformedFullMaximum - axis.transformedFullMinimum) / (axis.transformedMaximum - axis.transformedMinimum));
      const start = vertical ? plot.y : plot.x, span = vertical ? down : across;
      span[0] = Math.min(span[0], start - beyond); span[1] = Math.max(span[1], start + size + beyond);
      axes.push(name);
    }
    requestCartesianViewport(root, { kind: 'zoom', axes: Object.freeze(axes),
      ...(axes.some(name => !standaloneVertical(name)) ? { left: across[0], right: across[1] } : {}),
      ...(axes.some(standaloneVertical) ? { top: down[0], bottom: down[1] } : {})
    });
  };
  const requestNativeViewportPan = (root, deltaX, deltaY) => {
    if (!nativePreparationBinding(root, 'viewport') && panStandaloneViewport(root, deltaX, deltaY)) return;
    const plot = chartXProjection(root)?.plotBounds, binding = nativePreparationBinding(root, 'viewport');
    if (!plot || !binding) return;
    if (binding.legacy) { if (Math.abs(deltaX) > .5) requestXViewport(root, 'pan', plot.x - deltaX, plot.x + plot.width - deltaX); return; }
    const axes = binding.axes;
    const horizontal = axes.some(name => name === 'x' || name === 'secondaryX');
    const vertical = axes.some(name => name === 'y' || name === 'secondaryY');
    if (!(horizontal && Math.abs(deltaX) > .5 || vertical && Math.abs(deltaY) > .5)) return;
    requestCartesianViewport(root, { kind: 'pan', axes,
      ...(horizontal ? { left: plot.x - deltaX, right: plot.x + plot.width - deltaX } : {}),
      ...(vertical ? { top: plot.y - deltaY, bottom: plot.y + plot.height - deltaY } : {})
    });
  };
