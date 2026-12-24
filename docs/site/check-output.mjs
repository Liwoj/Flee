import assert from 'node:assert/strict';
import { existsSync, globSync, readFileSync } from 'node:fs';
import { parse } from 'parse5';

const base = new URL('https://liwoj.github.io/Flee/');
const pages = new Map();
const links = [];

function text(node) {
  return node.value ?? node.childNodes.map(text).join('');
}

function inspect(node, page) {
  const attrs = Object.fromEntries((node.attrs ?? []).map(a => [a.name, a.value]));
  if (attrs.id) page.ids.add(attrs.id);
  if (attrs.href && node.tagName === 'a' || attrs.src)
    links.push([page.url, attrs.src ?? attrs.href]);
  if (node.tagName === 'tr')
    page.rows.push(node.childNodes.filter(n => n.tagName === 'td').map(text));
  node.childNodes?.forEach(child => inspect(child, page));
}

for (const file of globSync('**/index.html', { cwd: 'dist' })) {
  const url = new URL(file.replaceAll('\\', '/').replace(/index\.html$/, ''), base);
  const page = { url, ids: new Set(), rows: [] };
  inspect(parse(readFileSync('dist/' + file, 'utf8')), page);
  pages.set(url.pathname, page);
}
for (const [from, href] of links) {
  const target = new URL(href, from);
  if (target.origin !== base.origin) continue;
  const message = from + ' links to ' + href;
  assert(target.pathname.startsWith(base.pathname), message);
  const page = pages.get(target.pathname);
  if (!page) {
    assert(!target.pathname.endsWith('/') && existsSync('dist/' + target.pathname.slice(base.pathname.length)), message);
  } else if (target.hash) assert(page.ids.has(decodeURIComponent(target.hash.slice(1))), message);
}

function checkRow(slug, ...cells) {
  const rows = pages.get(base.pathname + slug + '/').rows;
  assert(rows.some(row => cells.every((value, i) => row[i] === value)), slug + ' missing ' + cells.join(' | '));
}

checkRow('language/arithmetic', '18446744073709551615UL', '18446744073709551615', 'UInt64');
checkRow('language/arithmetic', '(3.00m + weight) * 1.25m', '6.2500', 'Decimal');
checkRow('developer-guide/variables', 'available <> requested', 'true');
checkRow('developer-guide/variables', 'if(show, label, null)', 'null');
checkRow('developer-guide/variables', '""', '""');
checkRow('developer-guide/variables', '"null"', '"null"');
assert(existsSync('dist/pagefind/pagefind-entry.json'));
console.log('Checked rendered examples and local links on ' + pages.size + ' pages.');
