import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

const areas = [
  {
    label: 'No stable release notes impact',
    matches: path => path.startsWith('docs/release-notes/next/') && path.endsWith('.md'),
    update: 'a Markdown fragment under docs/release-notes/next/'
  },
  {
    label: 'No documentation impact',
    matches: path => (path.startsWith('docs/site/src/content/docs/') && /\.mdx?$/.test(path)) ||
      (path.startsWith('docs/examples/') && !path.startsWith('docs/examples/schemas/') &&
        /\.(cs|json|txt)$/.test(path)),
    update: 'a guide or migration page under docs/site/src/content/docs/ or an example under docs/examples/'
  }
];

// Only standalone template checkboxes count. Ignore quoted or fenced examples.
function checkedBoxes(body) {
  const checked = new Set();
  let fence;
  let comment = false;
  for (const line of (body ?? '').split(/\r?\n/)) {
    if (fence) {
      if (fence.test(line)) fence = undefined;
      continue;
    }
    const marker = !comment && /^ {0,3}(`{3,}(?=[^`]*$)|~{3,})/.exec(line)?.[1];
    if (marker) {
      fence = new RegExp('^ {0,3}' + marker[0] + '{' + marker.length + ',}\\s*$');
      continue;
    }
    // Only paired backtick runs of the same length shield a comment opener.
    const lastTick = new Map();
    for (const tick of line.matchAll(/`+/g)) lastTick.set(tick[0].length, tick.index);
    let span = 0;
    let visible = '';
    let offset = 0;
    for (const { 0: token, index } of line.matchAll(/`+|<!--|-->/g)) {
      if (!comment && token[0] === '`') {
        if (span === token.length) span = 0;
        else if (!span && lastTick.get(token.length) > index) span = token.length;
      }
      if (span || token !== (comment ? '-->' : '<!--')) continue;
      if (!comment) visible += line.slice(offset, index);
      offset = index + token.length;
      comment = !comment;
    }
    if (!comment) visible += line.slice(offset);
    const task = /^ {0,3}- +\[[xX]\] +(.+?)\s*$/.exec(visible);
    if (task) checked.add(task[1]);
  }
  return checked;
}

export function assessImpact(paths, body) {
  if (!paths.some(path => path.startsWith('src/Flee/'))) return [];
  const checked = checkedBoxes(body);
  const errors = [];
  for (const { label, matches, update } of areas) {
    if (paths.some(matches)) {
      if (checked.has(label)) errors.push(`Matching files changed. Clear "${label}" in the PR description.`);
    } else if (!checked.has(label)) {
      errors.push(`Update ${update} or check "- [x] ${label}" in the PR description.`);
    }
  }
  return errors;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const { pull_request: pr } = JSON.parse(readFileSync(process.env.GITHUB_EVENT_PATH, 'utf8'));
  const base = pr.base.sha;
  const head = pr.head.sha;
  if (![base, head].every(sha => /^[0-9a-f]{40}$/.test(sha))) throw Error('Expected base and head commit IDs.');
  // The PR starts at the merge base. A rename counts as removal and addition.
  const paths = execFileSync('git', ['diff', '--name-only', '--no-renames', '-z', base + '...' + head, '--'],
    { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 }).split('\0');
  const errors = assessImpact(paths, pr.body);
  for (const error of errors) console.error('::error::' + error);
  if (errors.length) process.exitCode = 1;
  else console.log('Change impact check passed.');
}
