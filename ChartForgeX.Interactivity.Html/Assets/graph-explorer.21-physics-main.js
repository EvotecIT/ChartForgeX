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
    if (!active || root.isConnected === false || active.state.fullState !== root.__cfxGraphState || graphPrefersReducedMotion(root)) return;
    // A state restore supplies its own positions and must discard deferred solver work.
    if (active.pending && root.dataset.cfxGraphPhysicsReason !== 'state-restore') {
      beginMainPhysicsFrame(active, true);
      active.unpainted = true;
    }
    if (active.unpainted) { active.unpainted = false; applyPhysicsFrame(root, active.state); }
  };
  // Keep solver coordinates and velocity across skipped paints. Restore the displayed
  // geometry between callbacks so picking, drag, and other redraws use the visible scene.
  const beginMainPhysicsFrame = (active, paint) => {
    const nodes = active.state.nodes;
    if (!paint) active.positions ||= new Float64Array(nodes.length * 8);
    if (paint && !active.pending) return;
    const positions = active.positions;
    for (let index = 0; index < nodes.length; index++) {
      const node = nodes[index], offset = index * 8;
      const { x, y, vx, vy } = node;
      // A pointer move can replace the displayed position or velocity between frames.
      if (active.pending && !node.fixed && x === positions[offset] && y === positions[offset + 1] &&
          vx === positions[offset + 2] && vy === positions[offset + 3]) {
        node.x = positions[offset + 4]; node.y = positions[offset + 5];
        node.vx = positions[offset + 6]; node.vy = positions[offset + 7];
      }
      if (!paint) {
        positions[offset] = x; positions[offset + 1] = y;
        positions[offset + 2] = vx; positions[offset + 3] = vy;
      }
    }
    active.pending = false;
  };
  const deferMainPhysicsFrame = (active) => {
    const nodes = active.state.nodes, positions = active.positions;
    for (let index = 0; index < nodes.length; index++) {
      const node = nodes[index], offset = index * 8;
      positions[offset + 4] = node.x; positions[offset + 5] = node.y;
      positions[offset + 6] = node.vx; positions[offset + 7] = node.vy;
      node.x = positions[offset]; node.y = positions[offset + 1];
      node.vx = positions[offset + 2]; node.vy = positions[offset + 3];
    }
    active.pending = true;
    active.unpainted = false;
  };
  const startMainPhysics = (root, state, settings) => {
    stopMainPhysics(root, true);
    root.__cfxGraphPerformanceFrameTimestamp = undefined;
    root.__cfxGraphPerformanceFrameCount = 0;
    const active = { tick: 0, frame: 0, state, unpainted: false, paintedAt: 0, paintMs: 0, measuring: false, positions: null, pending: false };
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
      const throttled = active.paintMs > 50 && now - active.paintedAt < active.paintMs * 2;
      const paint = !throttled && !graphPrefersReducedMotion(root);
      beginMainPhysicsFrame(active, paint);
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
      if (paint) {
        const renderStarted = performanceClock();
        active.unpainted = false; applyPhysicsFrame(root, state);
        renderMs = performanceClock() - renderStarted;
        active.paintedAt = now; active.measuring = true;
      } else deferMainPhysicsFrame(active);
      recordFramePerformance(root, now, renderMs, 'main');
      if (canContinue()) active.frame = requestAnimationFrame(step);
    };
    active.frame = requestAnimationFrame(step);
  };
