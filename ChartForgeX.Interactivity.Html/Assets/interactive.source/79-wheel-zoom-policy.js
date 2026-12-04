  // A chart inside a scrolling page can leave the plain wheel to the page: only Ctrl or ⌘ zooms, as a touchpad pinch
  // does, since browsers report it with ctrlKey. A plain wheel scrolls on and briefly shows how to zoom.
  const wheelZoomIsApple = () => /mac|iphone|ipad|ipod/i.test(navigator.userAgentData?.platform || navigator.platform || '');
  const wheelZoomNeedsModifier = (root, event) => {
    if (root.dataset.cfxWheelZoom !== 'modifier' || event.ctrlKey || event.metaKey) return false;
    showWheelZoomHint(root);
    return true;
  };
  const showWheelZoomHint = root => {
    const stage = root.querySelector('.cfx-stage');
    if (!stage) return;
    let hint = stage.querySelector(':scope > .cfx-wheel-hint');
    if (!hint) {
      hint = document.createElement('div');
      hint.className = 'cfx-wheel-hint';
      hint.setAttribute('aria-hidden', 'true');
      hint.textContent = wheelZoomIsApple()
        ? uiText(root, 'WheelZoomHintApple', 'Use \u2318 + scroll to zoom')
        : uiText(root, 'WheelZoomHint', 'Use Ctrl + scroll to zoom');
      stage.append(hint);
    }
    hint.hidden = false;
    clearTimeout(root._cfxWheelHintTimer);
    root._cfxWheelHintTimer = setTimeout(() => { hint.hidden = true; }, 1500);
  };
