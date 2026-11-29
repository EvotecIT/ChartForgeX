  // Main-thread physics, for pages that can't use the worker. Each animation frame runs solver ticks for half the frame
  // budget and then paints once, so input and other work still get the main thread while a large layout settles. The
  // ticks run in the same order as one tick per frame did, so the layout ends in the same place. A painted frame that
  // took longer than a long task (style and layout included) is followed by as long without a paint, as worker batches are.
  const stopMainPhysics = (root, preserveThread) => {
    const active = root.__cfxGraphMainPhysics;
    if (!active) return;
    if (active.frame) cancelAnimationFrame(active.frame);
    active.unlistenVisibility?.();
    root.__cfxGraphMainPhysics = null;
    if (!preserveThread) root.dataset.cfxGraphPhysicsThread = 'stopped';
  };
  // A paused layout shows where the solver stopped, not the last frame it painted.
  const paintPausedMainPhysics = (root) => {
    const active = root.__cfxGraphMainPhysics;
    if (active?.unpainted && !graphPrefersReducedMotion(root)) { active.unpainted = false; applyPhysicsFrame(root, active.state); }
  };
  const startMainPhysics = (root, state, settings) => {
    stopMainPhysics(root, true);
    root.__cfxGraphPerformanceFrameTimestamp = undefined;
    root.__cfxGraphPerformanceFrameCount = 0;
    const active = { tick: 0, frame: 0, state, settings, unpainted: false, paintedAt: 0, paintMs: 0, measuring: false };
    root.__cfxGraphMainPhysics = active; root.dataset.cfxGraphPhysicsThread = 'main'; root.dataset.cfxGraphPhysicsAcceleration = physicsAcceleration(state, settings);
    // A hidden tab has no frames; the first one back measures the time away, not a paint.
    active.unlistenVisibility = listenGraph(root, root.ownerDocument, 'visibilitychange', () => { active.measuring = false; active.paintMs = 0; });
    const isRunning = () => root.__cfxGraphMainPhysics === active && root.dataset.cfxGraphPhysicsState === 'running';
    const budget = Math.max(1, num(root, 'data-cfx-performance-frame-budget', 16) / 2);
    const step = (timestamp) => {
      active.frame = 0;
      if (!isRunning()) return;
      if (root.isConnected === false) { pausePhysics(root); return; }
      const now = Number.isFinite(timestamp) ? timestamp : performanceClock();
      // The next frame's timestamp tells how long the painted one took to render.
      if (active.measuring) { active.paintMs = now - active.paintedAt; active.measuring = false; }
      const started = performanceClock();
      do {
        active.tick += 1;
        const frame = physicsTick(root, state, settings, active.tick);
        active.unpainted = true;
        if (!isRunning()) return;
        // Progress listeners can restore state, replace the run or reheat it synchronously.
        syncLayoutProgress(root, active.tick);
        if (!isRunning()) return;
        if (!root.__cfxGraphDragNodeId && (active.tick >= settings.iterations || frame.maxVelocity <= settings.minVelocity)) {
          stopMainPhysics(root, true);
          completePhysics(root, state, active.tick, frame.maxVelocity, 'main');
          return;
        }
      } while (performanceClock() - started < budget);
      let renderMs = 0;
      const throttled = active.paintMs > 50 && now - active.paintedAt < active.paintMs * 2;
      if (!throttled && !graphPrefersReducedMotion(root)) {
        const renderStarted = performanceClock();
        active.unpainted = false; applyPhysicsFrame(root, state);
        renderMs = performanceClock() - renderStarted;
        active.paintedAt = now; active.measuring = true;
      }
      recordFramePerformance(root, now, renderMs, 'main');
      if (isRunning()) active.frame = requestAnimationFrame(step);
    };
    active.frame = requestAnimationFrame(step);
  };
