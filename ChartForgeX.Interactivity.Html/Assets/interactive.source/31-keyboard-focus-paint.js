
  const clearKeyboardFocusPaint = (root) => {
    root._cfxKeyboardFocusPaint?.remove();
    delete root._cfxKeyboardFocusPaint;
    root.removeAttribute('data-cfx-keyboard-focus');
  };
  const refreshKeyboardFocusPaint = (root) => {
    if (!hasFeature(root, 'KeyboardNavigation') || root._cfxPointerFocus === true) { clearKeyboardFocusPaint(root); return; }
    const focused = root.getRootNode().activeElement;
    // Focus outside the chart names none of its targets; only focus inside it needs the target search.
    const node = root.contains(focused) && interactiveTargets(root).find(node => targetFocusNode(node) === focused);
    if (!node || !focused.matches(':focus-visible') || !keyboardTargetAvailable(node)) {
      clearKeyboardFocusPaint(root); return;
    }
    const footprint = interactionOutlineFootprint(node, true);
    if (!footprint) { clearKeyboardFocusPaint(root); return; }
    const { svg, path } = footprint;
    let paint = root._cfxKeyboardFocusPaint;
    if (!paint || paint.ownerSVGElement !== svg) {
      clearKeyboardFocusPaint(root);
      paint = interactionOutlineNode('g', 'data-cfx-keyboard-focus-outline', 'interaction-focus');
      for (const attribute of ['data-cfx-focus-halo', 'data-cfx-focus-ink']) {
        const shape = interactionOutlineNode('path', attribute, 'interaction-focus');
        shape.setAttribute('fill', 'none'); shape.setAttribute('vector-effect', 'non-scaling-stroke');
        paint.appendChild(shape);
      }
      svg.appendChild(paint); root._cfxKeyboardFocusPaint = paint;
    }
    for (const shape of paint.children) if (shape.getAttribute('d') !== path) shape.setAttribute('d', path);
    root.setAttribute('data-cfx-keyboard-focus', 'true');
  };

  const bindTargetFocus = (root, node, tip, crosshair, listen = (node, type, listener) => listenChart(root, node, type, listener)) => {
    const focusNode = targetFocusNode(node);
    if (!hasFeature(root, 'KeyboardNavigation') && !focusNode.matches('a[href]')) return;
    let pointerFocus = false;

    ['pointerdown', 'mousedown'].forEach(type => listen(focusNode, type, (event) => { pointerFocus = event.button === 0; }));
    ['pointerup', 'pointercancel', 'pointerleave', 'mouseup'].forEach(type => listen(focusNode, type, () => { pointerFocus = false; }));
    listen(focusNode, 'focus', (event) => {
      refreshKeyboardNavigation(root, node);

      const keyboardFocus = focusNode.matches(':focus-visible');
      if (keyboardFocus && !pointerFocus) delete root._cfxPointerFocus;
      refreshKeyboardFocusPaint(root);
      if (hasFeature(root, 'KeyboardNavigation') && !pointerFocus && keyboardFocus) scrollKeyboardTargetIntoView(root, focusNode);
      pointerFocus = false;
      if (!keyboardFocus || root._cfxRecoveringFocus) return;
      resumePointerReadout(root);
      root._cfxKeyboardReadout = node;
      // A window that still eases would close the readout of a mark that has yet to arrive, so it ends first.
      if (renderedTargetKind(node) !== 'legend') settleStandaloneChange(root);
      announceChartTarget(root, node);
      if (renderedTargetKind(node) === 'legend' && !legendEntryShown(root, node)) {
        clearLegendReadout(root); showTip(root, tip, node, event); return;
      }
      if (!tooltipReadoutAvailable(node, event)) { clearHover(root, true, true); hideTip(root, tip, false); return; }
      setHover(root, node, true, true);
      // The guide's value pills exist before the readout chooses a side clear of them.
      showFocusCrosshair(root, crosshair, node);
      showTip(root, tip, node, event);
    });
    listen(focusNode, 'blur', () => {
      pointerFocus = false;
      clearKeyboardFocusPaint(root);
      if (root._cfxKeyboardReadout === node) delete root._cfxKeyboardReadout;
      clearHover(root, true, true);
      hideCrosshair(root, crosshair);
      hideTip(root, tip, false);
    });
  };
