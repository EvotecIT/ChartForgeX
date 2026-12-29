const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');

// The real axis projection feeds the real mapping; nothing here needs audio or a page.
const assets = path.resolve(__dirname, '../../ChartForgeX.Interactivity.Html/Assets');
const read = name => fs.readFileSync(path.join(assets, name), 'utf8');
const { projectedAxisRatio } = new Function('clamp', read('interactive.source/43-brush-projection.js') + '\nreturn { projectedAxisRatio };')(
  (value, min, max) => Math.max(min, Math.min(max, value)));
const { planNotes, soundLimits } = new Function('window', 'return ' + read('interactive.features/sonification/00-notes.js').replace(/^\/\/.*$/gm, '').trim()
  + '\nreturn { planNotes, soundLimits }; })();')({});

const linear = (minimum, maximum, reversed = false) => ({ minimum, maximum, transformedMinimum: minimum, transformedMaximum: maximum, scale: 'linear', reversed });
const plan = (points, category, axis, more = {}) => planNotes({ category, series: [{ axis, points }], ...more }, projectedAxisRatio);
const notes = result => result.series.flatMap(series => series.notes);
const close = (actual, expected) => assert.ok(Math.abs(actual - expected) < 1e-6, `${actual} is not ${expected}`);
const values = list => list.map((y, x) => ({ x, y }));

test('pitch follows the value, time follows the category and the sound moves across the plot', () => {
  const result = notes(plan(values([0, 50, 100]), linear(0, 2), linear(0, 100)));
  assert.deepEqual(result.map(note => note.time), [0, .25, .5]);
  close(result[0].frequency, 175); close(result[1].frequency, Math.sqrt(175 * 1400)); close(result[2].frequency, 1400);
  assert.deepEqual(result.map(note => Number(note.pan.toFixed(6))), [-.7, 0, .7]);
});

test('reversed axes keep a higher value higher and only turn the side the sound comes from', () => {
  const plain = notes(plan(values([10, 90, 40]), linear(0, 2), linear(0, 100)));
  const reversed = notes(plan(values([10, 90, 40]), linear(0, 2, true), linear(0, 100, true)));
  reversed.forEach((note, index) => { close(note.frequency, plain[index].frequency); close(note.time, plain[index].time); close(note.pan, -plain[index].pan); });
});

test('horizontal charts play from the centre', () => {
  assert.deepEqual(notes(plan(values([1, 2, 3]), linear(0, 2), linear(0, 4), { horizontal: true })).map(note => note.pan), [0, 0, 0]);
});

test('logarithmic values rise by equal steps per decade and values the scale cannot draw stay silent', () => {
  const axis = { minimum: 1, maximum: 1000, transformedMinimum: 0, transformedMaximum: 3, scale: 'logarithmic', logarithmBase: 10, logarithmicDomain: 'positive', reversed: false };
  const result = plan(values([1, 10, 0, 100, 1000]), linear(0, 4), axis), sounds = notes(result);
  assert.deepEqual(sounds.map(note => note.point.y), [1, 10, 100, 1000]);
  for (let index = 1; index < 4; index++) close(sounds[index].frequency / sounds[index - 1].frequency, 2);
});

test('negative values sound below zero and a missing value leaves its time empty', () => {
  const result = plan([{ x: 0, y: -20 }, { x: 1, y: NaN }, { x: 2, y: 0 }, { x: 3, y: 20 }], linear(0, 3), linear(-20, 20));
  assert.deepEqual(notes(result).map(note => Number(note.time.toFixed(6))), [0, .5, .75]);
  assert.ok(notes(result)[0].frequency < notes(result)[1].frequency);
  assert.equal(result.series[0].low.y, -20); assert.equal(result.series[0].high.y, 20); assert.equal(result.series[0].count, 3);
});

test('a category that no series draws keeps its quarter of a second', () => {
  const result = plan([0, 1, 2, 4, 5].map(x => ({ x, y: x })), linear(0, 5), linear(0, 5));
  assert.deepEqual(notes(result).map(note => Number(note.time.toFixed(6))), [0, .25, .5, 1, 1.25]);
});

test('uneven time steps keep their proportions', () => {
  const axis = { ...linear(46000, 46010), scale: 'time' };
  const sounds = notes(plan([{ x: 46000, y: 1 }, { x: 46001, y: 2 }, { x: 46010, y: 3 }], axis, linear(0, 4)));
  close(sounds[1].time / sounds[2].time, .16); // One day of ten would be closer than two notes can be, so it waits for the shortest distance.
  close(sounds[1].time, .08); close(sounds[2].time, .5);
});

test('only the zoomed window sounds, and it uses the whole length', () => {
  const result = plan(values([5, 6, 7, 8, 9, 10]), linear(2, 4), linear(0, 10));
  assert.deepEqual(notes(result).map(note => note.point.x), [2, 3, 4]);
  assert.equal(notes(result)[0].time, 0);
  close(notes(result)[2].time, .5);
});

test('a value beyond the window sounds at its edge instead of leaving the range', () => {
  const sounds = notes(plan(values([-50, 5, 500]), linear(0, 2), linear(0, 10)));
  close(sounds[0].frequency, 175); close(sounds[2].frequency, 1400);
});

test('series follow each other on one time scale and each keeps its own value axis', () => {
  const result = planNotes({ category: linear(0, 3), series: [
    { axis: linear(0, 10), points: values([0, 5, 10, 5]) },
    { axis: linear(0, 1000), points: [{ x: 1, y: 500 }, { x: 2, y: 1000 }] }] }, projectedAxisRatio);
  const [first, second] = result.series;
  assert.ok(second.start >= first.notes.at(-1).time + first.notes.at(-1).duration + .4);
  close(second.notes[0].time - second.start, first.notes[1].time - first.start);
  close(second.notes[0].frequency, first.notes[1].frequency); close(second.notes[1].frequency, 1400);
});

test('a long series fits its limit, keeps every note apart and keeps its extremes', () => {
  const list = Array.from({ length: 20000 }, (_, x) => ({ x, y: Math.sin(x / 700) * 10 }));
  list[7777].y = 99; list[12345].y = -99;
  const result = plan(list, linear(0, 19999), linear(-100, 100)), sounds = notes(result);
  assert.ok(result.duration <= soundLimits.series + 1e-9); assert.ok(sounds.length > 50 && sounds.length <= 124);
  for (let index = 1; index < sounds.length; index++) assert.ok(sounds[index].time - sounds[index - 1].time >= .08 - 1e-9);
  assert.ok(sounds.some(note => note.point.x === 7777)); assert.ok(sounds.some(note => note.point.x === 12345));
  assert.equal(result.series[0].count, 20000); assert.equal(result.series[0].high.y, 99); assert.equal(result.series[0].low.y, -99);
});

test('any number of series stays within the total and still plays both extremes of each', () => {
  for (const count of [2, 12, 90, 600]) {
    const result = planNotes({ category: linear(0, 99), series: Array.from({ length: count }, () => ({ axis: linear(0, 99), points: values(Array.from({ length: 100 }, (_, x) => x)) })) }, projectedAxisRatio);
    assert.ok(result.duration <= soundLimits.total + 1e-9, String(count)); assert.equal(result.series.length, count);
    for (const series of result.series) for (const y of [0, 99]) assert.ok(series.notes.some(note => note.point.y === y), String(count));
    const all = notes(result);
    for (let index = 1; index < all.length; index++) assert.ok(all[index].time + 1e-9 >= all[index - 1].time + all[index - 1].duration, String(count));
  }
});

test('scatter points in one category sound one after another, and one point sounds once', () => {
  const sounds = notes(plan([{ x: 1, y: 3 }, { x: 1, y: 1 }, { x: 1, y: 2 }], linear(0, 2), linear(0, 4)));
  assert.deepEqual(sounds.map(note => Number(note.time.toFixed(6))), [0, .08, .16]);
  const single = plan([{ x: 1, y: 3 }], linear(0, 2), linear(0, 4));
  assert.equal(notes(single).length, 1); assert.ok(single.duration > 0);
});

test('a chart without drawable values plans nothing', () => {
  assert.deepEqual(plan([{ x: NaN, y: 1 }, { x: 9, y: 1 }], linear(0, 2), linear(0, 4)), { duration: 0, series: [] });
});
