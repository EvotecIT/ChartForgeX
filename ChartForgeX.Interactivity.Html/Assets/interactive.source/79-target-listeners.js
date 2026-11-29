  // A dense drawing binds one listener per event type on its SVG instead of about a dozen on every target. Each
  // target's handlers are kept by element and run in the order the event would have reached them, and pointer
  // enter and leave are worked out from the over and out boundaries, so handlers see the same events.
  const delegatedTargetCount = 1000;
  const delegatedBubbling = ['pointermove', 'pointerdown', 'mousedown', 'pointerup', 'pointercancel', 'mouseup', 'click', 'dblclick', 'keydown'];
  const targetListeners = (root, targets) => {
    const svg = root.querySelector('.cfx-stage svg');
    const handlers = svg && targets.reduce((count, node) => count + (svg.contains(node) ? 1 : 0), 0) >= delegatedTargetCount ? new WeakMap() : null;
    const listen = (surface, type, listener) => {
      if (!handlers || !svg.contains(surface)) { listenChart(root, surface, type, listener); return; }
      let own = handlers.get(surface);
      if (!own) handlers.set(surface, own = {});
      (own[type] ||= []).push(listener);
    };
    const run = (node, type, event) => (handlers.get(node)?.[type] || []).forEach(listener => listener.call(node, event));
    // Surfaces with pointer enter or leave handlers from a node up to the drawing, innermost first.
    const boundaries = (node) => {
      const chain = [];
      for (let current = node instanceof Node && svg.contains(node) ? node : null; current && current !== svg; current = current.parentNode) {
        const own = handlers.get(current);
        if (own && (own.pointerenter || own.pointerleave)) chain.push(current);
      }
      return chain;
    };
    listen.bind = () => {
      if (!handlers) return;
      root._cfxDelegatedTargets = true;
      const bubble = (event) => {
        for (let node = event.target; node && node !== svg; node = node.parentNode) {
          run(node, event.type, event);
          if (event.cancelBubble) return;
        }
      };
      delegatedBubbling.forEach(type => listenChart(root, svg, type, bubble));
      listenChart(root, svg, 'focusin', event => { run(event.target, 'focus', event); bubble(event); });
      listenChart(root, svg, 'focusout', event => { run(event.target, 'blur', event); bubble(event); });
      listenChart(root, svg, 'pointerover', (event) => {
        const left = new Set(boundaries(event.relatedTarget));
        boundaries(event.target).filter(node => !left.has(node)).reverse().forEach(node => run(node, 'pointerenter', event));
      });
      listenChart(root, svg, 'pointerout', (event) => {
        const entered = new Set(boundaries(event.relatedTarget));
        boundaries(event.target).filter(node => !entered.has(node)).forEach(node => run(node, 'pointerleave', event));
      });
    };
    return listen;
  };
