const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const { Point, identitySvg, getComputedStyle } = require('../helpers/identity-svg');

// The saved page's own window code over a small drawing: 100 by 100 units, so a pixel is one percent of an axis.
const read = name => fs.readFileSync(path.resolve(__dirname, '../../ChartForgeX.Interactivity.Html/Assets/interactive.source', name + '.js'), 'utf8');
const source = ['00-svg-coordinate-precision', '02-shared-tooltip', '42-host-commands', '43-brush-projection', '84-standalone-axis-ticks', '84-standalone-stacks',
  '84-standalone-time-ticks', '84-standalone-viewport', '84-standalone-zoom-policy'].map(read).join('\n');
class Element {
  constructor(dataset = {}, attributes = {}, children = {}) { this.dataset = dataset; this.attrs = attributes; this.children = children; this.style = { removeProperty() {} }; this.muted = false; }
  get attributes() { return Object.entries(this.attrs).map(([name, value]) => ({ name, value })); }
  hasAttribute(name) { return name in this.attrs; }
  getAttribute(name) { return this.attrs[name] ?? null; }
  setAttribute(name, value) { this.attrs[name] = String(value); }
  removeAttribute(name) { delete this.attrs[name]; }
  toggleAttribute(name, on) { if (on) this.attrs[name] = ''; else delete this.attrs[name]; }
  querySelectorAll(selector) { return this.children[selector] || []; }
  querySelector(selector) { return this.querySelectorAll(selector)[0] || null; }
  closest(selector) { return selector.startsWith('.cfx-series-muted') ? this.muted ? this : null : null; }
  matches() { return false; }
  cloneNode() { return new Element(); }
  appendChild() {} insertBefore() {} remove() {} prepend() {}
  getBBox() { return { x: 0, y: 0, width: 10, height: 10 }; }
}
const documentStub = { createElementNS: () => new Element(), createElement: () => ({ getContext: () => null }) };
const lifetimes = { get: () => ({ disposed: false, preparationConnections: {} }) };
const runtime = new Function('DOMPoint', 'getComputedStyle', 'document', 'CSS', 'clamp', 'tooltipNumber', 'livePaint', 'nativeLegendConnected',
  'syncXNavigation', 'syncResetControl', 'refreshKeyboardNavigation', 'resetCrosshair', 'refreshTooltipPosition', 'paintStandaloneAnnotations', 'restoreStandaloneAnnotation', 'chartModels', 'chartFeature', 'capturedCartesianMetadata', 'chartLifetimes', 'hasFeature',
  source + '\nreturn { dataValue, projectBrushSelection, standaloneCaptions, standaloneFixedTicks, captureStandaloneStacks, restackStandaloneView, rescaleStandaloneSeries, paintStandaloneViewport, projectedAxisRatio };')(
  Point, () => ({ ...getComputedStyle(), getPropertyValue: () => '' }), documentStub, { escape: value => value }, (value, low, high) => Math.max(low, Math.min(high, value)), value => value !== undefined && Number.isFinite(Number(value)),
  () => '#000', () => false, () => {}, () => {}, () => {}, () => {}, () => {}, () => {}, () => {}, new Map(), () => null, () => ({}), lifetimes, () => true);

const plot = { x: 0, y: 0, width: 100, height: 100 };
const axis = (minimum, maximum, facts = {}) => ({ minimum, maximum, transformedMinimum: minimum, transformedMaximum: maximum, fullMinimum: minimum, fullMaximum: maximum,
  transformedFullMinimum: minimum, transformedFullMaximum: maximum, scale: 'linear', threshold: 1, reversed: false, displayTicks: [], displayBounds: [], ...facts });
const scaled = (minimum, maximum, scale, forward, facts = {}) => axis(minimum, maximum, { scale, transformedMinimum: forward(minimum), transformedMaximum: forward(maximum),
  transformedFullMinimum: forward(minimum), transformedFullMaximum: forward(maximum), ...facts });

function page(x, y, points, series = [{ kind: 'line' }, { kind: 'line' }]) {
  const svg = Object.assign(new Element(), identitySvg(), { namespaceURI: 'svg' });
  const projection = { horizontal: false, plotBounds: plot, x, y };
  const view = { svg, source: { series, dataProjection: projection }, horizontal: false, categoryAxis: 'x', windows: {}, fits: {}, geometry: [], labels: [], frames: [], annotations: [],
    axes: ['x', 'y'].map(name => ({ name, captionRole: 'axis-' + name + '-label', nodes: [new Element({ cfxRole: 'axis-' + name + '-label' })], display: new Map(), layer: null })),
    clip: { id: 'clip' }, points: points.map(([owner, px, py]) => ({ node: new Element({}), series: owner, axis: 'y', x: px, y: py, visible: null, visibility: { value: '', priority: '' } })) };
  const root = Object.assign(new Element({ cfxPreparedChart: JSON.stringify(view.source) }, {}, { '.cfx-stage svg': [svg] }), { _cfxStandaloneViewport: view, _cfxDataProjection: projection,
    getBoundingClientRect: () => ({ width: 900, height: 600 }) });
  return { root, view };
}

test('hiding a series fits a logarithmic or symmetric-logarithmic axis on its own scale', () => {
  const log10 = Math.log10, negative = value => -Math.log10(-value), symmetric = value => Math.sign(value) * Math.log10(1 + Math.abs(value));
  for (const [y, shown, hidden] of [
    [scaled(1, 1e6, 'logarithmic', log10), [1, 100], 1e6],
    [scaled(-1e6, -1, 'logarithmic', negative, { logarithmicDomain: 'negative' }), [-100, -1], -1e6],
    [scaled(-1e6, 1e6, 'symmetriclogarithmic', symmetric), [1, 1e5], -1e6]]) {
    const { root, view } = page(axis(0, 1), y, [[0, 0, shown[0]], [0, 1, shown[1]], [1, 0, hidden]]);
    view.points[2].node.muted = true;
    runtime.rescaleStandaloneSeries(root);
    const window = view.windows.y, fitted = root._cfxDataProjection.y;
    assert.ok(window.minimum < shown[0] && window.maximum > shown[1], JSON.stringify(window));
    // The values keep a twentieth of their drawn length on each side.
    const ratios = shown.map(value => runtime.projectedAxisRatio(fitted, value));
    assert.ok(Math.abs(ratios[0] - .05 / 1.1) < 1e-9 && Math.abs(ratios[1] - 1.05 / 1.1) < 1e-9, y.scale + ': ' + ratios);
  }
});

test('a brush inside a zoomed window snaps to the ticks on screen', () => {
  const ticks = [0, 20, 40, 60, 80, 100].map(value => ({ value, text: String(value) }));
  const { root, view } = page(axis(0, 100, { captions: 'compact', displayTicks: ticks }), axis(0, 1), [[0, 0, 0], [0, 100, 1]]);
  view.windows = { x: { minimum: 40, maximum: 60 } };
  runtime.paintStandaloneViewport(root);
  const drawn = view.axes[0].currentTicks.map(tick => tick.value), at = value => (value - 40) * 5;
  assert.ok(drawn.length > 2, String(drawn));
  const brush = (from, to) => runtime.projectBrushSelection(root, { left: at(from), right: at(to), top: 10, bottom: 90 }).data.range.x;
  assert.deepEqual(brush(47, 51), [Math.max(...drawn.filter(value => value <= 47)), Math.min(...drawn.filter(value => value >= 51))]);
  // Past the last tick a brush reaches the window's own end, and a restored window returns to the captured ticks.
  assert.deepEqual(brush(40, 60), [40, 60]);
  view.windows = {}; runtime.paintStandaloneViewport(root);
  assert.deepEqual(root._cfxDataProjection.x.displayTicks, ticks);
  assert.deepEqual(JSON.parse(root.dataset.cfxPreparedChart).dataProjection.x.displayTicks, ticks);
});

test('a caption thinned on a narrow page still names the end of a brush', () => {
  const stages = values => values.map((value, index) => ({ value, text: 'Stage ' + index }));
  for (const x of [axis(0, 4, { displayTicks: stages([0, 1, 2, 3, 4]) }), axis(0, 4, { displayTicks: stages([0, 1, 2, 3, 4]), tickStep: 1 }),
    scaled(1, 1e4, 'logarithmic', Math.log10, { displayTicks: stages([1, 10, 100, 1000, 10000]) })]) {
    const { root, view } = page(x, axis(0, 1), [[0, x.minimum, 0], [0, x.maximum, 1]]);
    root.getBoundingClientRect = () => ({ width: 320, height: 300 });
    runtime.paintStandaloneViewport(root);
    assert.ok(view.axes[0].layer, 'a narrow page draws its own captions');
    assert.equal(runtime.projectBrushSelection(root, { left: 5, right: 20, top: 10, bottom: 90 }).data.rangeLabel, 'Stage 0 – Stage 1', x.scale);
    assert.deepEqual(root._cfxDataProjection.x.displayTicks, x.displayTicks);
  }
});

test('a narrow page publishes the axis its data reads and the instants of its ticks', () => {
  const secondary = axis(1000, 2000), day = 46083, x = axis(day, day + 3, { scale: 'time', displayTicks: [0, 1, 2, 3].map(offset => ({ value: day + offset, text: 'Day ' + offset })) });
  const { root, view } = page(x, secondary, [[0, day, 1200], [0, day + 3, 1800]]);
  Object.assign(view.source, { xProjection: x, yProjection: axis(0, 10), secondaryYProjection: secondary });
  root.getBoundingClientRect = () => ({ width: 320, height: 300 });
  const drawn = () => [root._cfxDataProjection, JSON.parse(root.dataset.cfxPreparedChart).dataProjection];
  runtime.paintStandaloneViewport(root);
  assert.ok(view.published, 'a narrow page publishes its own ticks');
  for (const { x: time, y } of drawn()) {
    assert.deepEqual([y.minimum, y.maximum, y.fullMinimum, y.fullMaximum], [1000, 2000, 1000, 2000]);
    for (const tick of [...time.displayTicks, ...time.displayBounds]) assert.equal(tick.instant, runtime.dataValue(tick.value, true));
  }
  // The primary axis keeps its own full domain beside it, and a window of the secondary axis reaches the brush.
  assert.deepEqual([root.dataset.cfxPreparedChart].map(json => JSON.parse(json).yProjection.fullMaximum), [10]);
  view.windows = { secondaryY: { minimum: 1200, maximum: 1600 } }; runtime.paintStandaloneViewport(root);
  for (const { y } of drawn()) assert.deepEqual([y.minimum, y.maximum], [1200, 1600]);
});

test('zoomed ticks at large values stay distinct and name themselves', () => {
  const captured = { displayTicks: [{ value: 1e12, text: '1000B' }, { value: 1e6, text: '1M' }] };
  assert.deepEqual(runtime.standaloneCaptions(captured, [1000001, 1000002, 1000003, 1000004, 1000005], 1), ['1,000,001', '1,000,002', '1,000,003', '1,000,004', '1,000,005']);
  assert.deepEqual(runtime.standaloneCaptions(captured, [1000, 1250, 1500], 250), ['1,000', '1,250', '1,500']);
  const ticks = runtime.standaloneFixedTicks(axis(1e12, 1e12 + 4, { tickStep: 1 }));
  assert.deepEqual(ticks, [1e12, 1e12 + 1, 1e12 + 2, 1e12 + 3, 1e12 + 4]);
  assert.equal(new Set(runtime.standaloneCaptions(captured, ticks, 1)).size, 5);
  // Decimal steps still lose their binary noise, at any magnitude.
  assert.deepEqual(runtime.standaloneFixedTicks(axis(0, .3, { tickStep: .1 })), [0, .1, .2, .3]);
  assert.deepEqual(runtime.standaloneFixedTicks(axis(0, 3e-18, { tickStep: 1e-18 })), [0, 1e-18, 2e-18, 3e-18]);
  // A step smaller than the distance between two representable values cannot repeat its ticks.
  const coarse = runtime.standaloneFixedTicks(axis(1e16, 1e16 + 4, { tickStep: 1 }));
  assert.deepEqual(coarse, [1e16, 1e16 + 2, 1e16 + 4]);
});

test('hiding a series near the smallest numbers keeps a logarithmic axis above zero', () => {
  const { root, view } = page(axis(0, 1), scaled(1e-300, 1e210, 'logarithmic', Math.log10), [[0, 0, 1e-300], [0, 1, 1e200], [1, 0, 1e210]]);
  view.points[2].node.muted = true;
  runtime.rescaleStandaloneSeries(root);
  const fitted = root._cfxDataProjection.y, ratios = [1e-300, 1e200].map(value => runtime.projectedAxisRatio(fitted, value));
  assert.ok(fitted.minimum > 0 && ratios[0] >= 0 && ratios[0] < .1 && ratios[1] > .9 && ratios[1] <= 1, JSON.stringify([view.windows.y, ratios]));
});

const stacked = (series, x, y, facts) => [series, x, y, { cfxX: String(x), cfxY: String(y), cfxSeries: String(series), cfxStackGroup: '', cfxBase: '0', ...facts }];
function stackPage(points, kind = 'bar') {
  const { root, view } = page(axis(0, 1), axis(0, 100), points, [{ kind }, { kind }, { kind }]);
  view.points.forEach((point, index) => { point.node.dataset = points[index][3]; });
  view.stacks = runtime.captureStandaloneStacks(view);
  return { root, view };
}

// ChartStackPositionTests renders the same charts and pins the positions this fixture says native layout writes.
const positions = JSON.parse(fs.readFileSync(path.resolve(__dirname, 'fixtures/stack-positions.json'), 'utf8'));
for (const sample of positions) test('a restacked page groups bars as native layout does: ' + sample.name, () => {
  const { view } = stackPage(sample.series.flatMap((points, series) => points.map(([x, y], index) => stacked(series, x, y,
    { cfxRenderedY: String(y), cfxStackEnd: String(y), cfxStackTotal: String(y), cfxStackSourceTotal: String(y), ...(sample.positions[series][index] === null ? {} : { cfxStackPosition: sample.positions[series][index] }) }))));
  assert.equal(view.stacks.columns.length, sample.columns);
  // Without its first series, each remaining bar stands on the baseline.
  view.points.filter(point => point.series === 0).forEach(point => { point.node.muted = true; }); runtime.restackStandaloneView(view);
  assert.ok(view.stacks.members.filter(member => member.series === 1).every(member => member.now.base === 0 && member.now.end === member.source));
});

// The pointer readout over the same bars, with the page helpers that only paint or name rows left out.
const sharedReadout = (() => {
  const names = ['tooltipNumber', 'modelled', 'modelGroups', 'isInteractiveTarget', 'pointerTargetPaint', 'sourcePointIndex', 'seriesKey', 'seriesLabel', 'tooltipSolidColour', 'paintColour',
    'capturedText', 'numericFactText', 'categoryReadoutText', 'differenceTooltipRows', 'dimensionTooltipRows', 'tooltipValueText', 'tooltipNumberText', 'rowName', 'renderTooltipContent'];
  const groups = (nodes, keys) => nodes.reduce((map, node) => { keys(node).forEach(key => map.set(key, [...map.get(key) || [], node])); return map; }, new Map());
  return new Function(...names, read('00-svg-coordinate-precision') + '\n' + read('02-shared-tooltip') + '\nreturn renderSharedXTip;')(
    value => value !== undefined && Number.isFinite(Number(value)), (root, key, create) => create(), groups, () => true, () => ({ colour: '#000' }), () => 0, () => '', () => '', () => '', () => '',
    () => '', () => '', () => '', () => null, () => [], () => '', (node, value) => value, () => 'Total', (tip, title, content) => content);
})();
for (const sample of positions) test('a readout adds the bars of one stack: ' + sample.name, () => {
  const bars = [], svg = { querySelectorAll: () => bars, getAttribute: () => null }, place = (series, index) => sample.positions[series][index] ?? 'x' + sample.series[series][index][0];
  sample.series.forEach((points, series) => points.forEach(([x, y], index) => bars.push({ place: place(series, index), y, closest: selector => selector === 'svg' ? svg : null,
    dataset: { cfxKind: 'bar', cfxX: String(x), cfxY: String(y), cfxSeries: String(series), cfxStackGroup: '', cfxStackTotal: '0', cfxStackEnd: String(y),
      ...(sample.positions[series][index] === null ? {} : { cfxStackPosition: sample.positions[series][index] }) } })));
  for (const bar of bars) assert.equal(sharedReadout({}, bar, {}).find(row => row.total).value, bars.filter(item => item.place === bar.place).reduce((sum, item) => sum + item.y, 0));
});

test('normalized shares too small to draw return when the large one is hidden', () => {
  const { view } = stackPage([1e20, 1, 1].map((value, index) => stacked(index, 0, value, { cfxBase: index ? '100' : '0', cfxRenderedY: index ? '0' : '100', cfxStackEnd: '100',
    cfxStackTotal: '100', cfxStackSourceTotal: '1e20', cfxNormalizedTo: '100' })));
  view.points[0].node.muted = true; runtime.restackStandaloneView(view);
  assert.deepEqual(view.stacks.members.map(member => member.now.end), [0, 50, 100]);
});

test('normalized stacks of very large values restack to finite shares', () => {
  const large = 4e306;
  const { view } = stackPage([0, 1, 2].map(index => stacked(index, 0, large, { cfxBase: String(index * 25), cfxRenderedY: '25', cfxStackEnd: String(index * 25 + 25),
    cfxStackTotal: '100', cfxStackSourceTotal: String(4 * large), cfxNormalizedTo: '100' })));
  view.points[0].node.muted = true; runtime.restackStandaloneView(view);
  assert.deepEqual(view.stacks.members.map(member => member.now.end), [0, 50, 100]);
});

test('toggling a long stacked area reads its members a fixed number of times', () => {
  const cost = count => {
    const rows = [];
    for (let series = 0; series < 2; series++) for (let x = 0; x < count; x++) rows.push(stacked(series, x / count, 5, { cfxBase: String(series * 5), cfxRenderedY: '5', cfxStackEnd: String(series * 5 + 5), cfxStackTotal: '10', cfxStackSourceTotal: '10' }));
    const { view } = stackPage(rows, 'stackedarea');
    view.points.forEach(point => { point.interiors = [[point.x * 100, 90, 1]]; });
    let reads = 0;
    view.stacks.members.forEach(member => { const { category, series } = member;
      Object.defineProperty(member, 'category', { get() { reads++; return category; } }); Object.defineProperty(member, 'series', { get() { reads++; return series; } }); });
    view.points[0].node.muted = true; runtime.restackStandaloneView(view);
    return reads;
  };
  // Four times the observations may cost a search step more each, not four times as much each.
  assert.ok(cost(800) / cost(200) < 6, cost(200) + ' then ' + cost(800));
});

test('an instant reads as the whole millisecond .NET reads it as', () => {
  assert.equal(runtime.dataValue('46023.000023148146', true), new Date(Date.UTC(2026, 0, 1, 0, 0, 2)).toISOString());
  assert.equal(runtime.dataValue(46023.5, true), '2026-01-01T12:00:00.000Z');
});
