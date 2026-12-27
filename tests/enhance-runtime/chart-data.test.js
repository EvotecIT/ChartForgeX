const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');

const source = fs.readFileSync(path.resolve(__dirname, '../../ChartForgeX.Interactivity.Html/Assets/cfx-chart-data.js'), 'utf8');

// A width set with one block, as far as the reader looks at it.
function read(block, CfxEnhance) {
  const warnings = [], window = { CfxEnhance, console };
  const original = console.warn;
  console.warn = text => warnings.push(text);
  try {
    new Function('window', source)(window);
    const script = { textContent: typeof block === 'string' ? block : JSON.stringify(block) };
    const set = { closest: () => set, querySelector: () => block == null ? null : script };
    return { data: window.CfxEnhance.data(set), again: window.CfxEnhance.data(set), api: window.CfxEnhance, warnings };
  } finally { console.warn = original; }
}
const base = { v: 1, k: 'series', n: 'Chart', total: 3, x: { kind: 'category' } };

test('values, texts, gaps and missing samples are told apart', () => {
  const { data } = read({ ...base, f: [['', ' ms', 1, 0, 1]], t: ['A', 'B', 'C', 'odd'], gap: 'No data',
    xs: [{ s: 1, u: 1, d: [[1, 2]], t: [0, 1, 2] }, { s: 2, u: 1, d: [1], t: [1, 2] }],
    s: [{ key: 'a', name: 'First', kind: 'Line', e: 1, y: [79, null, 1234], t: [-1, 3] }, { key: 'b', name: 'Second', kind: 'Line', x: 1, y: [1, 2] }] });
  const rows = data.rows();
  assert.deepEqual(rows.map(row => row.text), ['A', 'B', 'C']);
  assert.deepEqual(rows[0].cells, [{ value: 7.9, text: '7.9 ms' }, undefined]);
  assert.deepEqual(rows[1].cells, [null, { value: 1, text: '1 ms' }]);
  assert.deepEqual(rows[2].cells[0], { value: 123.4, text: 'odd' });
  assert.deepEqual(data.rows(1).map(row => row.text), ['A']);
  assert.equal(data.series[0].points, 2);
});

test('number rules shift, group and keep their decimals', () => {
  const { data } = read({ ...base, f: [['€', '', 2, 3, 0, ',', ' ']], xs: [{ s: 1, u: 1, d: [1], t: [0, 0] }], t: ['x'], s: [{ key: 'a', name: 'A', kind: 'Line', y: [-1234.5, 0] }] });
  assert.deepEqual(data.rows().map(row => row.cells[0].text), ['€-1 234 500,00', '€0,00']);
});

test('time rows are newest first and repeated hours keep their offset', () => {
  const start = Date.UTC(2026, 9, 25, 0, 30);
  const { data } = read({ ...base, x: { kind: 'time', zone: 'CET', p: ['E.N.Y H:m', 'E.N.Y H:m:s'], o: [[0, 120], [Date.UTC(2026, 9, 25, 1), 60]] }, f: [['', '', 0]],
    xs: [{ s: start, u: 3600000, d: [1, 1] }], s: [{ key: 'a', name: 'A', kind: 'Line', y: [1, 2, 3] }] });
  assert.deepEqual(data.rows().map(row => row.text), ['25.10.2026 03:30 CET', '25.10.2026 02:30 CET +01:00', '25.10.2026 02:30 CET +02:00']);
  assert.deepEqual(data.rows(1).map(row => row.instant), [start + 7200000]);
});

test('periods carry state, quiet flag, open end, detail and link', () => {
  const { data } = read({ ...base, k: 'periods', total: 5, omitted: 2, x: { kind: 'time', zone: 'UTC', p: ['Y-M-D H:m'] }, t: ['1h', 'Ongoing', 'Disk full', '#x'],
    states: [['up', 'Up', 1], ['down', 'Down', 0]],
    lanes: [{ key: 'l', name: 'dc', s: 0, u: 3600000, g: [0, 1], d: [1, 1, null], k: [0, 1, 1], et: [-1, -1, 1], dt: [0, 0, -1], i: [-1, 2, -1], h: [-1, 3, -1] }] });
  const [open, down, up] = data.periods();
  assert.deepEqual([open.start, open.end, open.endText, open.open, open.durationText], [3 * 3600000, null, 'Ongoing', true, '']);
  assert.deepEqual([down.stateKey, down.quiet, down.startText, down.endText, down.durationText, down.detail, down.href], ['down', false, '1970-01-01 01:00 UTC', '1970-01-01 02:00 UTC', '1h', 'Disk full', '#x']);
  assert.equal(up.quiet, true);
  assert.deepEqual(data.periods(1, period => period.quiet).map(period => period.stateKey), ['up']);
  assert.equal(data.omitted, 2);
});

test('unknown versions and broken blocks are refused', () => {
  for (const block of [{ ...base, v: 3 }, '{', 'null', null]) assert.equal(read(block).data, null);
  assert.match(read({ ...base, v: 3 }).warnings[0], /version 3 is not supported/);
  const { data } = read({ ...base, k: 'unsupported', total: 0, u: [['p', 'Share', 'Pie']] });
  assert.deepEqual([data.rows(), data.periods(), data.unsupported], [[], [], [{ key: 'p', name: 'Share', kind: 'Pie' }]]);
});

test('the block is parsed once and the reader joins an existing CfxEnhance', () => {
  const block = { ...base, f: [['', '', 0]], xs: [{ s: 1, u: 1, d: [] }], s: [{ key: 'a', name: 'A', kind: 'Line', y: [1] }] };
  const { data, again, api } = read(block, { enhance: 'kept' });
  assert.equal(data, again);
  assert.equal(api.enhance, 'kept');
});

test('packed lists restore negative, large and missing numbers', () => {
  const { data } = read({ ...base, f: [['', '', 0]], xs: [{ s: 1, u: 1, d: '%###' }], s: [{ key: 'a', name: 'A', kind: 'Line', y: packed([79, 78, null, 1000, 0]) }] });
  assert.deepEqual(data.rows().map(row => row.cells[0] && row.cells[0].value), [79, 78, null, 1000, 0]);
  assert.deepEqual(data.rows().map(row => row.x), [1, 2, 3, 4, 5]);
});

test('decimal positions of a scatter are exact, with a row for each point', () => {
  const { data } = read({ ...base, v: 2, f: [['', '', 0, 0, 1, '.', '']], xs: [{ s: 7, u: 1, e: 2, d: [22, 0, 1006] }], s: [{ key: 'a', name: 'A', kind: 'Scatter', y: [5, 6, 7, 8] }] });
  assert.deepEqual(data.rows().map(row => [row.x, row.cells[0].value]), [[0.07, 5], [0.29, 6], [0.29, 7], [10.35, 8]]);
});
function packed(values) {
  let alphabet = '', last = 0, text = '';
  for (let code = 35; code < 127; code++) if (code !== 60 && code !== 92) alphabet += String.fromCharCode(code);
  for (const value of values) {
    if (value === null) { text += '!'; continue; }
    let rest = value - last; last = value; rest = rest < 0 ? -2 * rest - 1 : 2 * rest;
    do { const digit = rest % 45; rest = Math.floor(rest / 45); text += alphabet[rest ? digit + 45 : digit]; } while (rest);
  }
  return text;
}
