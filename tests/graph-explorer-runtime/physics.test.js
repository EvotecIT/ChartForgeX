const assert = require('node:assert/strict');
const vm = require('node:vm');
const test = require('node:test');

const { graphRuntimeSource } = require('../helpers/graph-runtime-source');
const code = graphRuntimeSource('this.api = { workerPhysicsSource, serializePhysicsState, physicsNodeRadius, applyOverlapPressure, profile, startWorkerPhysics, stopWorkerPhysics, updatePhysicsNodes, updateDraggedPhysicsNode, releaseDraggedPhysicsNode, graphVirtualElement, webGlUpload };');

function runtime(workerFile = '', page = 'https://report.test/report.html') {
  const frames = new Map();
  let sequence = 0;
  const workers = [];
  const context = vm.createContext({
    document: { readyState: 'loading', addEventListener() {}, currentScript: { getAttribute: () => workerFile }, baseURI: page, location: new URL(page) }, window: {},
    Worker: class { constructor(url) { this.url = url; this.messages = []; workers.push(this); } postMessage(message) { this.messages.push(message); } terminate() { this.stopped = true; } },
    Blob: class {}, URL: class extends URL { static createObjectURL() { return 'blob:test'; } static revokeObjectURL() {} },
    requestAnimationFrame: callback => { frames.set(++sequence, callback); return sequence; },
    cancelAnimationFrame: id => frames.delete(id), performance: { now: () => 0 },
    CustomEvent: class { constructor(type, options) { this.type = type; this.detail = options.detail; } }
  });
  vm.runInContext(code, context);
  const root = context.api.graphVirtualElement('root', {}, []);
  root.dataset = { cfxGraphPhysicsState: 'running', cfxGraphRendererActive: 'canvas' };
  root.isConnected = true;
  root.querySelector = () => null;
  root.querySelectorAll = () => [];
  root.dispatchEvent = () => true;
  return { api: context.api, root, frames, workers, flush: () => { const work = [...frames.values()]; frames.clear(); work.forEach(callback => callback(16)); } };
}

test('external worker files are used on the page origin and blob workers preserve CDN and offline reports', () => {
  for (const [page, file, expected] of [
    ['https://report.test/report.html', 'assets/worker.js', 'https://report.test/assets/worker.js'],
    ['https://report.test/report.html', 'https://assets.test/worker.js', 'blob:test'],
    ['file:///reports/report.html', 'assets/worker.js', 'blob:test']
  ]) {
    const host = runtime(file, page);
    assert.equal(host.api.startWorkerPhysics(host.root, { nodes: [], edges: [] }, host.api.profile(host.root)), true);
    assert.equal(host.workers[0].url, expected);
  }
});

function solver(ahead, iterations = 100) {
  const host = runtime();
  const messages = [], timers = [];
  const self = { postMessage: (message, transfer) => {
      const delivered = structuredClone(message, { transfer });
    assert.equal(message.positions.byteLength, 0);
    messages.push({ message: delivered });
  } };
  vm.runInNewContext(host.api.workerPhysicsSource(), { self, setTimeout: fn => { timers.push(fn); return timers.length; }, clearTimeout() {}, Float64Array, Date });
  const settings = { ...host.api.profile(host.root), iterations, minVelocity: -1 };
  const state = host.api.serializePhysicsState({ nodes: [{ el: host.api.graphVirtualElement('node', {}, []), id: 'a', x: 1, y: 2, vx: 0, vy: 0, fixed: true, size: 10 }], edges: [] });
  self.onmessage({ data: { type: 'start', interval: 1, ahead, settings, ...state } });
  return { self, timers, messages };
}

test('worker transfers positions and waits for acknowledgement before producing another batch', () => {
  const worker = solver();
  worker.timers.shift()();
  assert.equal(worker.messages.length, 1);
  const { message } = worker.messages[0];
  assert.equal(message.type, 'progress');
  assert.equal(message.nodes, undefined);
  assert.deepEqual([...message.positions], [1, 2, 0, 0, 1]);
  assert.equal(worker.timers.length, 0);
  worker.self.onmessage({ data: { type: 'continue', positions: message.positions } });
  assert.equal(worker.timers.length, 1);
  worker.timers.shift()();
  assert.equal(worker.messages.length, 2);
});

test('worker runs a bounded number of batches ahead of acknowledgement and reuses returned buffers', () => {
  const worker = solver(3);
  for (let index = 0; index < 3; index++) worker.timers.shift()();
  assert.equal(worker.messages.length, 3);
  assert.equal(worker.timers.length, 0);
  const returned = worker.messages[0].message.positions;
  worker.self.onmessage({ data: { type: 'continue', positions: returned } });
  worker.timers.shift()();
  assert.equal(worker.messages.length, 4);
  assert.equal(worker.timers.length, 0);
  assert.equal(returned.byteLength, 0);
});

test('drag updates received while a batch is outstanding survive acknowledgement', () => {
  const worker = solver();
  worker.timers.shift()();
  worker.self.onmessage({ data: { type: 'pin', nodeId: 'a', x: 90, y: 80, generation: 1 } });
  assert.equal(worker.timers.length, 0);
  worker.self.onmessage({ data: { type: 'continue', positions: worker.messages[0].message.positions } });
  worker.timers.shift()();
  assert.equal(worker.messages[1].message.generation, 1);
  assert.deepEqual([...worker.messages[1].message.positions].slice(0, 2), [90, 80]);
});

test('a held drag idles at its iteration limit until the worker receives release', () => {
  const worker = solver(4, 2);
  worker.self.onmessage({ data: { type: 'pin', nodeId: 'a', x: 90, y: 80, generation: 1 } });
  const acknowledge = () => {
    worker.timers.shift()();
    worker.self.onmessage({ data: { type: 'continue', positions: worker.messages.at(-1).message.positions } });
  };
  acknowledge();
  acknowledge();
  assert.deepEqual(worker.messages.map(({ message }) => [message.type, message.tick]), [['progress', 1], ['progress', 2]]);
  assert.equal(worker.timers.length, 0);
  worker.self.onmessage({ data: { type: 'release', nodeId: 'a', x: 90, y: 80, generation: 2 } });
  acknowledge();
  acknowledge();
  assert.equal(worker.messages.at(-1).message.type, 'done');
  assert.equal(worker.messages.at(-1).message.generation, 2);
  assert.equal(worker.timers.length, 0);
});

test('stale completion cannot overwrite a dragged node or stop the active simulation', () => {
  const host = runtime();
  const node = { el: host.api.graphVirtualElement('graph-node', {}, []), id: 'a', x: 90, y: 80, vx: 0, vy: 0, fixed: true };
  const state = { nodes: [node], edges: [] };
  host.api.startWorkerPhysics(host.root, state, host.api.profile(host.root));
  host.api.updateDraggedPhysicsNode(host.root, node);
  const worker = host.workers[0];
  worker.onmessage({ data: { type: 'done', generation: 0, positions: new Float64Array([1, 2, 0, 0, 1]) } });
  assert.equal(host.frames.size, 1);
  host.flush();
  assert.equal(node.x, 90);
  assert.equal(host.root.dataset.cfxGraphPhysicsState, 'running');
  assert.equal(worker.messages.at(-1).type, 'continue');
  host.api.stopWorkerPhysics(host.root);
  assert.equal(worker.stopped, true);
});

test('stopping physics cancels a pending paint and detached roots stop their workers', () => {
  const host = runtime();
  const state = { nodes: [], edges: [] };
  host.api.startWorkerPhysics(host.root, state, host.api.profile(host.root));
  const worker = host.workers[0];
  worker.onmessage({ data: { type: 'progress', generation: 0, positions: new Float64Array() } });
  host.api.stopWorkerPhysics(host.root);
  assert.equal(host.frames.size, 0);
  host.api.startWorkerPhysics(host.root, state, host.api.profile(host.root));
  host.root.isConnected = false;
  host.workers[1].onmessage({ data: { type: 'progress', generation: 0, positions: new Float64Array() } });
  assert.equal(host.workers[1].stopped, true);
  assert.equal(host.frames.size, 0);
});

test('worker batches coalesce to one paint per frame while the worker keeps simulating', () => {
  const host = runtime();
  host.root.setAttribute('data-cfx-graph-features', 'PerformanceTelemetry');
  const node = { el: host.api.graphVirtualElement('graph-node', {}, []), id: 'a', x: 0, y: 0, vx: 0, vy: 0, fixed: false };
  host.api.startWorkerPhysics(host.root, { nodes: [node], edges: [] }, host.api.profile(host.root));
  const worker = host.workers[0], continues = () => worker.messages.filter(message => message.type === 'continue');
  const batch = (x, generation) => ({ data: { type: 'progress', generation, positions: new Float64Array([x, x + 1, 0, 0, 0]) } });
  worker.onmessage(batch(1, 0));
  host.api.updateDraggedPhysicsNode(host.root, node);
  worker.onmessage(batch(2, 1));
  worker.onmessage(batch(3, 1));
  // Every batch is acknowledged at once, so the solver never waits for a paint; only one frame is requested.
  assert.equal(continues().length, 3);
  assert.equal(host.frames.size, 1);
  // A dropped batch's buffer goes back to the worker instead of a new allocation.
  assert.equal(continues()[1].positions[0], 1);
  host.flush();
  assert.deepEqual([node.x, node.y], [3, 4]);
  assert.equal(host.root.dataset.cfxGraphPerformanceWorkerTransferBytes, '120');
  assert.equal(host.root.dataset.cfxGraphPerformanceStaleWorkerUpdates, '1');
  // One more frame measures how long the painted one took; with nothing pending it paints nothing.
  assert.equal(host.frames.size, 1);
  host.flush();
  assert.equal(host.frames.size, 0);
  assert.deepEqual([node.x, node.y], [3, 4]);
  host.api.stopWorkerPhysics(host.root);
});

test('restarting physics begins a fresh frame cadence window after idle', () => {
  const host = runtime();
  host.root.__cfxGraphPerformanceFrameTimestamp = 100;
  host.root.__cfxGraphPerformanceFrameCount = 25;
  host.api.startWorkerPhysics(host.root, { nodes: [], edges: [] }, host.api.profile(host.root));
  assert.equal(host.root.__cfxGraphPerformanceFrameTimestamp, undefined);
  assert.equal(host.root.__cfxGraphPerformanceFrameCount, 0);
  host.api.stopWorkerPhysics(host.root);
});

test('WebGL reuses capacity and uploads only live values when the visible scene shrinks', () => {
  const host = runtime();
  const allocations = [], writes = [];
  let bound;
  const gl = {
    ARRAY_BUFFER: 1, DYNAMIC_DRAW: 2, FLOAT: 3,
    bindBuffer: (_, buffer) => { bound = buffer; },
    bufferData: (_, bytes) => allocations.push([bound, bytes]),
    bufferSubData: (_, offset, data) => writes.push([bound, offset, [...data]]),
    enableVertexAttribArray() {}, vertexAttribPointer() {}, uniform1i() {}
  };
  const renderer = { gl, positionBuffer: 'p', colorBuffer: 'c' };
  host.api.webGlUpload(renderer, [1, 2, 3, 4], [1, 0, 0, 1, 0, 1, 0, 1]);
  assert.equal(allocations.length, 2);
  const staging = renderer.uploads.position.data;
  host.api.webGlUpload(renderer, [7, 8], [0, 0, 1, 1]);
  assert.equal(allocations.length, 2);
  assert.equal(renderer.uploads.position.data, staging);
  assert.deepEqual(writes.slice(-2), [['p', 0, [7, 8]], ['c', 0, [0, 0, 1, 1]]]);
  host.api.webGlUpload(renderer, Array(130).fill(2), Array(260).fill(1));
  assert.equal(allocations.length, 4);
  assert.ok(renderer.uploads.position.data.length >= 130);
});

test('continuous dragging presents neighbors while protecting newly edited and released nodes', () => {
  const host = runtime();
  const dragged = { el: host.api.graphVirtualElement('graph-node', {}, []), id: 'a', x: 90, y: 80, vx: 0, vy: 0, fixed: true };
  const neighbor = { el: host.api.graphVirtualElement('graph-node', {}, []), id: 'b', x: 0, y: 0, vx: 0, vy: 0, fixed: false };
  const state = { nodes: [dragged, neighbor], edges: [] };
  host.api.startWorkerPhysics(host.root, state, host.api.profile(host.root));
  const worker = host.workers[0];
  for (let generation = 0; generation < 3; generation++) {
    worker.onmessage({ data: { type: 'progress', generation,
      positions: new Float64Array([1, 2, 0, 0, 1, generation + 10, generation + 20, 0, 0, 0]) } });
    host.api.updateDraggedPhysicsNode(host.root, dragged);
    host.flush();
    assert.equal(dragged.x, 90);
    assert.equal(neighbor.x, generation + 10);
  }
  dragged.fixed = false;
  host.api.releaseDraggedPhysicsNode(host.root, dragged);
  worker.onmessage({ data: { type: 'done', generation: 3,
    positions: new Float64Array([1, 2, 0, 0, 1, 40, 50, 0, 0, 0]) } });
  host.flush();
  assert.equal(dragged.x, 90);
  assert.equal(dragged.fixed, false);
  assert.equal(neighbor.x, 40);
  assert.equal(host.root.dataset.cfxGraphPhysicsState, 'running');
  host.api.stopWorkerPhysics(host.root);
});

test('reduced motion hides intermediate worker positions but presents the final state', () => {
  const host = runtime();
  host.root.setAttribute('data-cfx-graph-reduced-motion', 'true');
  const node = { el: host.api.graphVirtualElement('node', {}, []), id: 'a', x: 1, y: 2, homeX: 1, homeY: 2, vx: 0, vy: 0, fixed: true, size: 8 };
  const state = { nodes: [node], edges: [], clusters: [], byId: new Map([['a', node]]) };
  host.api.startWorkerPhysics(host.root, state, host.api.profile(host.root));
  const worker = host.workers[0];
  worker.onmessage({ data: { type: 'progress', generation: 0, positions: new Float64Array([90, 80, 0, 0, 1]) } });
  host.flush();
  assert.equal(node.x, 1);
  assert.equal(worker.messages.at(-1).type, 'continue');
  worker.onmessage({ data: { type: 'done', generation: 0, positions: new Float64Array([100, 200, 0, 0, 1]) } });
  host.flush();
  assert.equal(node.x, 100);
  assert.equal(node.y, 200);
  assert.equal(host.root.dataset.cfxGraphPhysicsState, 'stabilized');
  assert.equal(worker.stopped, true);
});

// A small moving graph must reserve secondary captions and badges just as
// deliberate layout separation does; the worker receives those same bounds.
test('structural overlap pressure protects secondary captions and badges in main and worker physics', () => {
  for (const details of [{ secondaryLabel: '4 sites · 18 workloads' }, { badge: '+12345678901234567890' }]) {
    const host = runtime();
    const makeNode = (id, x) => ({ el: host.api.graphVirtualElement('node', {}, []), id, label: 'EU', shape: 'circle',
      x, y: 200, homeX: x, homeY: 200, vx: 0, vy: 0, fixed: false, size: 8, ...details });
    const nodes = [makeNode('a', 100), makeNode('b', 170)];
    const settings = { linkDistance: 70, overlapPressure: .08, avoidOverlap: 1 };
    const serialized = host.api.serializePhysicsState({ nodes, edges: [] });
    const worker = { self: {}, setTimeout() {}, clearTimeout() {}, Float64Array, Date };
    vm.runInNewContext(host.api.workerPhysicsSource() + '\nthis.pressure = applyOverlapPressure;', worker);
    assert.ok(host.api.applyOverlapPressure(nodes, settings) > 0, 'painted details require separation');
    assert.ok(nodes[0].vx < 0 && nodes[1].vx > 0);
    assert.ok(worker.pressure(serialized.nodes, settings) > 0);
    for (let i = 0; i < nodes.length; i++) {
      assert.equal(serialized.nodes[i].vx, nodes[i].vx);
      assert.equal(serialized.nodes[i].vy, nodes[i].vy);
    }
    assert.ok(host.api.physicsNodeRadius(nodes[0], false) < 20, 'mark-only large-graph policy stays independent');
  }
});
