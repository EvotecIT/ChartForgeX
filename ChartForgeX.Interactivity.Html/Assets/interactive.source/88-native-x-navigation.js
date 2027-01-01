  const savedXNavigator = root => root.querySelector('[data-cfx-x-navigation]:not([data-cfx-x-standalone-issues])');
  const fullXNavigationAxis = root => {
    const projection = chartXProjection(root), axis = root._cfxDataProjection?.x || root._cfxStandaloneViewport && projection;
    return projection && axis ? { ...axis, minimum: projection.fullMinimum, maximum: projection.fullMaximum,
      transformedMinimum: projection.transformedFullMinimum, transformedMaximum: projection.transformedFullMaximum,
      timeSessions: projection.timeSessions, axisBreaks: projection.axisBreaks, maximumInclusive: true, reversed: false } : null;
  };
  const xNavigationWindow = (root, axis, minimum, maximum, maximumInclusive) => {


    const inclusive = maximumInclusive ?? (axis.timeSpacing?.kind === 'unit'
      ? !validSourceAxisMaximum({ maximum, maximumInclusive: false }, axis) : chartXProjection(root)?.maximumInclusive !== false);
    return { minimum, maximum, ...(inclusive ? {} : { maximumInclusive: false }) };
  };
  const xNavigationCaption = (root, value, span) => {
    const axis = root._cfxDataProjection?.x;
    const view = root._cfxStandaloneViewport;
    if (view && !nativePreparationBinding(root, 'viewport') && standaloneTimeCaptured(axis)) {
      // Calendar ticks round to seconds. A subsecond range needs precise bounds even when both fall in one second.
      if (span * 864e5 < 1e3)
        return new Date(oaMilliseconds(value)).toISOString();
      const ticks = view.windows.x && view.axes.find(axis => axis.name === 'x')?.currentTicks;
      if (ticks) {
        const calendar = view.calendar ||= standaloneCalendar(axis), day = 864e5;
        const shown = standaloneTimeDisplay(value, calendar).getTime();
        const caption = standaloneTimeCaption(value, ticks, calendar);
        const needsDate = !ticks.format && shown % day && ticks.some(tick => {
          const time = standaloneTimeDisplay(tick.value, calendar).getTime();
          return time % day === 0 || Math.floor(time / day) !== Math.floor(shown / day);
        });
        return needsDate ? standaloneTimeCaption(value, { format: 'year' }, calendar) + ' ' + caption : caption;
      }
    }
    const native = [...(axis?.displayBounds || []), ...(axis?.displayTicks || [])].find(tick => tick.value === value);
    const shown = dataValue(value, axis?.scale === 'time' && value >= 0);
    // Window arithmetic leaves binary residue (0.9999999999999998); captions show the represented value,
    // with the digits that tell the ends of a narrow window at a large value apart.
    const digits = Math.max(12, Math.min(17, Math.ceil(Math.log10(Math.abs(value) / span)) + 9)) || 12;
    return native ? native.text : String(typeof shown === 'number' ? +shown.toPrecision(digits) : shown);
  };
  const paintXNavigationRange = (root, first, last, rawWindow) => {
    const panel = root.querySelector('[data-cfx-x-navigation]'), projection = chartXProjection(root), axis = fullXNavigationAxis(root);
    if (!panel || !projection || !axis) return;
    const start = panel.querySelector('[data-cfx-x-range="start"]'), end = panel.querySelector('[data-cfx-x-range="end"]');
    start.value = String(first); end.value = String(last);
    const lower = rawWindow?.minimum ?? projectedAxisValue(axis, first, false), upper = rawWindow?.maximum ?? projectedAxisValue(axis, last, true);
    const captions = [xNavigationCaption(root, lower, upper - lower), xNavigationCaption(root, upper, upper - lower)];
    [start, end].forEach((input, index) => { input.setAttribute('aria-valuetext', captions[index]); });
    panel.querySelector('[data-cfx-x-value="start"]').textContent = captions[0];
    panel.querySelector('[data-cfx-x-value="end"]').textContent = captions[1];
    const selected = panel.querySelector('[data-cfx-x-window]');
    if (selected) {
      const left = (projection.reversed ? 1 - last : first) * 100, width = (last - first) * 100;
      selected.setAttribute('x', left);
      selected.setAttribute('width', width);
      panel.querySelector('[data-cfx-x-edge="left"]').setAttribute('transform', 'translate(' + left + ')');
      panel.querySelector('[data-cfx-x-edge="right"]').setAttribute('transform', 'translate(' + (left + width - 100) + ')');
    }
    const position = panel.querySelector('[data-cfx-x-range="position"]');
    if (position) {
      const available = 1 - (last - first);
      position.value = String(available > 0 ? first / available : 0);
      position.disabled = !connectedXViewport(root) || available <= Number.EPSILON;
      position.setAttribute('aria-valuetext', captions.join(' – '));
    }
    panel.querySelectorAll('[data-cfx-x-range]').forEach(input => { input.dir = projection.reversed ? 'rtl' : 'ltr'; });
  };
  const syncXNavigation = root => {
    const panel = root.querySelector('[data-cfx-x-navigation]');
    if (!panel) return;
    const projection = chartXProjection(root), axis = fullXNavigationAxis(root);
    const native = nativePreparationBinding(root, 'viewport');
    const enabled = !!projection && !!axis && (!!native || !!savedXNavigator(root) && connectedXViewport(root));
    panel.hidden = !enabled;
    // Saved pages window the embedded drawing themselves and show resize grips on the overview window.
    if (enabled && !native) panel.dataset.cfxXStandalone = 'true';
    else delete panel.dataset.cfxXStandalone;
    panel.querySelectorAll('button,input').forEach(control => { control.disabled = !enabled; });
    if (!enabled) return;
    const first = projectedAxisRatio(axis, projection.minimum, false), last = projectedAxisRatio(axis, projection.maximum, true, projection.maximumInclusive !== false);
    paintXNavigationRange(root, first, last, { minimum: projection.minimum, maximum: projection.maximum });
    const pending = chartLifetimes.get(root)?.preparationPending?.channel === 'viewport' || nativePreparationBackpressureBusy(root);
    if (nativePreparationBackpressureBusy(root)) panel.querySelectorAll('button,input').forEach(control => { control.disabled = true; });
    panel.setAttribute('aria-busy', String(pending));
    panel.querySelector('[data-cfx-x-status]').textContent = pending
      ? uiText(root, 'XRangeUpdating', 'Updating range…') : '';
    panel.querySelector('[data-cfx-x-full]').setAttribute('aria-pressed', String(!nativeAxisChanged(chartXProjection(root))));
    panel.querySelectorAll('[data-cfx-x-preset]').forEach(button => {
      const maximum = projection.fullMaximum, minimum = Math.max(projection.fullMinimum, maximum - Number(button.dataset.cfxXPreset));
      button.disabled = !(minimum < maximum);
      button.setAttribute('aria-pressed', String(projection.minimum === minimum && projection.maximum === maximum && projection.maximumInclusive !== false));
    });
  };
  const bindXNavigation = root => {
    const panel = root.querySelector('[data-cfx-x-navigation]');
    if (!panel) return;
    const commit = (first, last, rawWindow) => {
      const axis = fullXNavigationAxis(root);
      if (!axis || !requestNativeXWindow(root, rawWindow || xNavigationWindow(root, axis, projectedAxisValue(axis, first, false), projectedAxisValue(axis, last, true))))
        syncXNavigation(root);
    };
    const ratios = () => {
      const projection = chartXProjection(root), axis = fullXNavigationAxis(root);
      return projection && axis ? [projectedAxisRatio(axis, projection.minimum, false), projectedAxisRatio(axis, projection.maximum, true, projection.maximumInclusive !== false)] : null;
    };
    const overview = panel.querySelector('.cfx-x-navigation__overview');
    if (overview) {
      const selection = overview.querySelector('.cfx-x-navigation__selection');
      let drag = null;
      const overviewPointer = event => {
        const matrix = svgScreenMatrix(selection);
        if (!matrix) return null;
        // The overlay has a 0–100 viewBox, even when a host transforms the report.
        const { x } = new DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse());
        if (!Number.isFinite(x)) return null;
        const ratio = clamp(x / 100, 0, 1), scale = Math.hypot(matrix.a, matrix.b);
        return { ratio: chartXProjection(root)?.reversed ? 1 - ratio : ratio, screenX: x * scale, width: 100 * scale };
      };
      const cancel = () => { drag = null; delete overview.dataset.cfxXGrip; syncXNavigation(root); };
      // On a saved page the window's edges resize it and its interior moves it; elsewhere a drag selects a new window.
      // A connected host keeps whole-overview selection.
      const grip = ({ ratio, width }, committed) => {
        if (!committed || nativePreparationBinding(root, 'viewport')) return 'select';
        const [first, last] = committed, span = last - first;
        const inside = first < ratio && ratio < last, slack = 8 / Math.max(1, width);
        // Keep both grips and a move target reachable when the window is only a few pixels wide.
        const reach = inside ? Math.min(slack, span / 3) : slack;
        if (Math.min(Math.abs(ratio - first), Math.abs(ratio - last)) <= reach)
          return ratio <= first + span / 2 ? 'start' : 'end';
        return inside && span < 1 ? 'move' : 'select';
      };
      const dragged = ratio => {
        const [first, last] = drag.committed || [0, 1];
        if (drag.mode === 'start') return [Math.min(ratio, last - Number.EPSILON), last];
        if (drag.mode === 'end') return [first, Math.max(ratio, first + Number.EPSILON)];
        if (drag.mode === 'move') { const start = clamp(first + ratio - drag.first, 0, 1 - (last - first)); return [start, start + last - first]; }
        return ratio === drag.first ? null : [Math.min(drag.first, ratio), Math.max(drag.first, ratio)];
      };
      listenChart(root, overview, 'pointerdown', event => {
        if (event.button !== 0 || !connectedXViewport(root)) return;
        const pointer = overviewPointer(event), committed = ratios();
        if (!pointer) return;
        event.preventDefault();
        drag = { id: event.pointerId, first: pointer.ratio, screenX: pointer.screenX, mode: grip(pointer, committed), committed };
        overview.setPointerCapture(event.pointerId);
      });
      listenChart(root, overview, 'pointermove', event => {
        if (drag ? drag.id !== event.pointerId : !connectedXViewport(root)) return;
        const pointer = overviewPointer(event);
        if (!pointer) return;
        if (!drag) { overview.dataset.cfxXGrip = grip(pointer, ratios()); return; }
        const draft = dragged(pointer.ratio) || drag.committed;
        if (draft) paintXNavigationRange(root, draft[0], draft[1]);
      });
      listenChart(root, overview, 'pointerup', event => {
        if (!drag || drag.id !== event.pointerId) return;
        const pointer = overviewPointer(event);
        // Allow for roundoff from the inverse matrix at the four-screen-pixel threshold.
        const moved = pointer && Math.abs(pointer.screenX - drag.screenX) >= 4 - 1e-6;
        const draft = moved && pointer.ratio !== drag.first ? dragged(pointer.ratio) : null;
        drag = null;
        if (overview.hasPointerCapture(event.pointerId)) overview.releasePointerCapture(event.pointerId);
        if (draft && draft[0] < draft[1]) commit(draft[0], draft[1]);
        else syncXNavigation(root);
      });
      listenChart(root, overview, 'pointerleave', () => { if (!drag) delete overview.dataset.cfxXGrip; });
      listenChart(root, overview, 'pointercancel', cancel);
      listenChart(root, root, 'keydown', event => { if (event.key === 'Escape') cancel(); });
    }
    panel.querySelectorAll('[data-cfx-x-range]').forEach(input => {
      let draft = null;
      const updateDraft = () => {
        const committed = ratios();
        if (!committed || !connectedXViewport(root)) return;
        const value = clamp(Number(input.value), 0, 1), kind = input.dataset.cfxXRange;
        if (kind === 'position') {
          const span = committed[1] - committed[0], first = value * (1 - span);
          draft = [first, first + span];
        } else {
          draft = committed;
          if (kind === 'start') draft[0] = Math.min(value, draft[1] - Number.EPSILON);
          else draft[1] = Math.max(value, draft[0] + Number.EPSILON);
          const projection = chartXProjection(root), axis = fullXNavigationAxis(root);
          draft.push(xNavigationWindow(root, axis,
            kind === 'start' ? projectedAxisValue(axis, draft[0], false) : projection.minimum,
            kind === 'end' ? projectedAxisValue(axis, draft[1], true) : projection.maximum,
            kind === 'start' ? projection.maximumInclusive !== false : undefined));
        }
        paintXNavigationRange(root, draft[0], draft[1], draft[2]);
      };
      const commitDraft = () => { if (draft) commit(...draft); draft = null; };
      listenChart(root, input, 'input', updateDraft);
      listenChart(root, input, 'change', commitDraft);
      listenChart(root, input, 'keydown', event => {
        if (event.key === 'Escape') { draft = null; syncXNavigation(root); }
        if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || input.disabled || !connectedXViewport(root)) return;
        const current = Number(input.value), horizontal = input.dir === 'rtl' ? -1 : 1;
        let next;
        switch (event.key) {
          case 'ArrowLeft': next = current - .01 * horizontal; break;
          case 'ArrowRight': next = current + .01 * horizontal; break;
          case 'ArrowDown': next = current - .01; break;
          case 'ArrowUp': next = current + .01; break;
          case 'PageDown': next = current - .1; break;
          case 'PageUp': next = current + .1; break;
          case 'Home': next = 0; break;
          case 'End': next = 1; break;
          default: return;
        }
        event.preventDefault();
        next = clamp(next, 0, 1);
        if (next === current) return;
        input.value = String(next);
        updateDraft();
        commitDraft();
      });
      listenChart(root, input, 'pointercancel', () => { draft = null; syncXNavigation(root); });
    });
    panel.querySelectorAll('[data-cfx-x-preset]').forEach(button => listenChart(root, button, 'click', () => {
      const projection = chartXProjection(root);
      if (projection) requestNativeXWindow(root, { minimum: Math.max(projection.fullMinimum, projection.fullMaximum - Number(button.dataset.cfxXPreset)),
        maximum: projection.fullMaximum });
    }));
    listenChart(root, panel.querySelector('[data-cfx-x-full]'), 'click', () => {
      const projection = chartXProjection(root);
      if (projection) requestNativeXWindow(root, { minimum: projection.fullMinimum, maximum: projection.fullMaximum });
    });
    listenChart(root, root, 'cfxviewporterror', () => {
      syncXNavigation(root);
      panel.querySelector('[data-cfx-x-status]').textContent = uiText(root, 'XRangeFailed', 'The range could not be updated.');
    });
    syncXNavigation(root);
  };
