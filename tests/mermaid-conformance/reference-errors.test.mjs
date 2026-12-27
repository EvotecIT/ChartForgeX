import assert from 'node:assert/strict';
import test from 'node:test';
import {isReferenceRejection, referenceFamily} from './reference-errors.mjs';

class UnknownDiagramError extends Error {
  constructor(message) { super(message); this.name = 'UnknownDiagramError'; }
}

test('Qualified diagram-selection, lexical and grammar errors remain documented syntax rejections', () => {
  const unknown = new UnknownDiagramError('No diagram type detected matching given configuration for text: newer-beta');
  // Shapes captured from the actual pinned Mermaid 10 modern-flowchart/requirement probes.
  const lexical = Object.assign(new Error('Lexical error on line 2. Unrecognized text.'), {hash: {text: '', token: null, line: 1}});
  const grammar = Object.assign(new Error('Parse error on line 2:\nExpecting LINE, got NEWLINE'), {
    hash: {text: '\n', token: 'NEWLINE', line: 2, loc: {first_line: 2}, expected: ["'LINE'"]}
  });
  // Captured from all three pinned references for invalid/flowchart-unclosed-subgraph.mmd.
  const grammarEof = Object.assign(new Error("Parse error on line 5:\nExpecting 'end', got '1'"), {
    hash: {text: '', token: 1, line: 4, loc: {first_line: 5}, expected: ["'end'"]}
  });
  for (const version of ['10.9.8', '11.17.2', '12.4.1']) {
    for (const error of [unknown, lexical, grammar, grammarEof]) assert.equal(Boolean(isReferenceRejection(error, version)), true);
  }
});

test('Runtime, initialization and unqualified errors cannot count as expected syntax rejection', () => {
  for (const error of [new TypeError('Cannot read properties of undefined'), new ReferenceError('parser is not defined'),
    new Error('Parse error on line 2:'), new UnknownDiagramError('Diagram renderer not found.'), null, 'Internal failure']) {
    assert.equal(Boolean(isReferenceRejection(error, '10.9.8')), false);
  }
  assert.equal(Boolean(isReferenceRejection(new UnknownDiagramError('No diagram type detected matching given configuration for text: x'), '13.0.0')), false);
  for (const [token, text, message] of [[2, '', "Parse error on line 5:\ngot '2'"],
    [1, 'unexpected', "Parse error on line 5:\ngot '1'"], [1, '', 'Internal parser failure']]) {
    const error = Object.assign(new Error(message), {hash: {text, token, line: 4, loc: {first_line: 5}, expected: ["'end'"]}});
    assert.equal(Boolean(isReferenceRejection(error, '12.4.1')), false);
  }
});

test('Forward linkStyle bounds failures require the qualified family, version and exact error shape', () => {
  const bounds = new Error('The index 0 for linkStyle is out of bounds. Valid indices for linkStyle are between 0 and -1. (Help: Ensure that the index is within the range of existing edges.)');
  const missingEdge = new TypeError("Cannot set properties of undefined (setting 'style')");
  assert.equal(isReferenceRejection(bounds, '10.9.8', 'flowchart'), true);
  assert.equal(isReferenceRejection(bounds, '11.17.2', 'flowchart'), false);
  for (const version of ['11.17.2', '12.4.1']) {
    assert.equal(isReferenceRejection(missingEdge, version, 'flowchart'), true);
    assert.equal(isReferenceRejection(missingEdge, version, 'gitGraph'), false);
    assert.equal(isReferenceRejection(missingEdge, version), false);
    assert.equal(isReferenceRejection(new TypeError("Cannot set properties of undefined (setting 'label')"), version, 'flowchart'), false);
    assert.equal(isReferenceRejection(new Error(missingEdge.message), version, 'flowchart'), false);
    assert.equal(isReferenceRejection(new TypeError(bounds.message), version, 'flowchart'), false);
  }
  assert.equal(isReferenceRejection(bounds, '10.9.8', 'gitGraph'), false);
  assert.equal(isReferenceRejection(missingEdge, '10.9.8', 'flowchart'), false);
  assert.equal(isReferenceRejection(missingEdge, '13.0.0', 'flowchart'), false);
});


test('Pinned GitGraph grammar and semantic failures are scoped to their source family', () => {
  const semantic = new Error('Incorrect usage of "merge". Both branches have same head');
  for (const version of ['10.9.8', '11.17.2', '12.4.1']) {
    assert.equal(isReferenceRejection(semantic, version, 'gitGraph'), true);
    assert.equal(isReferenceRejection(semantic, version, 'flowchart'), false);
    assert.equal(isReferenceRejection(new TypeError(semantic.message), version, 'gitGraph'), false);
    assert.equal(isReferenceRejection(new Error('Internal database failure'), version, 'gitGraph'), false);
  }
  class MermaidParseError extends Error {}
  const grammar = new MermaidParseError('Parsing failed:  Parse error on line 3, column 10: Expecting: one token');
  assert.equal(isReferenceRejection(grammar, '12.4.1', 'gitGraph'), true);
  assert.equal(isReferenceRejection(grammar, '10.9.8', 'gitGraph'), false);
  assert.equal(isReferenceRejection(grammar, '12.4.1', 'flowchart'), false);
  assert.equal(isReferenceRejection(grammar, '13.0.0', 'gitGraph'), false);
});

test('Packet contiguity failures remain scoped semantic rejection evidence', () => {
  const message = 'Packet block 8 - 10 is not contiguous. It should start from 4.';
  for (const version of ['11.17.2', '12.4.1']) {
    assert.equal(isReferenceRejection(new Error(message), version, 'packet'), true);
    assert.equal(isReferenceRejection(new TypeError(message), version, 'packet'), false);
    assert.equal(isReferenceRejection(new Error(message), version, 'flowchart'), false);
    assert.equal(isReferenceRejection(new Error('Internal packet failure'), version, 'packet'), false);
  }
  assert.equal(isReferenceRejection(new Error(message), '10.9.8', 'packet'), false);
});

test('Semantic and Langium rejections stay scoped to the family that produced them', () => {
  class MermaidParseError extends Error {}
  const captured = [
    ['architecture', "The service [a]'s parent does not exist. Please make sure the parent is created before this service"],
    ['mindmap', 'There can be only one root. No parent could be found for ("Second")'],
    ['pie', '"Dogs" has invalid value: -3. Negative values are not allowed in pie charts. All slice values must be >= 0.'],
    ['radar', 'Missing entry for axis c'],
    ['venn', 'unknown set identifier: B']
  ];
  for (const [family, message] of captured) {
    assert.equal(isReferenceRejection(new Error(message), '12.4.1', family), true, family);
    assert.equal(isReferenceRejection(new Error(message), '12.4.1', 'flowchart'), false, family);
    assert.equal(isReferenceRejection(new Error('Internal failure'), '12.4.1', family), false, family);
  }
  const endOfInput = new MermaidParseError("Parsing failed:  Parse error on line ?, column ?: Expecting token of type '}' but found ``.");
  assert.equal(isReferenceRejection(endOfInput, '12.4.1', 'radar'), true);
  assert.equal(isReferenceRejection(endOfInput, '12.4.1', 'sankey'), false);
  const orphan = new TypeError("Cannot read properties of undefined (reading 'events')");
  assert.equal(isReferenceRejection(orphan, '12.4.1', 'timeline'), true);
  assert.equal(isReferenceRejection(orphan, '12.4.1', 'journey'), false);
});

test('The source family is read after front matter, directives and comments', () => {
  assert.equal(referenceFamily('---\ntitle: pie\n---\n%%{init: {"theme": "dark"}}%%\n%% note\nxychart-beta\n'), 'xychart');
  assert.equal(referenceFamily('graph TD\n'), 'flowchart');
});
