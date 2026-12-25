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
    page.rows.push(node.childNodes.filter(n => n.tagName === 'td' ||
      (n.tagName === 'th' && n.attrs.some(a => a.name === 'scope' && a.value === 'row'))).map(text));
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

const { definitions } = JSON.parse(readFileSync('../examples/schemas/expression-examples.schema.json', 'utf8'));
const { options, parserOptions } = definitions.context.properties;
const settings = ['parseCulture', ...Object.keys(options.properties), ...Object.keys(parserOptions.properties)];
const errors = definitions.example.oneOf.flatMap(({ properties }) =>
  properties.compileError?.enum ?? []).concat(definitions.evaluationError.enum);
for (const [slug, names] of [['settings', settings], ['diagnostics', errors]]) {
  const page = pages.get(base.pathname + 'language/' + slug + '/');
  for (const name of names)
    assert(page.ids.has(name.toLowerCase()), 'Missing ' + slug + ' entry for ' + name);
}

function checkRow(slug, ...cells) {
  const rows = pages.get(base.pathname + slug + '/').rows;
  assert(rows.some(row => cells.every((value, i) => row[i] === value)), slug + ' missing ' + cells.join(' | '));
}

checkRow('language/comparison', 'true', 'true', 'true', 'true', 'false');
checkRow('language/comparison', 'false', 'true', 'false', 'true', 'true');
assert(pages.get(base.pathname + 'language/comparison/').rows.some(row =>
  row.length === 2 && row[0] === 'true' && row[1] === 'false'), 'Missing unary truth table row');
checkRow('language/comparison', 'name.Length > 0 and name <> null', 'NullReferenceException', 'Evaluation');
checkRow('language/conversions', '-3.9', '-3');
checkRow('language/conversions', 'UInt64', 'UInt64', '—', '—', 'UInt64', '—', 'UInt64', '—', 'UInt64', 'Single', 'Double', 'Decimal', 'UInt64');
checkRow('language/dates', '#03/04/2026#', '2026-03-04T00:00:00', 'DateTime');
checkRow('language/dates', '#03/04/2026#', '2026-04-03T00:00:00', 'DateTime');
checkRow('language/dates', '2026-12-24T16:30:00', '2.00:00:00', '2026-12-26T16:30:00', 'true');
checkRow('language/dates', '2026-12-24T16:30:00', '2.00:00:00', '2026-12-26T16:31:00', 'false');
checkRow('language/conditional', '100', '"Silver"');
checkRow('language/conditional', '200', '"Gold"');
checkRow('language/bits', 'Read', '1', '0001');
checkRow('language/bits', '0', '1', '1', '0');
checkRow('language/bits', '6 and 2', '0110 and 0010 → 0010', '2');
checkRow('language/bits', 'not mask', '11111110', '254');
checkRow('language/culture', '1 in (1,2)', 'true', 'false');
checkRow('language/culture', 'max(1,2)', '2', 'UndefinedName');
checkRow('language/culture', '1.25m + 2.50m', '1,25m + 2,50m', '3.75');
checkRow('language/culture', '#03/04/2026#.Month', '3', '4');
checkRow('language/settings', '1.5', 'Double', 'Single', 'Decimal');
checkRow('language/functions', 'math.sqrt(81)', 'UndefinedName', 'UndefinedName', '9');
checkRow('language/functions', 'sqrt(81)', 'UndefinedName', '9', 'UndefinedName');
checkRow('language/functions', 'math.sqrt(81)', 'UndefinedName', 'Compilation');
checkRow('language/functions', 'sum(1, 2, 3, 4)', '10', 'Int32');
checkRow('language/functions', 'order.Customer.Name', '"Ada"', 'String');
checkRow('language/functions', 'order.DiscountedAmount()', '108.00', 'Decimal');
checkRow('language/dates', '##24:00:00#.TotalHours', 'InvalidFormat', 'Compilation');
checkRow('language/arithmetic', '2 ^ 17', '131072', 'Int32');
checkRow('language/collections', 'Value', '12', '18', '30');
checkRow('language/collections', '[12,18,30]', '3', '0');
checkRow('language/collections', 'prices["Milk"]', 'KeyNotFoundException', 'Evaluation');
checkRow('language/collections', 'order.Items[2]', 'ArgumentOutOfRangeException', 'Evaluation');
checkRow('language/collections', 'order[1]', '"Coffee"', 'String');
checkRow('language/collections', '"Tea" in order.Items', 'true', 'Boolean');
checkRow('language/collections', '"Tea" in (order.Items)', 'false', 'Boolean');
checkRow('language/collections', '"Tea" in order.Items.ToArray()', 'true', 'Boolean');
checkRow('language/collections', '3 in rows[1]', 'true', 'Boolean');
checkRow('language/collections', '3 in if(useSecond, rows[1], rows[0])', 'true', 'Boolean');
checkRow('language/collections', 'scores[3]', 'IndexOutOfRangeException', 'Evaluation');
checkRow('language/strings', '"\\\\u0042"', '"\\\\u0042"', 'String');
checkRow('language/strings', 'code[0]', "'A'", 'Char');
checkRow('language/strings', "'\\''", "'\\''", 'Char');
checkRow('language/strings', 'Character', "'A'", "'B'", "'1'", "'2'", "'3'");
checkRow('language/strings', '"First line\\nSecond line"', '"First line\\nSecond line"', 'First line\nSecond line', 'String');
checkRow('language/strings', '"Column A\\tColumn B"', '"Column A\\tColumn B"', 'Column A\tColumn B', 'String');
checkRow('language/strings', '"   "', '3');
checkRow('language/literals', '18446744073709551615UL', '18446744073709551615', 'UInt64');
checkRow('language/arithmetic', '(3.00m + weight) * 1.25m', '6.2500', 'Decimal');
checkRow('developer-guide/variables', 'available <> requested', 'true');
checkRow('developer-guide/variables', 'if(show, label, null)', 'null');
checkRow('developer-guide/variables', '""', '""');
checkRow('developer-guide/variables', '"null"', '"null"');
checkRow('language/csharp', 'Math.Pow(3, 2) / 2', '4.5 (Double)', '3 ^ 2 / 2', '4 (Int32)');
checkRow('language/csharp', 'n != 0 & 10 / n > 1', 'DivideByZeroException', 'n <> 0 and 10 / n > 1', 'false (Boolean)');
checkRow('language/csharp', '10 / n > 1 && n != 0', 'DivideByZeroException', '10 / n > 1 and n <> 0', 'DivideByZeroException');
checkRow('language/csharp', 'sqrt(81)', 'UndefinedName', '9', 'UndefinedName');
checkRow('language/csharp', 'math.sqrt(81)', 'UndefinedName', 'UndefinedName', '9');
checkRow('language/csharp', '1 in (1,2)', 'true', 'false');
checkRow('language/conditional', 'if(true, 1U, 2U)', '1', 'UInt32');
checkRow('language/precedence', '1 = 1 = true', 'true', 'Boolean');
checkRow('language/precedence', '1 in (1) in (true)', 'SyntaxError', 'Compilation');
checkRow('language/precedence', '(1 in (1)) in (true)', 'true', 'Boolean');
checkRow('language/csharp', 'Short-circuit OR', 'a || b', 'a or b');
checkRow('language/csharp', '1U + 2', '3 (UInt32)', '1U + 2', '3 (Int64)');
checkRow('language/csharp', '1 | 2 ^ 3', '1 (Int32)', '1 or 2 xor 3', '0 (Int32)');
checkRow('language/csharp', 'true ? 1U : 2', '1 (UInt32)', 'if(true, 1U, 2)', 'TypeMismatch');
checkRow('language/settings', 'count + 1', '-2147483648', 'OverflowException');
checkRow('language/settings', 'PRICE', '12', 'UndefinedName');
checkRow('language/diagnostics', '1 +', 'SyntaxError', '1 + 2', '3');
checkRow('language/diagnostics', '10 / n', 'DivideByZeroException', 'if(n = 0, 0, 10 / n)', '0');
assert(existsSync('dist/pagefind/pagefind-entry.json'));
console.log('Checked rendered examples and local links on ' + pages.size + ' pages.');
