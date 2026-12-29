import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { appendFileSync, readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

const sha = /^[a-f0-9]{40}$/;
const version = /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/;

export function readPolicy(json) {
  const policy = JSON.parse(json);
  assert.deepEqual(Object.keys(policy), ['correction'], 'Expected only correction in pages.json');
  const { correction } = policy;
  if (correction !== null) {
    assert.deepEqual(Object.keys(correction).sort(), ['revision', 'version'], 'Expected version and revision');
    assert.match(correction.version, version, 'Use a stable version without a v prefix');
    assert.match(correction.revision, sha, 'Use the full lowercase commit SHA');
  }
  return correction;
}

// Publishing an older maintenance release must not roll the site back.
export function latest(releases) {
  return releases.filter(r => !r.draft && r.published_at && r.prerelease === false &&
    r.tag_name.startsWith('v') && version.test(r.tag_name.slice(1)))
    .sort((a, b) => b.tag_name.localeCompare(a.tag_name, 'en', { numeric: true }))[0];
}

export function verifyRecord(release, record, run) {
  assert.equal(record.dryRun, false);
  assert.equal(record.draftId, String(release.id));
  assert.equal('v' + record.version, release.tag_name);
  assert.match(record.version, version);
  assert.match(record.candidateId, /^[1-9]\d*$/);
  assert.equal(record.runId, String(run.id));
  assert.equal(run.event, 'workflow_dispatch');
  assert.equal(run.path, '.github/workflows/release.yml');
  assert.equal(run.head_repository.full_name, 'Liwoj/Flee');
  assert.equal(run.head_branch, 'master');
  assert.equal(run.conclusion, 'success');
  assert.equal(record.workflowRevision, run.head_sha);
  for (const id of [record.workflowRevision, record.commit, record.notesRevision]) assert.match(id, sha);
  assert.equal(record.commit, release.target_commitish);
  if (record.sourceBranch === 'master') assert.equal(record.notesRevision, record.workflowRevision);
  else assert.equal(record.sourceBranch, 'release/' + record.version.split('.').slice(0, 2).join('.'));
  assert(release.body?.trim());
  assert.equal(record.notesSha256, digest(release.body));
  const names = ['FleeNext.' + record.version + '.nupkg', 'FleeNext.' + record.version + '.snupkg', 'source.zip'];
  assert.deepEqual(Object.keys(record.sha256).sort(), names);
  assert.equal(release.assets.length, names.length);
  for (const name of names) {
    assert.match(record.sha256[name], /^[a-f0-9]{64}$/);
    const assets = release.assets.filter(asset => asset.name === name);
    assert.equal(assets.length, 1);
    assert.equal(assets[0].state, 'uploaded');
    assert.equal(assets[0].digest, 'sha256:' + record.sha256[name]);
  }
}

const digest = value => createHash('sha256').update(value).digest('hex');

export function selectSource(record, correction, git, api) {
  const { commit, workflowRevision, notesRevision, sourceBranch, version } = record;
  assert.equal(git('rev-parse', '--verify', 'refs/tags/v' + version).trim(), commit, 'Tag changed');
  git('merge-base', '--is-ancestor', workflowRevision, 'HEAD');
  git('merge-base', '--is-ancestor', commit, notesRevision);
  assert.equal(digest(git('show', notesRevision + ':docs/release-notes/' + version + '.md')), record.notesSha256);

  // After synchronization the original maintenance branch can be retired.
  function requireReviewed(id) {
    if (git('rev-list', '--count', 'HEAD..' + id).trim() === '0') return;
    assert.notEqual(sourceBranch, 'master');
    const ref = encodeURIComponent(sourceBranch);
    const branch = api('branches/' + ref);
    assert.equal(branch.name, sourceBranch);
    assert.equal(branch.protected, true);
    const rules = api('rules/branches/' + ref);
    for (const type of ['creation', 'pull_request', 'non_fast_forward', 'deletion', 'required_status_checks'])
      assert(rules.some(rule => rule.type === type), 'Missing branch protection: ' + type);
    assert.match(branch.commit.sha, sha);
    // The live tip may have advanced since checkout.
    if (branch.commit.sha !== id) {
      const comparison = api('compare/' + id + '...' + branch.commit.sha + '?per_page=1');
      assert.equal(comparison.status, 'ahead');
      assert.equal(comparison.merge_base_commit.sha, id);
    }
  }
  requireReviewed(notesRevision);
  if (!correction || correction.version !== version) return notesRevision;
  const revision = correction.revision;
  assert.match(revision, sha);
  git('merge-base', '--is-ancestor', notesRevision, revision);
  requireReviewed(revision);
  const files = git('diff', '--no-renames', '--name-only', '-z', notesRevision, revision, '--').split('\0').filter(Boolean);
  assert(files.length > 0 && files.every(file => /^(docs\/|test\/Flee\.(Documentation\.Tests|Migration|InstallationCheck|FirstExpression)\/)/.test(file)),
    'A correction must change only the guide and its tests relative to the reviewed documentation');
  return revision;
}

export function requireCurrent(selection, expected) {
  assert.deepEqual(selection, expected, 'Superseded Pages build');
}

function resolve() {
  const git = (...args) => execFileSync('git', args, { encoding: 'utf8' });
  const api = path => JSON.parse(execFileSync('gh', ['api', 'repos/Liwoj/Flee/' + path], { encoding: 'utf8' }));
  const correction = readPolicy(readFileSync('docs/development/pages.json', 'utf8'));
  const releases = execFileSync('gh', ['api', '--paginate',
    'repos/Liwoj/Flee/releases?per_page=100', '--jq',
    '.[] | {id,tag_name,target_commitish,draft,prerelease,published_at}'], { encoding: 'utf8' })
    .trim().split(/\r?\n/).filter(Boolean).map(line => JSON.parse(line));
  const record = process.env.EXPECTED ? JSON.parse(process.env.EXPECTED) :
    JSON.parse(readFileSync(process.env.RECORD, 'utf8'));
  const runId = process.env.EXPECTED ? record.runId : process.env.RELEASE_RUN_ID;
  return selectPublication(releases, record, runId, correction, git, api);
}

export function selectPublication(releases, record, runId, correction, git, api) {
  const highest = latest(releases);
  if (!highest || record.dryRun === true || record.version !== highest.tag_name.slice(1)) return;
  assert.match(runId, /^[1-9]\d*$/);
  assert.equal(record.runId, runId);
  const release = api('releases/' + highest.id);
  assert.equal(latest([release])?.tag_name, highest.tag_name);
  assert.equal(release.id, highest.id);
  verifyRecord(release, record, api('actions/runs/' + runId));
  const { version, commit, workflowRevision, sourceBranch, notesRevision, notesSha256, sha256,
    draftId, candidateId, dryRun } = record;
  const revision = selectSource(record, correction, git, api);
  return { version, revision, releaseId: draftId, draftId, candidateId, dryRun, runId,
    commit, workflowRevision, sourceBranch, notesRevision, notesSha256, sha256 };
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const selection = resolve();
  if (!process.env.EXPECTED && selection && process.env.GITHUB_STEP_SUMMARY) {
    const { version, revision, workflowRevision, sourceBranch, commit, notesRevision } = selection;
    const reason = revision !== notesRevision ? 'Reviewed documentation correction' : 'Approved documentation';
    appendFileSync(process.env.GITHUB_STEP_SUMMARY,
      `### FleeNext ${version} documentation\n\nWorkflow ${workflowRevision} · ${sourceBranch} · package ${commit}\n\n` +
      `${reason} · [${revision}](https://github.com/Liwoj/Flee/commit/${revision})\n`);
  }
  if (process.env.EXPECTED) {
    requireCurrent(selection, JSON.parse(process.env.EXPECTED));
  } else if (selection) {
    // Actions evaluates step environments even when a skipped run has no selection to parse.
    appendFileSync(process.env.GITHUB_OUTPUT,
      `version=${selection.version}\nrevision=${selection.revision}\nselection=${JSON.stringify(selection)}\n`);
    console.log(selection);
  } else if (process.env.GITHUB_EVENT_NAME === 'workflow_run') {
    console.log('No eligible publication from this release run.');
  } else {
    throw Error('No eligible published release.');
  }
}
