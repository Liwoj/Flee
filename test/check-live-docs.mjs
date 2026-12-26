import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { setTimeout as delay } from 'node:timers/promises';
import { pathToFileURL } from 'node:url';

const base = new URL('https://liwoj.github.io/Flee/');

const searchBase = new URL('pagefind/', base);
const migration = 'migration/flee-2-0-0-to-fleenext-2-0-1/';

async function download(url, request, revision) {
  assert(url.origin === base.origin && url.pathname.startsWith(base.pathname), url.href);
  if (revision) url.searchParams.set('revision', revision);
  const response = await request(url, { redirect: 'error', signal: AbortSignal.timeout(15000) });
  assert.equal(response.status, 200, url.href);
  return response;
}

// Use the built client for both checks. Never import JavaScript from the live site.
export async function checkSearch(request, revision) {
  const pagefind = await import('../docs/site/dist/pagefind/pagefind.js');
  const originalFetch = globalThis.fetch;
  globalThis.fetch = async input => {
    const url = new URL(input);
    assert(url.pathname.startsWith(searchBase.pathname), url.href);
    return download(url, request, revision);
  };
  try {
    const index = pagefind.createInstance({ basePath: searchBase.href, baseUrl: base.pathname });
    try {
      const { results } = await index.search('2147483647');
      const hits = await Promise.all(results.map(item => item.data()));
      for (const path of [migration, 'reference/errors/'])
        assert(hits.some(hit => hit.url === base.pathname + path), 'Missing search result for ' + path);
    } finally {
      index.destroy();
    }
  } finally {
    globalThis.fetch = originalFetch;
  }
}

export async function checkPages({ version, revision }, request) {
  async function get(path) {
    return (await download(new URL(path, base), request, revision)).text();
  }
  for (const path of ['', 'reference/errors/', migration, 'licensing/']) {
    const html = await get(path);
    for (const marker of ['data-flee-version="' + version + '"', 'data-docs-revision="' + revision + '"',
      'href="/Flee/licensing/"']) assert(html.includes(marker), path + ' missing ' + marker);
    if (!path) {
      const css = html.match(/<link\b[^>]*href="(\/Flee\/_astro\/[^"]+\.css)"[^>]*>/g)?.find(tag => !tag.includes('media="print"'));
      const js = html.match(/<script\b[^>]*src="(\/Flee\/_astro\/[^"]+\.js)"/)?.[1];
      for (const asset of [css?.match(/href="([^"]+)"/)?.[1], js]) {
        assert(asset, 'Missing CSS or JavaScript reference');
        const body = (await get(asset)).trim();
        assert(body && !body.startsWith('<'), 'Missing asset ' + asset);
      }
    }
    if (path === 'reference/errors/') assert(html.includes('id="compilation"'));
    if (path.startsWith('migration/')) assert(html.includes('data-migration-group="unsigned"'));
    if (path === 'licensing/') {
      for (const text of ['CC BY 4.0', 'MIT-0', 'LGPL-3.0-only', '/Flee/third-party-notices.txt'])
        assert(html.includes(text), 'Missing license text ' + text);
    }
  }
  assert((await get('third-party-notices.txt')).includes('MIT License'));
}

export async function checkLive(expected, request = fetch) {
  await checkPages(expected, request);
  for (const name of ['pagefind-entry.json', 'pagefind.js']) {
    const built = await readFile(new URL('../docs/site/dist/pagefind/' + name, import.meta.url), 'utf8');
    const response = await download(new URL(name, searchBase), request, expected.revision);
    assert((await response.text()) === built, 'Stale or missing ' + name);
  }
  await checkSearch(request, expected.revision);
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const expected = JSON.parse(process.env.EXPECTED);
  for (let attempt = 1; ; attempt++) {
    try {
      await checkLive(expected);
      console.log('Verified', base.href, expected);
      break;
    } catch (error) {
      if (attempt === 10) throw error;
      console.warn(error.message);
      await delay(15000);
    }
  }
}
