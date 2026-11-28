  // Pages with asset files name the physics worker file on this script, so a policy without blob: workers allows it.
  const graphPhysicsWorkerFile = document.currentScript?.getAttribute('data-cfx-graph-physics-worker-src') || '';
  const canUseWorkerPhysics = (root, state) => attr(root, 'data-cfx-graph-physics-worker') !== 'false' && typeof Worker !== 'undefined' && typeof Blob !== 'undefined' && typeof URL !== 'undefined' && state.nodes.length >= 160 && root.__cfxGraphWorkerFailed !== true;
  const serializePhysicsState = (state) => {
    const nodeIndex = new Map(state.nodes.map((node, index) => [node.id, index]));
    return {
      nodes: state.nodes.map(node => ({ id: node.id, label: node.label, shape: node.shape, x: node.x, y: node.y, homeX: node.homeX, homeY: node.homeY, vx: node.vx, vy: node.vy, fixed: node.fixed, degree: node.degree, size: node.size, level: node.level, cluster: node.cluster, groupId: node.groupId, kind: node.kind,
        collisionRadius: nodeCollisionRadius(node, false), labelCollisionRadius: nodeCollisionRadius(node, true) })),
      edges: state.edges.filter(edge => edge.physics !== false).map(edge => ({ sourceIndex: nodeIndex.get(edge.source.id), targetIndex: nodeIndex.get(edge.target.id), length: edge.length, weight: edge.weight })).filter(edge => Number.isInteger(edge.sourceIndex) && Number.isInteger(edge.targetIndex))
    };
  };
  // The worker uses the immutable start-order; positions are transferred, not cloned node records.
  const updatePhysicsNodes = (root, state, positions, editedNodes, generation) => {
    if (!positions || positions.length !== state.nodes.length * 5) return;
    state.nodes.forEach((node, index) => {
      if (root.__cfxGraphDragNodeId === node.id || (editedNodes?.get(node.id) || 0) > generation) return;
      const offset = index * 5;
      node.x = positions[offset]; node.y = positions[offset + 1];
      node.vx = positions[offset + 2]; node.vy = positions[offset + 3]; node.fixed = positions[offset + 4] === 1;
    });
  };
  const workerPhysicsSource = () => `
const physicsNodeRadius = ${physicsNodeRadius.toString()};
const physicsMass = ${physicsMass.toString()};
const physicsDistance = ${physicsDistance.toString()};
const applyPhysicsForce = ${applyPhysicsForce.toString()};
const gravitationalRepulsion = ${gravitationalRepulsion.toString()};
const limitedRepulsion = ${limitedRepulsion.toString()};
const pairwiseRepulsion = ${pairwiseRepulsion.toString()};
const gridRepulsion = ${gridRepulsion.toString()};
const barnesHutTree = ${barnesHutTree.toString()};
const insertBarnesNode = ${insertBarnesNode.toString()};
const splitBarnesQuad = ${splitBarnesQuad.toString()};
const barnesChild = ${barnesChild.toString()};
const barnesHutRepulsion = ${barnesHutRepulsion.toString()};
const applyBarnesForce = ${applyBarnesForce.toString()};
const physicsAcceleration = ${physicsAcceleration.toString()};
const physicsLayout = ${physicsLayout.toString()};
const applyHierarchyAxis = ${applyHierarchyAxis.toString()};
const physicsCommunityKey = ${physicsCommunityKey.toString()};
const physicsCommunityAnchors = ${physicsCommunityAnchors.toString()};
const applyCommunityPacking = ${applyCommunityPacking.toString()};
const applyStructuralForces = ${applyStructuralForces.toString()};
const applyOverlapPressure = ${applyOverlapPressure.toString()};
const updateAdaptiveTimestep = ${updateAdaptiveTimestep.toString()};
const simulatePhysicsStep = ${simulatePhysicsStep.toString()};
const installGraphPhysicsWorker = ${installGraphPhysicsWorker.toString()};
installGraphPhysicsWorker(self);`;
  const recordStaleWorkerBatch = (root, active, message) => {
    if (!message || message.countedStale || message.generation === active.generation) return;
    message.countedStale = true;
    recordWorkerTransfer(root, 0, true);
  };
  const stopWorkerPhysics = (root, preserveThread) => {
    const active = root.__cfxGraphWorker;
    if (!active) return;
    recordStaleWorkerBatch(root, active, active.pending);
    if (active.frame) cancelAnimationFrame(active.frame);
    active.unlistenVisibility?.();
    active.worker.terminate(); if (active.url) URL.revokeObjectURL(active.url); root.__cfxGraphWorker = null;
    if (!preserveThread) root.dataset.cfxGraphPhysicsThread = 'stopped';
  };
  const stopMainPhysics = (root, preserveThread) => {
    const active = root.__cfxGraphMainPhysics;
    if (!active) return;
    if (active.frame) cancelAnimationFrame(active.frame);
    root.__cfxGraphMainPhysics = null;
    if (!preserveThread) root.dataset.cfxGraphPhysicsThread = 'stopped';
  };
  const pausePhysics = (root) => {
    root.dataset.cfxGraphPhysicsState = 'paused';
    root.__cfxGraphWorker?.worker.postMessage({ type: 'pause' });
    stopWorkerPhysics(root, true); stopMainPhysics(root, true);
    finishLayoutProgress(root);
    if (typeof syncPhysicsControls === 'function') syncPhysicsControls(root);
  };
  const completePhysics = (root, state, ticks, velocity, thread) => {
    root.dataset.cfxGraphPhysicsState = 'stabilized';
    runLayoutQualityPass(root, state);
    const fullState = state.fullState || state;
    if (root.dataset.cfxGraphRendererActive !== 'svg') syncSvgLayout(root, fullState);
    applyLayout(root, fullState);
    const fit = root.__cfxGraphAutoFitOnStabilize && root.__cfxGraphViewportTouched !== true;
    root.__cfxGraphAutoFitOnStabilize = false;
    if (fit) fitViewport(root);
    if (typeof syncPhysicsControls === 'function') syncPhysicsControls(root);
    if (typeof syncPhysicsConfigurator === 'function') syncPhysicsConfigurator(root);
    finishLayoutProgress(root);
    emit(root, 'cfxgraphstabilized', { graphId: attr(root, 'data-cfx-graph-id'), ticks, maxVelocity: velocity, thread });
  };
  // A missing buffer lets the worker allocate one; a returned buffer is transferred back, not copied.
  const postWorkerContinue = (active, positions) => active.worker.postMessage({ type: 'continue', positions }, positions?.buffer ? [positions.buffer] : []);
  const startWorkerPhysics = (root, state, settings) => {
    let url;
    try {
      const file = graphPhysicsWorkerFile && new URL(graphPhysicsWorkerFile, document.baseURI);
      const sameOrigin = file && file.origin !== 'null' && file.origin === document.location.origin;
      // Offline reports and pages using a CDN still use the blob worker.
      url = sameOrigin ? '' : URL.createObjectURL(new Blob([workerPhysicsSource()], { type: 'application/javascript' }));
      const worker = new Worker(url || file.href), active = { worker, url, state, settings, frame: 0, generation: 0, editedNodes: new Map(), pending: null, spare: null, paintedAt: 0, paintMs: 0, measuring: false };
      root.__cfxGraphPerformanceFrameTimestamp = undefined;
      root.__cfxGraphPerformanceFrameCount = 0;
      root.__cfxGraphWorker = active; root.dataset.cfxGraphPhysicsThread = 'worker'; root.dataset.cfxGraphPhysicsAcceleration = physicsAcceleration(state, settings);
      active.unlistenVisibility = listenGraph(root, root.ownerDocument, 'visibilitychange', () => {
        active.measuring = false; active.paintMs = 0;
      });
      const isRunning = () => root.__cfxGraphWorker === active && root.dataset.cfxGraphPhysicsState === 'running';
      // The worker keeps simulating and the page keeps only its latest batch, painted at most once per frame: layout
      // time follows the solver rather than the paint, and nothing queues up in a slow or hidden tab. A painted frame
      // that took longer than a long task (style and layout included) is followed by as long without a paint, so input
      // and other work still get the main thread.
      const paint = timestamp => {
        active.frame = 0;
        if (active.measuring) { active.paintMs = timestamp - active.paintedAt; active.measuring = false; }
        const message = active.pending;
        if (!message || !isRunning()) return;
        if (root.isConnected === false) { pausePhysics(root); return; }
        if (message.type !== 'done' && active.paintMs > 50 && timestamp - active.paintedAt < active.paintMs * 2) { active.frame = requestAnimationFrame(paint); return; }
        active.pending = null;
        const present = (message.generation === active.generation && message.type === 'done') || !graphPrefersReducedMotion(root);
        const renderStarted = performanceClock();
        if (present) updatePhysicsNodes(root, state, message.positions, active.editedNodes, message.generation);
        if (message.generation === active.generation) syncLayoutProgress(root, message.tick);
        // Progress listeners can restore state, replace the run or reheat it synchronously.
        recordStaleWorkerBatch(root, active, message);
        if (!isRunning()) return;
        const current = message.generation === active.generation;
        if (current && message.type === 'done') {
          stopWorkerPhysics(root, true);
          completePhysics(root, state, message.tick, message.maxVelocity, 'worker');
        } else if (present) applyPhysicsFrame(root, state);
        const renderedAt = performanceClock();
        // The next frame's timestamp tells how long this one took to render.
        if (present && root.__cfxGraphWorker === active) { active.paintedAt = timestamp; active.measuring = true; active.frame ||= requestAnimationFrame(paint); }
        active.spare ||= message.positions;
        recordFramePerformance(root, timestamp, renderedAt - renderStarted, 'worker');
        publishPerformance(root, { graphId: attr(root, 'data-cfx-graph-id'), mode: 'physics', tick: message.tick, maxVelocity: message.maxVelocity, acceleration: message.acceleration, overlaps: message.overlaps, communityPushes: message.communityPushes, frameBudget: num(root, 'data-cfx-performance-frame-budget', 16), thread: 'worker', sampleMs: message.sampleMs, sampleTicks: message.sampleTicks, transferBytes: message.positions?.byteLength || 0, stale: !current });
      };
      worker.onmessage = event => {
        if (!isRunning()) return;
        if (root.isConnected === false) { pausePhysics(root); return; }
        const message = event.data || {};
        recordWorkerTransfer(root, message.positions?.byteLength || 0);
        recordStaleWorkerBatch(root, active, message);
        if (active.pending) {
          recordStaleWorkerBatch(root, active, active.pending);
          active.spare = active.pending.positions;
        }
        active.pending = message;
        // Acknowledge every batch, a final one included: a stale completion must leave the worker able to resume.
        postWorkerContinue(active, active.spare); active.spare = null;
        if (!active.frame) active.frame = requestAnimationFrame(paint);
      };
      worker.onerror = () => { root.__cfxGraphWorkerFailed = true; stopWorkerPhysics(root); if (root.dataset.cfxGraphPhysicsState === 'running') startMainPhysics(root, state, settings); };
      worker.postMessage({ type: 'start', ...serializePhysicsState(state), settings, ahead: 4, interval: Math.max(settings.progressInterval, num(root, 'data-cfx-performance-worker-progress-interval', 4)) });
      return true;
    } catch {
      if (!root.__cfxGraphWorker && url) URL.revokeObjectURL(url);
      root.__cfxGraphWorkerFailed = true; stopWorkerPhysics(root); return false;
    }
  };
  const startMainPhysics = (root, state, settings) => {
    stopMainPhysics(root, true);
    root.__cfxGraphPerformanceFrameTimestamp = undefined;
    root.__cfxGraphPerformanceFrameCount = 0;
    const active = { tick: 0, frame: 0, state, settings };
    root.__cfxGraphMainPhysics = active; root.dataset.cfxGraphPhysicsThread = 'main'; root.dataset.cfxGraphPhysicsAcceleration = physicsAcceleration(state, settings);
    const isRunning = () => root.__cfxGraphMainPhysics === active && root.dataset.cfxGraphPhysicsState === 'running';
    const step = (timestamp) => {
      if (!isRunning()) return;
      if (root.isConnected === false) { pausePhysics(root); return; }
      active.tick += 1;
      const frame = physicsTick(root, state, settings, active.tick);
      if (!isRunning()) return;
      syncLayoutProgress(root, active.tick);
      if (!isRunning()) return;
      const renderedAt = performanceClock(); recordFramePerformance(root, Number.isFinite(timestamp) ? timestamp : renderedAt, frame.renderMs, 'main');
      if (!isRunning()) return;
      const canFinish = !root.__cfxGraphDragNodeId && (active.tick >= settings.iterations || frame.maxVelocity <= settings.minVelocity);
      if (canFinish) { root.__cfxGraphMainPhysics = null; completePhysics(root, state, active.tick, frame.maxVelocity, 'main'); return; }
      active.frame = requestAnimationFrame(step);
    };
    active.frame = requestAnimationFrame(step);
  };
  const activePhysicsState = (root) => {
    const fullState = root.__cfxGraphState || graphState(root);
    const nodes = fullState.nodes.filter(node => visible(node.el)), byId = new Map(nodes.map(node => [node.id, node]));
    return { ...fullState, nodes, byId, edges: fullState.edges.filter(edge => visible(edge.el) && byId.has(edge.source.id) && byId.has(edge.target.id)), clusters: fullState.clusters.filter(cluster => visible(cluster.el)), fullState };
  };
  const startPhysics = (root, options) => {
    stopWorkerPhysics(root); stopMainPhysics(root);
    // Any later run ends the first layout's report, even if a guard below declines to restart.
    if (options?.reason !== 'initial-stabilization') finishLayoutProgress(root);
    const state = activePhysicsState(root), base = profile(root);
    const settings = {
      ...base,
      layout: adaptivePhysicsLayout(root, state),
      layoutDirection: attr(root, 'data-cfx-graph-layout-direction') || 'TopToBottom',
      homeGravity: Math.max(0.0003, Math.min(0.004, base.centerGravity * 0.003 + 0.0006)),
      communityGravity: Math.max(0.0002, Math.min(0.0024, base.centerGravity * 0.0015 + 0.00035)),
      communitySeparation: state.nodes.length >= 3000 ? 0.0022 : state.nodes.length >= 1000 ? 0.0032 : 0.005,
      hubSpread: state.nodes.length >= 1000 ? 0.0008 : 0.0014,
      overlapPressure: Math.max(base.avoidOverlap * 0.08, state.nodes.length >= 3000 ? 0.012 : state.nodes.length >= 1000 ? 0.02 : 0.035)
    };
    if (!hasFeature(root, 'RuntimePhysics') || settings.solver === 'None' || settings.solver === 'StaticPrepared' || performanceGate(root)) return false;
    root.__cfxGraphAutoFitOnStabilize = settings.stabilizationFit && options?.fit !== false && hasFeature(root, 'Viewport') && root.__cfxGraphViewportTouched !== true;
    root.dataset.cfxGraphPhysicsState = 'running'; root.dataset.cfxGraphPhysicsReason = options?.reason || 'manual';
    if (options?.reason === 'initial-stabilization') beginLayoutProgress(root, settings.iterations);
    if (canUseWorkerPhysics(root, state) && startWorkerPhysics(root, state, settings)) return true;
    startMainPhysics(root, state, settings); return true;
  };
  const reheatPhysics = (root, reason, options) => {
    if (!hasFeature(root, 'RuntimePhysics')) return false;
    root.dataset.cfxGraphPhysicsReason = reason || 'reheat';
    if (options?.rebuild) return startPhysics(root, { reason, fit: options.fit });
    // A drag during the first layout ends its progress report before the tick counter restarts.
    finishLayoutProgress(root);
    if (root.__cfxGraphWorker) {
      root.dataset.cfxGraphPhysicsState = 'running'; root.__cfxGraphWorker.worker.postMessage({ type: 'reheat', generation: ++root.__cfxGraphWorker.generation });
      if (typeof syncPhysicsControls === 'function') syncPhysicsControls(root); return true;
    }
    if (root.__cfxGraphMainPhysics) {
      root.dataset.cfxGraphPhysicsState = 'running'; root.__cfxGraphMainPhysics.tick = 0;
      if (typeof syncPhysicsControls === 'function') syncPhysicsControls(root); return true;
    }
    return startPhysics(root, { reason, fit: options?.fit });
  };
  const updateDraggedPhysicsNode = (root, node) => {
    const active = root.__cfxGraphWorker;
    if (!active) return;
    active.editedNodes.set(node.id, ++active.generation);
    active.worker.postMessage({ type: 'pin', generation: active.generation, nodeId: node.id, x: node.x, y: node.y });
  };
  const releaseDraggedPhysicsNode = (root, node) => {
    const active = root.__cfxGraphWorker;
    if (!active) return;
    active.editedNodes.set(node.id, ++active.generation);
    active.worker.postMessage({ type: 'release', generation: active.generation, nodeId: node.id, x: node.x, y: node.y, vx: node.vx, vy: node.vy, fixed: node.fixed });
  };
