// Writes the compact runtimes and stylesheets that the packages embed. Edit the readable sources named in bundles.json.
//   npm ci && npm run build    writes the files
//   npm run check              compares them without writing
// Ordinary .NET builds use the checked-in files and never run this tool.
import { createHash } from 'node:crypto';
import { mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { transform } from 'esbuild';

const tool = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(tool, '../..');
const check = process.argv.includes('--check');
const read = file => readFileSync(path.join(root, file), 'utf8').replace(/\r\n?/g, '\n');
const hash = text => createHash('sha256').update(text, 'utf8').digest('hex');

const manifest = {};
const stale = [];
const write = (file, text) => {
  let current = null;
  try { current = read(file); } catch { /* A new bundle has no file yet. */ }
  if (current === text) return;
  if (check) { stale.push(file); return; }
  mkdirSync(path.dirname(path.join(root, file)), { recursive: true });
  writeFileSync(path.join(root, file), text);
  console.log('updated ' + file);
};

for (const { target, sources, prefix = '', suffix = '' } of JSON.parse(read('Build/CompactAssets/bundles.json'))) {
  const input = prefix + sources.map(source => read(source).replace(/\n+$/, '')).join('\n') + '\n' + suffix;
  // The runtimes are written for current browsers, so nothing is rewritten for older ones. ASCII output keeps pages
  // independent of the encoding a host serves them with.
  const { code, warnings } = await transform(input, {
    loader: path.extname(target).slice(1), minify: true, target: 'esnext', charset: 'ascii', legalComments: 'none', sourcefile: target
  });
  if (warnings.length) throw new Error(target + ': ' + warnings.map(warning => warning.text).join('; '));
  // An inline script or style must not end early.
  if (/<\/(script|style)/i.test(code)) throw new Error(target + ' contains a closing script or style tag.');
  const output = code.trimEnd() + '\n';
  manifest[target] = { source: hash(input), output: hash(output) };
  write(target, output);
}
// The packages embed whole folders, so a file left behind by a renamed bundle would ship as well.
for (const folder of new Set(Object.keys(manifest).map(target => path.posix.dirname(target)))) {
  for (const name of readdirSync(path.join(root, folder))) {
    const file = folder + '/' + name;
    if (manifest[file]) continue;
    if (check) { stale.push(file); continue; }
    rmSync(path.join(root, file));
    console.log('removed ' + file);
  }
}
// The tests compare these digests, so a source edited without this step fails without needing Node or npm.
write('Build/CompactAssets/manifest.json', JSON.stringify(manifest, null, 2) + '\n');

if (stale.length) {
  console.error('Out of date, run "npm run build" in Build/CompactAssets:\n  ' + stale.join('\n  '));
  process.exitCode = 1;
}
