// These signatures are qualified against the pinned packages, rather than treating any
// rejection from mermaid.parse as unavailable syntax. New error shapes fail closed.
const qualifiedVersions = new Set(['10.9.8', '11.17.2', '12.4.1']);

// Families whose 11/12 grammars are Langium parsers.
const langiumFamilies = new Set(['gitGraph', 'architecture', 'cynefin', 'eventmodeling', 'packet', 'pie', 'radar', 'railroad', 'treemap', 'treeView', 'wardley']);

// Captured semantic failures: the parser accepted the grammar and refused the meaning. They are not generic engine exceptions.
const semanticRejections = {
  gitGraph: [
    /^Incorrect usage of cherry-pick: If the source commit is a merge commit, an immediate parent commit must be specified\.$/,
    /^Invalid operation: The specified parent commit is not an immediate parent of the cherry-picked commit\.$/,
    /^Incorrect usage of "merge"\. Both branches have same head$/,
    /^Incorrect usage of "merge"\. Current branch \([^\r\n]+\)has no commits$/,
    /^Trying to create an existing branch\. \(Help: [^\r\n]+\)$/,
    /^Trying to checkout branch which is not yet created\. \(Help [^\r\n]+\)$/
  ],
  architecture: [/^The service \[[^\]\r\n]+\]'s parent does not exist\. Please make sure the parent is created before this service$/],
  mindmap: [/^There can be only one root\. No parent could be found for \("[^"\r\n]+"\)$/],
  packet: [/^Packet block \d+ - \d+ is invalid\. End must be greater than start\.$/],
  pie: [/^"[^"\r\n]+" has invalid value: -[\d.]+\. Negative values are not allowed in pie charts\. All slice values must be >= 0\.$/],
  radar: [/^Missing entry for axis \S+$/],
  usecase: [/^Error parsing usecase diagram: Expecting/],
  venn: [/^unknown set identifier: \S+$/]
};

/** Reads the family from the first diagram line, after front matter, directives and comments. */
export function referenceFamily(source) {
  const body = source.replace(/^---\r?\n[\s\S]*?\r?\n---[ \t]*\r?\n/, '').replace(/%%\{[\s\S]*?\}%%/g, '');
  const header = body.split(/\r?\n/).map(line => line.trim()).find(line => line && !line.startsWith('%%')) ?? '';
  const word = /^[A-Za-z]+/.exec(header)?.[0] ?? '';
  return word === 'graph' ? 'flowchart' : word;
}

export function isReferenceRejection(error, version, family = '') {
  if (!qualifiedVersions.has(version)) return false;
  if (error?.name === 'UnknownDiagramError' && error?.constructor?.name === 'UnknownDiagramError') {
    return typeof error.message === 'string' && error.message.startsWith('No diagram type detected matching given configuration for text:');
  }
  // Mermaid 11/12 dereference an absent edge for a forward linkStyle index.
  // This exact, source-reproduced failure is qualified only for flowcharts.
  if (family === 'flowchart' && version !== '10.9.8' && error?.name === 'TypeError'
      && error.constructor?.name === 'TypeError'
      && error.message === "Cannot set properties of undefined (setting 'style')") return true;
  // Mermaid attaches a timeline event to the last period and dereferences it when there is none.
  if (family === 'timeline' && error?.name === 'TypeError' && error.constructor?.name === 'TypeError'
      && error.message === "Cannot read properties of undefined (reading 'events')") return true;
  if (error?.name !== 'Error' || typeof error.message !== 'string') return false;
  // A reachable packet semantic rejection, captured from the accepting 11/12 engines.
  if (family === 'packet' && version !== '10.9.8' && error.constructor?.name === 'Error'
      && /^Packet block \d+ - \d+ is not contiguous\. It should start from \d+\.$/.test(error.message)) return true;
  if (family === 'flowchart' && version === '10.9.8' && error.constructor?.name === 'Error'
      && /^The index \d+ for linkStyle is out of bounds\. Valid indices for linkStyle are between 0 and -?\d+\. \(Help: Ensure that the index is within the range of existing edges\.\)$/.test(error.message)) return true;
  const semantic = semanticRejections[family];
  if (semantic && error.constructor?.name === 'Error' && semantic.some(pattern => pattern.test(error.message))) return true;
  if (version !== '10.9.8' && langiumFamilies.has(family) && error.constructor?.name === 'MermaidParseError') {
    return /^Parsing failed: (?: +Parse error on line (?:\d+|\?), column (?:\d+|\?): Expecting|Lexer error on line \d+, column \d+: unexpected character:)/.test(error.message);
  }
  const hash = error.hash;
  if (!hash || !Number.isInteger(hash.line) || hash.line < 0 || typeof hash.text !== 'string') return false;
  if (/^Lexical error on line \d+\./.test(error.message)) return hash.token === null;
  // The pinned Jison flowchart parsers use numeric EOF (1) after an unclosed subgraph.
  const grammarToken = typeof hash.token === 'string' ||
    (hash.token === 1 && hash.text === '' && /got '1'$/.test(error.message));
  return Boolean(/^Parse error on line \d+:/.test(error.message) && grammarToken &&
    hash.loc && Number.isInteger(hash.loc.first_line) && Array.isArray(hash.expected) && hash.expected.every(value => typeof value === 'string'));
}
