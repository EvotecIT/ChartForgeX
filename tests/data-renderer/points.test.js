'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

// The parts share the renderer's closure, so they are read as one script with the few names they take from the others.
const assets = path.join(__dirname, '../../ChartForgeX.Interactivity.Html/Assets');
const source = ['cfx-renderer.01-points.js', 'cfx-renderer.01-scatter.js'].map(name => fs.readFileSync(path.join(assets, name), 'utf8')).join('');
const runtime = vm.runInNewContext('(() => { const paths = new Set(["line", "area", "stacked-area"]);' + source
  + 'return { columnSamples, lineReader, pointReader, pointOrder, checkSize }; })()');
const plain = value => value === null ? null : Array.from(value);

test('A column keeps its first, last, lowest and highest sample and both sides of a gap', () => {
  const values = [5, 1, 9, 4, 3, null, null, 6, 2, 8];
  assert.deepEqual(plain(runtime.columnSamples([values], 0, 9, () => 0)), [0, 1, 2, 4, 5, 6, 7, 9]);
  assert.deepEqual(plain(runtime.columnSamples([[1, 2, 3, 4], [4, 9, 3, 1]], 0, 3, () => 0)), [0, 1, 3]);
});

test('A spike survives in 100,000 samples at any width', () => {
  const values = Array.from({ length: 100000 }, (_, index) => index % 5);
  values[61803] = 900; values[27182] = -900;
  for (const width of [80, 1111, 4000]) {
    const kept = runtime.columnSamples([values], 0, 99999, index => Math.floor(index / 100000 * width));
    assert.ok(kept.includes(61803) && kept.includes(27182) && kept[0] === 0 && kept.at(-1) === 99999);
    assert.ok(kept.length <= width * 4);
  }
});

test('The nearest line observation is the one a scan of everything finds', () => {
  const values = Array.from({ length: 5000 }, (_, index) => index % 11 === 0 ? null : (index * 7919) % 300);
  const x = at => at / 5, y = (_, at) => values[at];
  const reader = runtime.lineReader({ series: [{ id: 'a', values }], categories: [] }, 100, 4800, x, y);
  for (const [px, py] of [[0, 10], [20, 40], [333.3, 150], [612.1, 280], [959, 5], [2000, 10]]) {
    let best = null, reach = 24;
    for (let at = 100; at <= 4800; at++) {
      const distance = values[at] === null ? Infinity : Math.hypot(x(at) - px, values[at] - py);
      if (distance < reach) { reach = distance; best = at; }
    }
    assert.deepEqual(plain(reader.nearest(px, py, 24)), best === null ? null : [0, best]);
  }
});

test('The nearest scatter point is exact, and keys read points from left to right', () => {
  let seed = 1;
  const random = () => (seed = seed * 16807 % 2147483647) / 2147483647;
  const series = [0, 1].map(index => ({ id: 's' + index, x: Array.from({ length: 4000 }, () => random() * 900), values: Array.from({ length: 4000 }, (_, at) => at % 9 ? random() * 300 : null) }));
  const data = { type: 'scatter', series }, reader = runtime.pointReader(data, (index, at) => series[index].x[at], (index, at) => series[index].values[at]);
  for (let probe = 0; probe < 200; probe++) {
    const px = random() * 1000 - 50, py = random() * 400 - 50, found = reader.nearest(px, py, 24);
    let reach = 24;
    series.forEach(item => item.x.forEach((x, at) => { if (item.values[at] !== null) reach = Math.min(reach, Math.hypot(x - px, item.values[at] - py)); }));
    assert.equal(found === null ? 24 : Math.hypot(series[found[0]].x[found[1]] - px, series[found[0]].values[found[1]] - py), reach);
  }
  const read = [];
  for (let at = reader.first(); at; at = reader.step(at, 'ArrowRight')) read.push(at);
  assert.equal(read.length, series.reduce((sum, item) => sum + item.values.filter(value => value !== null).length, 0));
  assert.ok(read.every(([index, at], step) => !step || read[step - 1][0] < index || read[step - 1][0] === index && series[index].x[read[step - 1][1]] <= series[index].x[at]));
  assert.deepEqual(plain(reader.step(reader.first(), 'End')), plain(read.at(-1)));
  assert.equal(reader.step(read.at(-1), 'ArrowRight'), null);
  assert.deepEqual(plain(reader.step(read.at(-1), 'Home')), plain(read[0]));
});

test('Points with one x, or a span near the end of the number range, still have an order', () => {
  for (const x of [[3, 3, 3], [-8e307, 8e307, 0], [5e-324, 0, 0]]) {
    const { points } = runtime.pointOrder({ x, values: [1, 2, 3] });
    assert.deepEqual(plain(points).sort(), [0, 1, 2]);
    assert.ok(points.every((at, rank) => !rank || x[points[rank - 1]] <= x[at]));
  }
});

test('Only types that draw what fits take more than 10,000 observations', () => {
  runtime.checkSize('line', 250000, 4);
  runtime.checkSize('scatter', 100000, 10);
  runtime.checkSize('scatter', 250000, 5, 250004); // Series may differ in length.
  runtime.checkSize('column', 10000, 32);
  for (const size of [['line', 250001, 1], ['line', 100000, 11], ['scatter', 250001, 1], ['column', 10001, 1], ['line', 10, 33], ['line', 10, 0]])
    assert.throws(() => runtime.checkSize(...size), /ChartForgeX: at most/);
});
