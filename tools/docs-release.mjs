import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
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

export function matchesRun(release, record, head) {
  return record.dryRun === false && record.commit === head && head === release.target_commitish &&
    String(record.draftId) === String(release.id) && 'v' + record.version === release.tag_name;
}

export function selectSource(release, tagCommit, correction, git) {
  assert.match(tagCommit, sha);
  assert.equal(tagCommit, release.target_commitish, 'Tag no longer matches the release');
  git('merge-base', '--is-ancestor', tagCommit, 'HEAD');
  if (!correction || correction.version !== release.tag_name.slice(1)) return tagCommit;
  const revision = correction.revision;
  assert.match(revision, sha);
  git('merge-base', '--is-ancestor', tagCommit, revision);
  git('merge-base', '--is-ancestor', revision, 'HEAD');
  const files = git('diff', '--no-renames', '--name-only', '-z', tagCommit, revision, '--').split('\0').filter(Boolean);
  assert(files.length > 0 && files.every(file => /^(docs\/|test\/Flee\.(Documentation\.Tests|Migration|InstallationCheck|FirstExpression)\/)/.test(file)),
    'A correction must change only the guide and its tests relative to the release');
  return revision;
}

export function requireCurrent(selection, expected) {
  assert.deepEqual(selection, expected, 'Superseded Pages build');
}

function resolve() {
  const git = (...args) => execFileSync('git', args, { encoding: 'utf8' });
  const correction = readPolicy(readFileSync('docs/development/pages.json', 'utf8'));
  const releases = execFileSync('gh', ['api', '--paginate',
    'repos/Liwoj/Flee/releases?per_page=100', '--jq',
    '.[] | {id,tag_name,target_commitish,draft,prerelease,published_at}'], { encoding: 'utf8' })
    .trim().split(/\r?\n/).filter(Boolean).map(line => JSON.parse(line));
  const release = latest(releases);
  if (!release) return;
  if (process.env.RECORD) {
    const record = JSON.parse(readFileSync(process.env.RECORD, 'utf8'));
    if (!matchesRun(release, record, process.env.RELEASE_HEAD)) return;
  }
  const version = release.tag_name.slice(1);
  const commit = git('rev-parse', '--verify', 'refs/tags/' + release.tag_name + '^{commit}').trim();
  const revision = selectSource(release, commit, correction, git);
  const reason = revision !== commit ? 'Reviewed documentation correction' :
    correction ? 'Release tag (correction applies to another release)' : 'Release tag';
  if (process.env.GITHUB_STEP_SUMMARY) {
    appendFileSync(process.env.GITHUB_STEP_SUMMARY,
      `### FleeNext ${version} documentation\n\n${reason} · [${revision}](https://github.com/Liwoj/Flee/commit/${revision})\n`);
  }
  return { version, revision, releaseId: String(release.id) };
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const selection = resolve();
  if (process.env.EXPECTED) {
    requireCurrent(selection, JSON.parse(process.env.EXPECTED));
  } else if (selection) {
    // Actions evaluates step environments even when a skipped run has no selection to parse.
    appendFileSync(process.env.GITHUB_OUTPUT,
      `version=${selection.version}\nrevision=${selection.revision}\nselection=${JSON.stringify(selection)}\n`);
    console.log(selection);
  } else if (process.env.RECORD) {
    console.log('No eligible publication from this release run.');
  } else {
    throw Error('No eligible published release.');
  }
}
