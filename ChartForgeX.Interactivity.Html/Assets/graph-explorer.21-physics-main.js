  // Budget solver ticks before painting the main-thread layout.
  const stopMainPhysics = (root, preserveThread) => {
    const active = root.__cfxGraphMainPhysics;
    if (!active) return;
    if (active.frame) cancelAnimationFrame(active.frame);
    active.unlistenVisibility?.();
    root.__cfxGraphMainPhysics = null;
    if (!preserveThread) root.dataset.cfxGraphPhysicsThread = 'stopped';
  };
  const paintPausedMainPhysics = (root) => {
    const active = root.__cfxGraphMainPhysics;
    // A patch may already have replaced and painted the scene that this run used.
    if (active?.unpainted && root.isConnected !== false && active.state.fullState === root.__cfxGraphState && !graphPrefersReducedMotion(root)) {
      active.unpainted = false; applyPhysicsFrame(root, active.state);
    }
  };
  const startMainPhysics = (root, state, settings) => {
    stopMainPhysics(root, true);
    root.__cfxGraphPerformanceFrameTimestamp = undefined;
    root.__cfxGraphPerformanceFrameCount = 0;
    const active = { tick: 0, frame: 0, state, unpainted: false, paintedAt: 0, paintMs: 0, measuring: false };
    root.__cfxGraphMainPhysics = active; root.dataset.cfxGraphPhysicsThread = 'main'; root.dataset.cfxGraphPhysicsAcceleration = physicsAcceleration(state, settings);
    // A hidden tab has no frames; the first one back measures the time away, not a paint.
    active.unlistenVisibility = listenGraph(root, root.ownerDocument, 'visibilitychange', () => { active.measuring = false; active.paintMs = 0; });
    const canContinue = () => {
      if (root.__cfxGraphMainPhysics !== active || root.dataset.cfxGraphPhysicsState !== 'running') return false;
      if (root.isConnected !== false) return true;
      pausePhysics(root);
      return false;
    };
    const budget = Math.max(1, num(root, 'data-cfx-performance-frame-budget', 16) / 2);
    const step = (timestamp) => {
      active.frame = 0;
      if (!canContinue()) return;
      const now = Number.isFinite(timestamp) ? timestamp : performanceClock();
      // The next frame's timestamp tells how long the painted one took to render.
      if (active.measuring) { active.paintMs = now - active.paintedAt; active.measuring = false; }
      // Yield without moving the nodes so picking still matches the visible scene.
      if (active.paintMs > 50 && now - active.paintedAt < active.paintMs * 2) {
        recordFramePerformance(root, now, 0, 'main');
        if (canContinue()) active.frame = requestAnimationFrame(step);
        return;
      }
      const started = performanceClock();
      do {
        active.tick += 1;
        // Tick telemetry can pause the graph synchronously after the solver moves it.
        active.unpainted = true;
        const frame = physicsTick(root, state, settings, active.tick);
        if (!canContinue()) return;
        // Progress listeners can restore state, replace the run or reheat it synchronously.
        syncLayoutProgress(root, active.tick);
        if (!canContinue()) return;
        if (!root.__cfxGraphDragNodeId && (active.tick >= settings.iterations || frame.maxVelocity <= settings.minVelocity)) {
          stopMainPhysics(root, true);
          completePhysics(root, state, active.tick, frame.maxVelocity, 'main', now);
          return;
        }
      } while (performanceClock() - started < budget);
      let renderMs = 0;
      if (!graphPrefersReducedMotion(root)) {
        const renderStarted = performanceClock();
        active.unpainted = false; applyPhysicsFrame(root, state);
        renderMs = performanceClock() - renderStarted;
        active.paintedAt = now; active.measuring = true;
      }
      recordFramePerformance(root, now, renderMs, 'main');
      if (canContinue()) active.frame = requestAnimationFrame(step);
    };
    active.frame = requestAnimationFrame(step);
  };
