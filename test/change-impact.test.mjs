import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';
import { assessImpact } from '../tools/change-impact.mjs';

const source = 'src/Flee/Parsing/ExpressionTokenizer.cs';
const fragment = 'docs/release-notes/next/modulo.md';
const guide = 'docs/site/src/content/docs/migration/flee-2-0-0-to-fleenext-2-0-1.mdx';
const notes = 'No stable release notes impact';
const docs = 'No documentation impact';
const checked = label => `- [x] ${label}`;
const both = `## Impact\r\n\r\n${checked(notes)}\r\n- [X] ${docs}\r\n`;

test('assess the two exemptions independently against the full PR diff', () => {
  for (const [extra, expected] of [[[], [notes, docs]], [[fragment], [docs]], [[guide], [notes]], [[fragment, guide], []]]) {
    for (const selected of [[], [notes], [docs], [notes, docs]]) {
      const body = [notes, docs].map(label => selected.includes(label) ? checked(label) : `- [ ] ${label}`).join('\n');
      const errors = assessImpact([source, ...extra], body);
      const failures = [notes, docs].filter(label => selected.includes(label) !== expected.includes(label));
      assert.equal(errors.length, failures.length, body);
      for (const label of failures) assert.ok(errors.some(message => message.includes(label)), label);
    }
  }
});

test('a library change or a description edit can change the result in either direction', () => {
  const paths = ['test/Flee.Documentation.Tests/GuideTests.cs', 'src/Flee.Tools/Tool.cs', fragment];
  assert.deepEqual(assessImpact(paths, both), []);
  paths.push(source);
  assert.equal(assessImpact(paths, null).length, 1);
  assert.deepEqual(assessImpact(paths, checked(docs)), []);
  assert.equal(assessImpact(paths, both).length, 1);
  assert.deepEqual(assessImpact([source], both), []);
  assert.deepEqual(assessImpact([...paths, guide], ''), []);
});

test('guide pages and executable example inputs or outputs each satisfy documentation', () => {
  for (const file of [
    guide, 'docs/site/src/content/docs/language/operators.md',
    'docs/examples/csharp/Reference/DeploymentCheck.cs',
    'docs/examples/language/arithmetic.json',
    'docs/examples/csharp/GettingStarted/output.txt'
  ]) assert.deepEqual(assessImpact([source, file], checked(notes)), [], file);
});

test('tooling, schemas, XML comments and consolidated notes cannot replace either update', () => {
  const paths = [
    source, 'src/Flee/Flee.xml', 'docs/release-notes/2.0.1.md', 'docs/release-notes/next/change.txt',
    'docs/development/releasing.md', 'docs/site/astro.config.ts', 'docs/site/src/content/docs/helper.ts',
    'docs/examples/schemas/expression-examples.schema.json', 'docs/examples/generate.mjs'
  ];
  assert.equal(assessImpact(paths, '').length, 2);
});

test('quoted, hidden and example checkboxes do not opt out', () => {
  for (const body of [
    `> ${checked(docs)}`, `<!--\n${checked(docs)}\n-->`,
    `\`\`\`markdown\n${checked(docs)}\n\`\`\``, `${checked(docs)} (example)`
  ]) assert.equal(assessImpact([source, fragment], body).length, 1, body);
});

test('comments and fences do not interfere with each other or the real template', () => {
  const template = fileURLToPath(new URL('../.github/PULL_REQUEST_TEMPLATE.md', import.meta.url));
  const body = readFileSync(template, 'utf8').replaceAll('- [ ]', '- [x]');
  assert.deepEqual(assessImpact([source], '~~~\n<!--\n~~~\n<!--\n```\n-->\n' + body), []);
});

test('inline code in the summary cannot hide later checkboxes', () => {
  for (const summary of ['```foo```', 'Use `<!--` to open a comment.', 'Try ``a ` <!--`` here.']) {
    assert.deepEqual(assessImpact([source], summary + '\n\n' + both), [], summary);
  }
  const hidden = '<!-- `\n' + both + '\n` -->';
  assert.equal(assessImpact([source], hidden).length, 2);
  assert.equal(assessImpact([source], '`unmatched <!--\n' + both + '\n-->').length, 2);
});

test('the event check uses both sides of renames and excludes base-only changes', t => {
  const root = fileURLToPath(new URL('../', import.meta.url));
  const scratch = resolve(root, '.scratch');
  mkdirSync(scratch, { recursive: true });
  const cwd = mkdtempSync(join(scratch, 'impact-'));
  t.after(() => rmSync(cwd, { recursive: true, force: true }));
  const git = (...args) => execFileSync('git', ['-c', 'core.hooksPath=.git/no-hooks', '-c', 'user.name=Tester',
    '-c', 'user.email=test@example.invalid', '-c', 'commit.gpgSign=false', ...args], { cwd, encoding: 'utf8' }).trim();
  function commit() {
    git('add', '-A');
    git('commit', '-qm', 'sample');
    return { sha: git('rev-parse', 'HEAD') };
  }
  git('init', '-q', '-b', 'main');
  for (const path of [source, fragment]) {
    mkdirSync(dirname(join(cwd, path)), { recursive: true });
    writeFileSync(join(cwd, path), path);
  }
  const start = commit();
  mkdirSync(dirname(join(cwd, guide)), { recursive: true });
  writeFileSync(join(cwd, guide), 'base only');
  const base = commit();
  git('checkout', '-q', '--detach', start.sha);
  renameSync(join(cwd, source), join(cwd, 'moved.cs'));
  renameSync(join(cwd, fragment), join(cwd, 'archived.md'));
  const head = commit();
  function check(body) {
    const event = join(cwd, 'event.json');
    writeFileSync(event, JSON.stringify({ pull_request: { base, head, body } }));
    return spawnSync(process.execPath, [join(root, 'tools/change-impact.mjs')],
      { cwd, env: { ...process.env, GITHUB_EVENT_PATH: event }, encoding: 'utf8' });
  }
  const missing = check(null);
  assert.equal(missing.status, 1);
  assert.match(missing.stderr, /No documentation impact/);
  assert.doesNotMatch(missing.stderr, /No stable release notes impact/);
  assert.equal(check(checked(docs)).status, 0);
});
