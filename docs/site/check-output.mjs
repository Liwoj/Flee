import { guideData, uniqueKeys } from './check-guide-data.mjs';
import { checkLive, checkSearch } from '../../test/check-live-docs.mjs';
import assert from 'node:assert/strict';
import { existsSync, globSync, readFileSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import { parse } from 'parse5';
import { parse as parseYaml } from 'yaml';
import { installationCommands } from './src/installation.mjs';

const base = new URL('https://liwoj.github.io/Flee/');
const pages = new Map();
const links = [];
const indexRows = [];
const migrationRows = [];

function text(node) {
  return node.value ?? node.childNodes.map(text).join('');
}

function inspect(node, page) {
  const attrs = Object.fromEntries((node.attrs ?? []).map(a => [a.name, a.value]));
  if (attrs.id) page.ids.add(attrs.id);
  if ('data-version-label' in attrs) page.label = text(node);
  if (attrs['data-flee-version']) page.version = attrs['data-flee-version'];
  if (attrs['data-docs-revision']) page.revision = attrs['data-docs-revision'];
  if (attrs.href && node.tagName === 'a' || attrs.src)
    links.push([page.url, attrs.src ?? attrs.href]);
  if (node.tagName === 'pre') page.blocks.push(text(node).trim());
  if (node.tagName === 'pre' && attrs['data-language'] === 'csharp')
    page.samples.push(text(node).replaceAll('\r', '').replaceAll('\n', '').trim());
  if (attrs['data-migration-group']) {
    const cells = node.childNodes.filter(n => n.tagName === 'td');
    migrationRows.push({
      page: page.url, group: attrs['data-migration-group'], cells: cells.slice(0, 3).map(text),
      details: cells[3].childNodes.filter(n => n.tagName === 'a').map(a =>
        [text(a), a.attrs.find(attr => attr.name === 'href')?.value])
    });
  }
  if (attrs['data-error-stage']) {
    const [identifier, meaning, example] = node.childNodes.filter(n => n.tagName === 'th' || n.tagName === 'td');
    const link = identifier.childNodes.find(n => n.tagName === 'a');
    const href = link?.attrs.find(a => a.name === 'href')?.value;
    assert(href, 'Missing error index link for ' + text(identifier));
    indexRows.push({
      page: page.url, stage: attrs['data-error-stage'], name: text(identifier), meaning: text(meaning),
      formula: text(example.childNodes.find(n => n.tagName === 'code')), target: new URL(href, page.url).href,
      context: example.childNodes.filter(n => n.tagName === 'div').map(text)
    });
  }
  if (node.tagName === 'tr')
    page.rows.push(node.childNodes.filter(n => n.tagName === 'td' ||
      (n.tagName === 'th' && n.attrs.some(a => a.name === 'scope' && a.value === 'row'))).map(text));
  node.childNodes?.forEach(child => inspect(child, page));
}

for (const file of globSync('**/index.html', { cwd: 'dist' })) {
  const url = new URL(file.replaceAll('\\', '/').replace(/index\.html$/, ''), base);
  const page = { url, ids: new Set(), rows: [], samples: [], blocks: [] };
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
for (const { available, requested, canShip } of guideData('DeveloperGuide/stock-results'))
  checkRow('developer-guide/variables', String(available), String(requested), String(canShip));
for (const { type, value, accepted } of guideData('DeveloperGuide/assignments'))
  checkRow('developer-guide/variables', type, value, accepted ? 'Accepted' : 'ArgumentException');
checkRow('developer-guide/variables', 'context.Variables["subtotal"]', 'The compiled expression itself');
checkRow('developer-guide/variables', 'context.Variables.GetVariableType("subtotal")', 'typeof(decimal)');
checkRow('developer-guide/variables', 'context.CompileDynamic("subtotal").Evaluate()', '36m');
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
checkRow('language/settings', '.5', '0.5', 'SyntaxError');
checkRow('language/settings', '0.5', '0.5', '0.5');
checkRow('language/settings', 'PRICE', '12', 'UndefinedName');
checkRow('language/diagnostics', '1 +', 'SyntaxError', '1 + 2', '3');
checkRow('language/diagnostics', '10 / n', 'DivideByZeroException', 'if(n = 0, 0, 10 / n)', '0');
const optionPage = pages.get(base.pathname + 'reference/options/');
const optionTables = JSON.parse(readFileSync('../examples/options.json', 'utf8'));
for (const row of Object.values(optionTables).flat()) {
  checkRow('reference/options', row.name, row.type, row.default);
  const target = new URL('#' + row.name.toLowerCase(), optionPage.url);
  assert(links.some(([from, href]) => from === optionPage.url && new URL(href, from).href === target.href),
    'Missing option link for ' + row.name);
}
checkRow('reference/options', '7 + 0.5', 'TypeMismatch', 'Compilation');
checkRow('reference/options', '7.0 + 0.5', '7.5', 'Decimal');
checkRow('reference/options', '#01 ledna 2026#.Month', 'InvalidFormat', 'Compilation');
for (const name of [...settings, 'RecreateParser'])
  assert(optionPage.ids.has(name.toLowerCase()), 'Missing option reference for ' + name);

const index = pages.get(base.pathname + 'reference/errors/');
const diagnostics = JSON.parse(readFileSync('../examples/language/diagnostics.json', 'utf8'));
const indexed = Object.values(diagnostics.groups).flatMap(({ examples, context }) =>
  examples.filter(item => item.indexMeaning !== undefined).map(item => ({ ...item, context })));
assert.equal(indexed.length, errors.length, 'Expected one selected example per error');
assert.equal(indexRows.length, errors.length, 'Unexpected number of rendered errors');
for (const name of errors) {
  const stage = definitions.evaluationError.enum.includes(name) ? 'evaluationError' : 'compileError';
  const example = indexed.find(item => item[stage] === name);
  assert(example?.indexMeaning.trim(), 'Missing explanation for ' + name);
  checkRow('language/diagnostics', example.expression, name);
  const row = indexRows.find(item => item.name === name);
  assert(row && row.page === index.url, 'Missing error index row for ' + name);
  assert.equal(row.stage, stage, name);
  assert.equal(row.meaning, example.indexMeaning, name);
  assert.equal(row.formula, example.expression, name);
  assert.equal(row.target, new URL('language/diagnostics/#' + name.toLowerCase(), base).href, name);
  for (const [key, input] of Object.entries(example.context?.variables ?? {}))
    assert(row.context.some(line => line.startsWith(key + ' = ') && line.endsWith('(' + input.type + ')')),
      'Missing input ' + key + ' for ' + name);
  for (const [key, value] of Object.entries(example.context?.options ?? {}))
    assert(row.context.includes(key[0].toUpperCase() + key.slice(1) + ' = ' + value),
      'Missing option ' + key + ' for ' + name);
}

const transition = 'flee-2-0-0-to-fleenext-2-0-1';
const migration = JSON.parse(readFileSync('../examples/migration/' + transition + '.json', 'utf8'));
const upgrade = pages.get(base.pathname + 'migration/' + transition + '/');
assert.equal(migration.from, 'Flee 2.0.0');
assert.equal(migration.to, 'FleeNext 2.0.1');
for (const command of [
  '<PackageReference Include="Flee" Version="2.0.0" />',
  '<PackageReference Include="FleeNext" Version="2.0.1" />',
  '<PackageVersion Include="FleeNext" Version="2.0.1" />',
  '<PackageReference Include="FleeNext" />',
  'dotnet add package FleeNext --version 2.0.1'
]) assert(upgrade.blocks.some(block => block.includes(command)), 'Missing migration step ' + command);

function outcome(value) {
  if (value.error) {
    assert(value.stage && value.result === undefined && value.type === undefined);
    return value.stage + ' · ' + value.error;
  }
  assert.equal(typeof value.result, 'string');
  if (value.type === 'String')
    return JSON.stringify(value.result) + ' (String, length ' + value.result.length + ')';
  return value.type ? value.result + ' (' + value.type + ')' : value.result;
}

const repo = 'https://github.com/Liwoj/Flee/';
for (const [group, { examples }] of Object.entries(migration.groups)) {
  uniqueKeys(examples, 'expression');
  const rendered = migrationRows.filter(row => row.page === upgrade.url && row.group === group);
  assert.equal(rendered.length, examples.length, 'Missing or repeated migration group ' + group);
  for (const [i, row] of examples.entries()) {
    const expected = [];
    for (const issue of row.issues ?? []) {
      assert(Number.isSafeInteger(issue) && issue > 0, 'Invalid issue for ' + row.expression);
      expected.push(['#' + issue, repo + 'issues/' + issue]);
    }
    for (const sha of row.commits ?? []) {
      assert.match(sha, /^[0-9a-f]{40}$/);
      expected.push([sha.slice(0, 7), repo + 'commit/' + sha]);
    }
    assert(expected.length, 'Missing change details for ' + row.expression);
    assert.deepEqual(rendered[i].details, expected, 'Unexpected links for ' + row.expression);
    assert.deepEqual(rendered[i].cells, [row.expression, outcome(row.before), outcome(row.after)]);
  }
}
for (const [from, href] of links) {
  if (from === upgrade.url && (href.startsWith(repo + 'issues') || href.startsWith(repo + 'commit')))
    assert.match(href.slice(repo.length), /^(issues\/[1-9]\d*|commit\/[0-9a-f]{40})$/);
}
const info = JSON.parse(readFileSync('../examples/package-info.json', 'utf8'));
uniqueKeys(info.applications, 'tfm');
const workflow = parseYaml(readFileSync('../../.github/workflows/ci.yml', 'utf8'));
const matrix = workflow.jobs.test.strategy.matrix;
assert.deepEqual(Object.keys(matrix).sort(), ['framework', 'include', 'os'], 'Review the runtime matrix expansion');
const runners = { 'windows-latest': 'Windows', 'ubuntu-latest': 'Linux' };
const jobs = matrix.framework.flatMap(framework => matrix.os.map(os => ({ framework, os })))
  .concat(matrix.include);
const coverage = jobs.map(({ framework, os }) => {
  assert(runners[os], 'Unknown runtime test runner ' + os);
  return framework + '/' + runners[os];
});
assert.deepEqual(info.applications.flatMap(app => app.tested.map(os => app.tfm + '/' + os)).sort(),
  coverage.sort(), 'Documented runtime tests differ from CI');
for (const app of info.applications)
  checkRow('reference/runtime', app.tfm, app.asset, app.tested.join(', ') || '—');
for (const target of info.targets) {
  const tests = info.applications.filter(app => app.asset === target.tfm && app.tested.length)
    .map(app => app.tfm + ' (' + app.tested.join(', ') + ')').join(' · ');
  checkRow('getting-started/installation', target.name, target.tfm, tests || '—');
}
const runtime = pages.get(base.pathname + 'reference/runtime/');
const deployment = readFileSync('../examples/csharp/Reference/DeploymentCheck.cs', 'utf8');
const compact = code => code.replace(/\s+/g, '');
for (const region of ['Identity', 'Verify']) {
  const source = deployment.split('#region ' + region)[1].split('#endregion')[0].trim();
  assert(runtime.samples.some(code => compact(code).includes(compact(source))), 'Missing deployment example ' + region);
}

for (const name of ['TrimmedMath', 'TrimmedRound']) {
  const entry = readFileSync('../examples/csharp/Reference/' + name + '.cs', 'utf8');
  assert(runtime.samples.some(code => compact(code) === compact(entry)), 'Missing trimmed entry point ' + name);
}

// Check all command variants even when only one site variant is built.
function expectedCommands(version) {
  return {
    cli: version ? `dotnet add package FleeNext --version ${version}` : 'dotnet add package FleeNext --prerelease',
    console: version ? `Install-Package FleeNext -Version ${version}` : 'Install-Package FleeNext -IncludePrerelease',
    reference: `<PackageReference Include="FleeNext" Version="${version || 'VERSION'}" />`,
  };
}
for (const version of [undefined, '2.0.1-preview.2', '2.0.1'])
  assert.deepEqual(installationCommands('FleeNext', version), expectedCommands(version));
const version = process.env.PUBLIC_FLEE_VERSION?.trim();
const installation = pages.get(base.pathname + 'getting-started/installation/');
const first = pages.get(base.pathname + 'getting-started/first-expression/');
const commands = expectedCommands(version);
const local = 'dotnet add reference ../src/Flee/Flee.csproj';
for (const line of [...Object.values(commands), local, '5'])
  assert(installation.blocks.includes(line), 'Missing installation example: ' + line);
assert(first.blocks.includes(version ? commands.cli : local), 'Unexpected first expression reference');
checkRow('getting-started/installation', 'Pricing', 'quantity * unitPrice', '36');
checkRow('getting-started/installation', 'Assembly', 'Flee.dll');

// Each recipe displays the complete source compiled by the documentation tests.
const validation = guideData('Cookbook/validation');
const candidateIds = uniqueKeys(validation.candidates, 'id').sort();
for (const order of validation.orders)
  assert.deepEqual(Object.keys(order.results).sort(), candidateIds, 'Incomplete results for requested ' + order.requested);
const validationRow = (...cells) => checkRow('cookbook/validation', ...cells);
for (const row of validation.candidates)
  validationRow(row.id, row.formula, 'Success');
for (const row of validation.checks)
  validationRow('—', row.formula || 'Empty string', row.reason);
for (const row of validation.orders)
  validationRow(String(row.stock), String(row.requested), String(row.expected),
    ...validation.candidates.map(({ id }) => {
      const result = row.results[id];
      return result === String(row.expected) ? result : '✗ ' + result;
    }));

const localized = guideData('Cookbook/localization');
uniqueKeys(localized.formats, 'format');
const rateRow = (...cells) => checkRow('cookbook/localization', ...cells);
for (const row of localized.formats) {
  rateRow(row.format, row.text);
  rateRow(row.format, row.decimalSeparator, row.argumentSeparator);
  rateRow(localized.ambiguous, row.format, String(row.membership));
  for (const parser of localized.formats)
    rateRow(row.format, parser.format, row.format === parser.format ? 'Success' : 'SyntaxError');
}
for (const row of localized.amounts)
  rateRow(String(row.units), row.amount.toFixed(2), row.amount.toFixed(2));
for (const row of localized.display)
  rateRow(row.culture, row.text);
const commaRate = localized.formats.find(row => row.format === 'DecimalComma');
assert(pages.get(base.pathname + 'cookbook/localization/').samples.some(code =>
  code.includes(JSON.stringify(commaRate.text)) && code.includes('FormulaFormat.DecimalComma')),
  'Missing stored rate example');

const inputs = guideData('Cookbook/inputs');
const inputRow = (...cells) => checkRow('cookbook/inputs', ...cells);
for (const row of inputs.formulas)
  inputRow(row.formula, '[' + row.names.join(', ') + ']');
const conditional = inputs.formulas.find(row => row.formula === 'if(rush, express, standard)');
for (const row of inputs.branches)
  inputRow(String(row.rush), conditional.names.join(', '), row.reads.join(', '));
for (const row of inputs.objects)
  inputRow(row.owner ? 'Expression owner' : 'Variable named rates', row.formula, row.names.join(', '));
for (const row of inputs.casing)
  inputRow(String(row.sensitive), row.formula, row.names.join(', '));

const dispatch = guideData('Cookbook/dispatch');
const delivery = pages.get(base.pathname + 'cookbook/dispatch/');
assert(delivery.blocks.includes(dispatch.formula), 'Missing delivery formula');
assert(delivery.samples.some(code => code.includes('new DispatchRule(' + JSON.stringify(dispatch.formula) + ')')),
  'Delivery example must compile the displayed formula');
for (const row of dispatch.examples)
  checkRow('cookbook/dispatch', row.zone, String(row.weightKg), String(row.accepted), String(row.expectedCalls));
checkRow('cookbook/dispatch', 'parcel.Zone = "A"', 'true');
checkRow('cookbook/dispatch', 'carrier.Serves(parcel.Zone)', 'false');

const recipes = globSync('../examples/csharp/Cookbook/*.cs');
assert(recipes.length >= 4, 'Missing cookbook recipes');
for (const file of recipes) {
  const source = readFileSync(file, 'utf8').replace(/[\r\n]/g, '').trim();
  const matches = [...pages.values()].filter(page =>
    page.url.pathname.startsWith(base.pathname + 'cookbook/') && page.samples.includes(source));
  assert.equal(matches.length, 1, 'Expected one recipe showing ' + file);
  assert(links.some(([from, href]) => from.pathname === base.pathname + 'developer-guide/compilation/' &&
    new URL(href, from).pathname === matches[0].url.pathname), 'Missing cookbook navigation for ' + file);
}
for (const row of guideData('DeveloperGuide/errors'))
  checkRow('developer-guide/errors', row.expression, String(row.boxes ?? '—'), row.compilation, row.evaluation ?? '—');
const owners = guideData('DeveloperGuide/owners');
uniqueKeys(owners.collisions, 'key');
for (const row of owners.access)
  checkRow('developer-guide/owners', row.member, row.declaration, row.standard, row.expanded);
for (const row of owners.collisions)
  checkRow('developer-guide/owners', row.source, row.expression, row.result);
checkRow('developer-guide/security', '3.00m + weight * 1.25m', 'weight', '5.50');
checkRow('developer-guide/security', 'shipping.Quote(weight)', 'weight', '5.50');
checkRow('developer-guide/security', 'pricing.Shipping(1200m)', 'UndefinedName');
checkRow('developer-guide/reuse', 'false', '3', 'Int32');
checkRow('developer-guide/reuse', 'true', '3.5', 'Double');
checkRow('developer-guide/reuse', '10000', '170000', '600110000');
checkRow('developer-guide/imports', 'price(1200m)', '120', '0', '1080');
checkRow('developer-guide/imports', 'math.Abs(-7m)', 'UndefinedName');
checkRow('developer-guide/imports', 'string.Empty', '""');
checkRow('developer-guide/imports', 'wholesale.Discount(amount)', '180');
checkRow('developer-guide/compilation', 'units / 2', 'double', '3.0');
checkRow('developer-guide/compilation', 'units / 2.0', 'int', 'Compilation fails with TypeMismatch');
const cloning = guideData('DeveloperGuide/cloning');
uniqueKeys(cloning, 'resource');
for (const row of cloning)
  checkRow('developer-guide/cloning', row.resource, row.same, row.context, row.expression);
checkRow('developer-guide/cloning', 'Associated calculation engine', 'Detached', 'Detached', 'Preserved');
checkRow('developer-guide/cloning', 'Compiled expression clone', '5', '10', '15', '15');
checkRow('developer-guide/cloning', 'Change original units to 4', '3', '53', '53');
const models = guideData('CalculationEngine/engine-results');
for (const row of [...models.totals, ...models.calls])
  checkRow('calculation-engine/linked', row.step, String(row.simple ?? '—'), String(row.graph));
checkRow('calculation-engine/simple', 'SUBTOTAL', 'InvalidOperationException');
const batch = guideData('CalculationEngine/batch');
uniqueKeys(batch.definitions, 'name');
for (const row of batch.definitions)
  checkRow('calculation-engine/batches', row.name, row.expression);
for (const row of batch.cases)
  checkRow('calculation-engine/batches', row.stage, row.name ? row.name + ' = ' + row.expression : 'None',
    (row.error ?? 'None') + (row.reason ?? ''), row.preserved ? 'Preserved' : 'Cleared');

const graph = guideData('CalculationEngine/graph-results');
uniqueKeys(graph.nodes, 'name');
const graphRow = (...cells) => checkRow('calculation-engine/graph', ...cells.map(String));
for (const row of graph.refresh)
  graphRow(row.roots === null ? 'No recalculation' : 'Recalculate(' + row.roots.map(n => '"' + n + '"').join(', ') + ')', row.subtotal, row.total);
for (const row of graph.nodes) {
  graphRow(row.name, row.formula, row.initial, row.updated);
  graphRow(row.name, row.retained ? 'Yes' : 'No');
}
for (const row of graph.recovery)
  graphRow(row.step, row.units, row.subtotal, row.ratio);
const pricing = guideData('Cookbook/pricing');
uniqueKeys(pricing.rules, 'name');
const priceRow = (...cells) => checkRow('cookbook/pricing', ...cells);
const invoice = pages.get(base.pathname + 'cookbook/pricing/');
const discount = pricing.rules.find(row => row.name === 'Quantity discount').formula;
assert(invoice.blocks.includes(discount), 'Missing discount formula');
assert(invoice.samples.some(code => code.includes(JSON.stringify(discount))), 'Missing discount constructor example');
for (const row of pricing.rules)
  priceRow(row.name, row.formula, row.amount.toFixed(2));
for (const row of pricing.threshold)
  priceRow(String(row.quantity), row.unitPrice.toFixed(2), row.before.toFixed(2), row.percent + '%', row.amount.toFixed(2));
for (const row of pricing.literals)
  priceRow(row.text, row.type);
for (const row of pricing.rounding)
  priceRow(String(row.quantity), row.unitPrice.toFixed(3), row.raw.toFixed(3), row.even.toFixed(2), row.away.toFixed(2));
priceRow('Round each line', '21.10 + 21.10', pricing.invoice.perLine.toFixed(2));
priceRow('Round once at the end', 'Round(21.105 + 21.105, 2)', pricing.invoice.atEnd.toFixed(2));
const revision = process.env.PUBLIC_DOCS_REVISION;
async function localFile(url) {
  assert.equal(url.origin, base.origin);
  assert(url.pathname.startsWith(base.pathname));
  const file = url.pathname.slice(base.pathname.length) + (url.pathname.endsWith('/') ? 'index.html' : '');
  return new Response(await readFile('dist/' + file));
}
if (revision) {
  assert.match(revision, /^[a-f0-9]{40}$/);
  assert(version, 'A release artifact must identify the verified package');
  await checkLive({ version, revision }, localFile);
} else {
  await checkSearch(localFile);
}
for (const page of pages.values()) {
  assert.equal(page.label, version || 'Development', page.url.href);
  assert.equal(page.version, version || undefined, page.url.href);
  assert.equal(page.revision, revision, page.url.href);
  assert(links.some(([from, href]) => from === page.url && new URL(href, from).pathname === '/Flee/licensing/'),
    'Missing licensing link on ' + page.url.href);
}
assert(readFileSync('dist/third-party-notices.txt', 'utf8').includes('MIT License'));
const licensing = readFileSync('dist/licensing/index.html', 'utf8');
for (const term of ['CC BY 4.0', 'MIT-0', 'LGPL-3.0-only', '/Flee/third-party-notices.txt'])
  assert(licensing.includes(term), 'Missing reuse information ' + term);

console.log('Checked rendered examples, links, search and licensing on ' + pages.size + ' pages.');
