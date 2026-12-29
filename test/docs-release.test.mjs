import assert from 'node:assert/strict';
import test from 'node:test';
import { readFileSync, mkdirSync, mkdtempSync, writeFileSync, rmSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';
import { readPolicy, latest, verifyRecord, selectSource, selectPublication, requireCurrent } from '../tools/docs-release.mjs';
import { checkPages } from './check-live-docs.mjs';

const tag = 'a'.repeat(40);
const revision = 'b'.repeat(40);
const release = version => ({
  tag_name: 'v' + version, id: 25, target_commitish: tag, prerelease: version.includes('-'),
  published_at: '2026-12-01', draft: false
});
const stable = release('2.0.1');
const correction = { version: '2.0.1', revision };

test('publish only stable public versions, even before the first stable release', () => {
  const previews = ['2.0.1-preview.20', '2.0.1-rc.2', '3.0.0-rc.1'].map(release);
  assert.equal(latest([...previews, { ...stable, draft: true }, { ...stable, published_at: null },
    release('2.1.0-bad'), release('3.0.1+other'), { ...stable, prerelease: true },
    { ...previews[0], prerelease: false }]), undefined);
  assert.equal(latest([...previews, stable]), stable);
});

test('select the highest stable version even after a maintenance release', () => {
  const newest = release('2.10.0');
  assert.equal(latest([newest, release('2.9.9'), release('2.0.15')]), newest);
});

test('validate the checked-in Pages configuration', () => {
  readPolicy(readFileSync(new URL('../docs/development/pages.json', import.meta.url), 'utf8'));
});

test('malformed corrections must never silently select the release tag', () => {
  const parse = config => readPolicy(JSON.stringify(config));
  assert.equal(parse({ correction: null }), null);
  assert.deepEqual(parse({ correction }), correction);
  for (const data of [{}, { allowPrerelease: true, correction: null }, { corrections: null },
    { correction: { verison: '2.0.1', revision } }, { correction: { ...correction, extra: true } },
    { correction: { ...correction, revision: 'abc' } }, { correction: false },
    ...['v2.0.1', '2.0.1-preview.1', '2.00.1', '2.0'].map(version => ({ correction: { version, revision } }))])
    assert.throws(() => parse(data));
});

const body = 'Reviewed guide release\n';
const record = {
  draftId: '25', version: '2.0.1', commit: tag, dryRun: false, runId: '35', candidateId: '8',
  workflowRevision: 'c'.repeat(40), sourceBranch: 'release/2.0', notesRevision: revision,
  notesSha256: createHash('sha256').update(body).digest('hex'),
  sha256: Object.fromEntries(['FleeNext.2.0.1.nupkg', 'FleeNext.2.0.1.snupkg', 'source.zip']
    .map(name => [name, createHash('sha256').update(name).digest('hex')]))
};

test('bind automatic builds and manual retries to the successful master run and published bytes', () => {
  const run = { id: 35, head_sha: record.workflowRevision, head_branch: 'master',
    head_repository: { full_name: 'Liwoj/Flee' }, path: '.github/workflows/release.yml',
    event: 'workflow_dispatch', conclusion: 'success' };
  const published = { ...stable, body, assets: Object.entries(record.sha256)
    .map(([name, hash]) => ({ name, state: 'uploaded', digest: 'sha256:' + hash })) };
  verifyRecord(published, record, run);
  const api = path => ({ 'releases/25': published, 'actions/runs/35': run })[path];
  const git = command => ({ 'rev-parse': tag, show: body, 'rev-list': '0' })[command];
  const selection = selectPublication([stable], record, '35', null, git, api);
  assert.equal(selection.revision, record.notesRevision);
  requireCurrent(selectPublication([stable], selection, '35', null, git, api), selection);
  assert.throws(() => selectPublication([stable], record, '36', null, git, api));
  assert.equal(selectPublication([stable], { ...record, dryRun: true }), undefined);
  assert.equal(selectPublication([stable], { ...record, version: '2.1.0-rc.2' }), undefined);
  assert.equal(selectPublication([stable, release('2.1.0')], record), undefined);
  for (const patch of [{ dryRun: true }, { dryRun: undefined }, { version: '2.0.1-rc.2' },
    { draftId: '26' }, { commit: revision }, { workflowRevision: tag }, { runId: '5' },
    { sourceBranch: 'release/2.1' }, { sourceBranch: 'master' }, { sha256: {} }])
    assert.throws(() => verifyRecord(published, { ...record, ...patch }, run));
  for (const patch of [{ conclusion: 'failure' }, { head_branch: 'topic' }, { path: 'other' },
    { event: 'pull_request' }, { head_repository: { full_name: 'fork/Flee' } }])
    assert.throws(() => verifyRecord(published, record, { ...run, ...patch }));
  for (const patch of [{ body: 'changed' }, { assets: published.assets.slice(1) },
    { assets: [...published.assets, { name: 'extra.zip' }] }])
    assert.throws(() => verifyRecord({ ...published, ...patch }, record, run));
});

test('use approved docs before synchronization, after retirement and for a docs-only retry', t => {
  const scratch = fileURLToPath(new URL('../.scratch/', import.meta.url));
  mkdirSync(scratch, { recursive: true });
  const cwd = mkdtempSync(scratch + 'pages-');
  t.after(() => rmSync(cwd, { recursive: true, force: true }));
  const git = (...args) => execFileSync('git', ['-c', 'user.name=Tester', '-c', 'user.email=test@example.invalid',
    '-c', 'commit.gpgSign=false', '-c', 'tag.gpgSign=false', '-c', 'core.hooksPath=.git/no-hooks',
    '-c', 'core.autocrlf=false', ...args], { cwd, encoding: 'utf8' });
  const save = () => {
    git('add', '-A');
    git('commit', '--allow-empty', '-qm', 'change');
    return git('rev-parse', 'HEAD').trim();
  };
  git('init', '-q', '-b', 'master');
  const workflowRevision = save();
  git('switch', '-qc', 'release/2.0');
  const commit = save();
  git('tag', 'v2.0.1');
  mkdirSync(cwd + '/docs/release-notes', { recursive: true });
  writeFileSync(cwd + '/docs/release-notes/2.0.1.md', body);
  const notesRevision = save();
  writeFileSync(cwd + '/docs/guide.md', 'typo fixed');
  const corrected = { ...correction, revision: save() };
  writeFileSync(cwd + '/package.csproj', 'not documentation');
  const tip = save();
  git('switch', '-q', 'master');
  const pin = { ...record, commit, workflowRevision, notesRevision };
  const api = path => {
    if (path.startsWith('rules/'))
      return ['creation', 'pull_request', 'non_fast_forward', 'deletion', 'required_status_checks'].map(type => ({ type }));
    if (path.startsWith('compare/')) {
      const base = path.slice(8, 48);
      assert.equal(path, 'compare/' + base + '...' + tip + '?per_page=1');
      return { status: 'ahead', merge_base_commit: { sha: git('merge-base', base, tip).trim() } };
    }
    return { name: pin.sourceBranch, protected: true, commit: { sha: tip } };
  };
  assert.equal(selectSource(pin, null, git, api), notesRevision);
  assert.equal(selectSource(pin, corrected, git, api), corrected.revision);
  assert.throws(() => selectSource(pin, null, git, path => ({ ...api(path), protected: false })));
  assert.throws(() => selectSource(pin, null, git, path => path.startsWith('rules/') ? api(path).slice(1) : api(path)), /creation/);
  assert.throws(() => selectSource(pin, null, git, path => path.startsWith('compare/') ? { status: 'diverged' } : api(path)));
  assert.throws(() => selectSource(pin, { ...correction, revision: tip }, git, api), /only the guide/);
  assert.throws(() => selectSource({ ...pin, commit: tip }, null, git, api), /Tag changed/);
  git('merge', '--no-ff', '-qm', 'sync', tip);
  git('branch', '-d', 'release/2.0');
  assert.equal(selectSource(pin, corrected, git), corrected.revision);
  assert.equal(selectSource(pin, { ...correction, version: '2.1.0' }, git), notesRevision);
});

test('live checks reject stale HTML, missing deep links and missing notices', async () => {
  const fetchPage = async url => {
    assert.equal(url.origin + '/Flee/', 'https://liwoj.github.io/Flee/');
    assert(url.pathname.startsWith('/Flee/'));
    if (url.pathname.startsWith('/Flee/_astro/')) return new Response('asset');
    return new Response('data-flee-version="2.0.1" data-docs-revision="' + revision +
      '" href="/Flee/licensing/" id="compilation" data-migration-group="unsigned" ' +
      '<link rel="stylesheet" href="/Flee/_astro/site.css"><script src="/Flee/_astro/site.js"></script>' +
      'CC BY 4.0 MIT-0 LGPL-3.0-only /Flee/third-party-notices.txt MIT License');
  };
  await checkPages(correction, fetchPage);
  await assert.rejects(checkPages({ ...correction, revision: tag }, fetchPage));
  for (const path of ['reference/errors/', 'third-party-notices.txt', 'site.js', 'site.css'])
    await assert.rejects(checkPages(correction, url => url.pathname.endsWith(path)
      ? new Response('', { status: 404 }) : fetchPage(url)));
});

test('a queued deployment cannot replace a newer release or correction', () => {
  const built = { version: '2.0.1', revision, releaseId: '25' };
  requireCurrent({ ...built }, built);
  for (const patch of [{ releaseId: '35' }, { version: '2.1.0' }, { revision: tag }])
    assert.throws(() => requireCurrent({ ...built, ...patch }, built), /Superseded/);
  assert.throws(() => requireCurrent(undefined, built), /Superseded/);
});

const { parse } = createRequire(new URL('../docs/site/package.json', import.meta.url))('yaml');
const workflow = name => parse(readFileSync(new URL('../.github/workflows/' + name + '.yml', import.meta.url), 'utf8'));
const pages = workflow('pages');

test('publication listens for the actual release workflow and consumes its record', () => {
  const producer = workflow('release');
  assert.deepEqual(pages.on.workflow_run.workflows, [producer.name]);
  assert.deepEqual(pages.on.workflow_run.branches, ['master']);
  assert.deepEqual(pages.on.workflow_run.types, ['completed']);
  const build = pages.jobs.build;
  assert(build.if.includes("workflow_run.path == '.github/workflows/release.yml'"));
  assert(build.if.includes("workflow_run.conclusion == 'success'"));
  const review = producer.jobs.review.steps;
  const record = review.find(step => step.id === 'record');
  for (const field of ['dryRun', 'draftId', 'commit', 'version', 'runId', 'workflowRevision', 'notesRevision', 'sourceBranch', 'notesSha256', 'sha256', 'candidateId'])
    assert.match(record.run, new RegExp('^ +' + field + ' = ', 'm'));
  const artifact = review.find(step => step.with?.name === 'release-record');
  const download = build.steps.find(step => step.with?.name === 'release-record');
  assert.equal(artifact.with.path, 'candidate.json');
  assert(download.with['run-id'].includes('workflow_run.id'));
  assert(download.with['run-id'].includes('inputs.release_run_id'));
  assert(pages.on.workflow_dispatch.inputs.release_run_id.required);
  const locate = build.steps.find(step => step.id === 'record');
  assert(locate.run.includes('$GITHUB_EVENT_NAME" == workflow_dispatch && -f "$archived"'));
  assert(download.if.includes('!steps.record.outputs.archive'));
  assert(build.steps.find(step => step.id === 'select').env.RECORD.includes('steps.record.outputs.archive ||'));
  assert.equal(pages.jobs.deploy.permissions.actions, 'read');
  assert(build.steps.find(step => step.id === 'select').env.RECORD.includes(artifact.with.path));
});

test('publication steps use optional version and revision outputs and skip an empty selection', () => {
  const { steps, outputs } = pages.jobs.build;
  const select = steps.findIndex(step => step.id === 'select');
  assert(select >= 0);
  for (const step of steps.slice(select + 1))
    assert.equal(step.if, 'steps.select.outputs.selection');

  const version = '${{ steps.select.outputs.version }}';
  const revision = '${{ steps.select.outputs.revision }}';
  const examples = steps.find(step => step.run?.includes('Test-DocumentationPackage.ps1'));
  const site = steps.find(step => step.uses === './.github/actions/build-docs');
  assert.equal(steps.find(step => step.id === 'verify').env.VERSION, version);
  assert.equal(steps.find(step => step.id === 'verify').env.SELECTION, '${{ steps.select.outputs.selection }}');
  assert.equal(examples.env.VERSION, version);
  assert.equal(examples.env.REVISION, revision);
  assert.equal(site.env.PUBLIC_FLEE_VERSION, version);
  assert.equal(site.env.PUBLIC_DOCS_REVISION, revision);
  assert.equal(outputs.selection, '${{ steps.select.outputs.selection }}');
  assert.equal(pages.jobs.deploy.if, 'needs.build.outputs.selection');
});

test('PRs always report examples and site, only expensive steps can opt out', () => {
  const checks = workflow('docs');
  assert.equal(checks.on.pull_request, null);
  assert.equal(checks.on.workflow_dispatch, null);
  const { examples, site } = checks.jobs;
  assert.deepEqual(examples.strategy.matrix.os, ['ubuntu-latest', 'windows-latest']);
  assert(!examples.if && !site.if);
  assert(examples.steps.some(step => !step.if && step.run?.includes('dotnet test test/Flee.Documentation.Tests')));
  const [checkout, decision, build, tests, rendering] = site.steps;
  assert.equal(checkout.with['fetch-depth'], 0);
  assert.equal(decision.id, 'inputs');
  assert.equal(decision.if, '${{ !inputs.version }}');
  assert.match(decision.run, /Test-DocumentationBuildRequired\.ps1/);
  assert.equal(build.uses, './.github/actions/build-docs');
  assert.equal(tests.run, 'node --test test/docs-release.test.mjs');
  assert.equal(rendering.run, 'pnpm --dir docs/site build');
  for (const step of [build, tests, rendering])
    assert.equal(step.if, "steps.inputs.outputs.skip != 'true'");
});

test('release jobs separate selected source from trusted workflow and bind the same artifact', () => {
  const release = workflow('release');
  const inputs = release.on.workflow_dispatch.inputs;
  assert.equal(inputs.source_branch.default, 'master');
  assert.equal(inputs.source_revision.default, 'HEAD');
  assert.equal(inputs.dry_run.default, true);
  const { propose, validate, documentation, draft, review, publish } = release.jobs;
  const proposal = propose.steps.find(step => step.id === 'proposal').run;
  assert.match(proposal, /Test-ReleaseBaseline\.ps1 -Branch \$pin\.SourceBranch -Commit \$pin\.Commit\s+\$release = .*Get-ReleaseProposal/);
  for (const job of [propose, draft, review, publish]) {
    const checkout = job.steps.find(step => step.uses?.startsWith('actions/checkout@'));
    assert.equal(checkout.with.ref, '${{ github.sha }}');
    assert.equal(checkout.with['fetch-depth'], 0);
    assert.equal(checkout.with['persist-credentials'], false);
    assert(job.steps.some(step => step.run?.includes('Test-ReleaseContext.ps1')));
  }
  for (const job of [validate, documentation])
    assert.equal(job.with.source_revision, '${{ needs.propose.outputs.source_revision }}');
  assert.equal(documentation.with.notes_revision, '${{ needs.propose.outputs.notes_revision }}');
  const ci = workflow('ci');
  const docs = workflow('docs');
  assert.deepEqual(ci.permissions, { contents: 'read' });
  for (const job of [ci.jobs.package, ci.jobs.test, docs.jobs.examples])
    assert.equal(job.steps[0].with.ref, '${{ inputs.source_revision }}');
  assert.equal(docs.jobs.site.steps[0].with.ref, '${{ inputs.notes_revision }}');
  assert.equal(ci.jobs.provenance.steps[0].with.ref, '${{ github.sha }}');
  assert.equal(ci.jobs.provenance.steps[1].with.ref, '${{ inputs.source_revision }}');
  for (const job of [ci.jobs.provenance, ci.jobs.test])
    assert.equal(job.steps.find(step => step.with?.['artifact-ids']).with['artifact-ids'],
      '${{ needs.package.outputs.candidate_id }}');
  assert.equal(ci.on.workflow_call.outputs.hashes.value, '${{ jobs.provenance.outputs.hashes }}');
  for (const job of [draft, review, publish])
    assert.equal(job.steps.find(step => step.with?.path === 'artifacts/package').with['artifact-ids'],
      '${{ needs.validate.outputs.candidate_id }}');
  assert.equal(publish.environment, 'nuget');
  assert.equal(publish.permissions['id-token'], 'write');
  assert.equal(publish.steps.filter(step => step.run?.includes('Test-ReleaseContext.ps1')).length, 3);
});

test('stable drafts and dry runs require successful checks for the proposed version', () => {
  const { documentation, draft, review } = workflow('release').jobs;
  assert.equal(documentation.if, "inputs.channel == 'stable'");
  assert.equal(documentation.uses, './.github/workflows/docs.yml');
  assert.equal(documentation.with.version, '${{ needs.propose.outputs.version }}');
  const checks = workflow('docs');
  assert(checks.on.workflow_call.inputs.version.required);
  const rendering = checks.jobs.site.steps.find(step => step.env?.PUBLIC_FLEE_VERSION);
  assert.equal(rendering.env.PUBLIC_FLEE_VERSION, "${{ inputs.version || '2.0.1' }}");
  for (const job of [draft, review]) {
    assert(job.needs.includes('documentation'));
    assert(job.if.includes('!cancelled()'));
    assert(job.if.includes("needs.validate.result == 'success'"));
    assert(job.if.includes("(inputs.channel != 'stable' || needs.documentation.result == 'success')"));
  }
});

test('PRs are read-only and only the protected deployment can write Pages', () => {
  const checks = workflow('docs');
  assert.deepEqual(Object.keys(pages.on).sort(), ['workflow_dispatch', 'workflow_run']);
  for (const file of [checks, pages]) {
    assert.deepEqual(file.permissions, { contents: 'read' });
    for (const job of Object.values(file.jobs)) {
      if (job === pages.jobs.deploy) continue;
      assert(!Object.values(job.permissions ?? {}).includes('write'));
    }
  }
  const deploy = pages.jobs.deploy;
  assert.equal(deploy.concurrency.queue, 'max');
  assert(!deploy.concurrency['cancel-in-progress']);
  assert.equal(deploy.environment.name, 'github-pages');
  assert.equal(deploy.permissions.pages, 'write');
  assert.equal(deploy.permissions['id-token'], 'write');
  const composite = parse(readFileSync(new URL('../.github/actions/build-docs/action.yml', import.meta.url), 'utf8'));
  const jobs = [...Object.values(checks.jobs), ...Object.values(pages.jobs), composite.runs];
  for (const step of jobs.flatMap(job => job.steps))
    if (step.uses && !step.uses.startsWith('./')) assert.match(step.uses, /@[0-9a-f]{40}$/);
});
