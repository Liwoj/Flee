import assert from 'node:assert/strict';
import test from 'node:test';
import { readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { readPolicy, latest, matchesRun, selectSource, requireCurrent } from '../tools/docs-release.mjs';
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

test('bind automatic builds to a successful publication of the selected release', () => {
  const record = { draftId: '25', version: '2.0.1', commit: tag, dryRun: false };
  assert(matchesRun(stable, record, tag));
  for (const patch of [{ dryRun: true }, { dryRun: undefined }, { version: '2.0.0' },
    { draftId: '26' }, { commit: revision }]) {
    assert(!matchesRun(stable, { ...record, ...patch }, tag));
  }
  assert(!matchesRun(stable, record, revision));
});

test('only a reviewed docs revision based on the matching tag can override the source', () => {
  const git = (...args) => args[0] === 'diff' ? 'docs/site/index.mdx\0test/Flee.Documentation.Tests/Guide.cs\0' : '';
  assert.equal(selectSource(stable, tag, null, git), tag);
  assert.equal(selectSource(stable, tag, correction, git), revision);
  assert.equal(selectSource(release('2.1.0'), tag, correction, git), tag);
  assert.throws(() => selectSource(stable, revision, null, git));
  assert.throws(() => selectSource(stable, tag, { ...correction, revision: 'master' }, git));
  assert.throws(() => selectSource(stable, tag, correction, () => { throw Error('not an ancestor'); }));
  for (const file of ['src/Flee/Flee.csproj', '.github/workflows/pages.yml', 'tools/Publish-Release.ps1']) {
    assert.throws(() => selectSource(stable, tag, correction, () => file), /only the guide/);
  }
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
  for (const field of ['dryRun', 'draftId', 'commit', 'version'])
    assert.match(record.run, new RegExp('^ +' + field + ' = ', 'm'));
  const artifact = review.find(step => step.with?.name === 'release-record');
  const download = build.steps.find(step => step.with?.name === 'release-record');
  assert.equal(artifact.with.path, 'candidate.json');
  assert(download.with['run-id'].includes('workflow_run.id'));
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
